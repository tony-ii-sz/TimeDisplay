using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TimeDisplay;

public partial class Form1 : Form
{
    private enum DisplayMode { Normal, Alarm, Countdown, PPT }

    private DisplayMode currentMode = DisplayMode.Normal;
    private List<AlarmItem> alarms = new List<AlarmItem>();
    private List<string> pendingAlerts = new List<string>();

    private DateTime? countdownTarget;
    private int defaultCountdownMinutes = 10;

    private DateTime? pptStartTime;
    private int pptTotalMinutes = 0;
    private int pptAlertBefore = 0;
    private bool pptAlertTriggered = false;
    private bool pptEndTriggered = false;

    private bool isBlinking = false;
    private int blinkPhase = 0;
    private Color normalBg = Color.FromArgb(243, 243, 243);
    private Color alertBg = Color.FromArgb(255, 230, 230);
    private Color normalTimeColor = Color.FromArgb(32, 32, 32);
    private Color alertTimeColor = Color.FromArgb(200, 40, 40);
    private Color normalSecondColor = Color.FromArgb(96, 96, 96);

    private ContextMenuStrip contextMenu;

    // Win32 API 用于设置窗口置顶（使用扩展样式，更稳定不影响点击）
    private const int GWL_EXSTYLE = -20;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_TRANSPARENT = 0x00000020;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    // ====== 智能置顶：只在被遮挡时才刷新，不抢焦点、不影响鼠标操作 ======
    // 思路：先查 GetForegroundWindow 判断自己是否已在前台（前台=当前获焦=必定在最顶层），
    //   是就什么都不做（零成本、零干扰）；不是才用 SetWindowPos+SWP_NOACTIVATE 把自己
    //   拉到 Z 序最顶层，但不激活、不抢焦点，PPT/其他软件继续可正常操作。
    //   —— 解决老版本「为了置顶一直在刷显示域导致左右键失效」的问题。
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    // 拖动逻辑：记录按下瞬间的「窗体位置」和「鼠标屏幕坐标」，移动时直接按差值算新位置
    // 完全不依赖子控件/父控件的坐标体系，100%稳定
    private bool dragging = false;
    private Point dragFormStart;
    private Point dragMouseStart;

    public class AlarmItem
    {
        public DateTime Time { get; set; }
        public bool Enabled { get; set; }
        public string Label { get; set; } = "";
    }

    public Form1()
    {
        InitializeComponent();

        // ====== 双击弹出菜单：绑定所有控件 ======
        lbCurrentTime.MouseDoubleClick += Form1_MouseDoubleClick;
        lbSecondLine.MouseDoubleClick += Form1_MouseDoubleClick;
        this.MouseDoubleClick += Form1_MouseDoubleClick;

        // ====== 右键弹出菜单：符合Windows习惯 ======
        lbCurrentTime.MouseUp += Any_MouseUp_RightClickMenu;
        lbSecondLine.MouseUp += Any_MouseUp_RightClickMenu;
        this.MouseUp += Any_MouseUp_RightClickMenu;

        // ====== 鼠标移入立即停止闪烁（PPT模式下不用点击，演讲者收到即可，完全不打断PPT） ======
        lbCurrentTime.MouseEnter += (s, e) => StopBlinking();
        lbSecondLine.MouseEnter += (s, e) => StopBlinking();
        this.MouseEnter += (s, e) => StopBlinking();

        // ====== 拖动：绑定所有控件的 MouseDown + MouseMove + MouseUp ======
        AttachDragHandlers(lbCurrentTime);
        AttachDragHandlers(lbSecondLine);
        AttachDragHandlers(this);

        CreateContextMenu();
        LoadConfiguration();
    }

    private void AttachDragHandlers(Control c)
    {
        c.MouseDown += Drag_MouseDown;
        c.MouseMove += Drag_MouseMove;
        c.MouseUp += Drag_MouseUp;
    }

    private void Drag_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Control src = (Control)sender;
        dragging = true;
        dragFormStart = this.Location;
        dragMouseStart = src.PointToScreen(e.Location);
    }

    private void Drag_MouseMove(object sender, MouseEventArgs e)
    {
        if (!dragging || e.Button != MouseButtons.Left) return;
        Control src = (Control)sender;
        Point cur = src.PointToScreen(e.Location);
        this.Location = new Point(
            dragFormStart.X + (cur.X - dragMouseStart.X),
            dragFormStart.Y + (cur.Y - dragMouseStart.Y)
        );
    }

    private void Drag_MouseUp(object sender, MouseEventArgs e)
    {
        dragging = false;
    }

    private void CreateContextMenu()
    {
        contextMenu = new ContextMenuStrip();
        contextMenu.Font = new Font("Segoe UI", 9F);

        // ====== 快速加闹钟（多闹钟并列概念的核心入口）======
        // 每次点击都是「追加」一个新闹钟，不替换之前已设的，10 个就并列响 10 次。
        var miQuick = new ToolStripMenuItem("＋ X 分钟后响铃");
        foreach (var min in new[] { 5, 10, 15, 30, 60 })
        {
            var sub = new ToolStripMenuItem($"{min} 分钟后")
            {
                Tag = min
            };
            sub.Click += (s, e) => QuickAddAlarm((int)((ToolStripMenuItem)s).Tag!, "");
            miQuick.DropDownItems.Add(sub);
        }
        miQuick.DropDownItems.Add(new ToolStripSeparator());
        var miCustom = new ToolStripMenuItem("自定义（分钟 + 标签）...");
        miCustom.Click += (s, e) => QuickAddAlarmCustom();
        miQuick.DropDownItems.Add(miCustom);
        contextMenu.Items.Add(miQuick);

        // ====== 闹钟管理：显示当前已有几个闹钟，让并列关系一目了然 ======
        int activeCount = alarms.Count(a => a.Enabled);
        var miAlarm = new ToolStripMenuItem($"闹钟管理... ({activeCount} 个)");
        miAlarm.Click += (s, e) => ShowAlarmForm();
        contextMenu.Items.Add(miAlarm);

        var miCountdown = new ToolStripMenuItem("倒计时...");
        miCountdown.Click += (s, e) => ShowCountdownForm();
        contextMenu.Items.Add(miCountdown);

        var miPPT = new ToolStripMenuItem("进入 PPT 模式...");
        miPPT.Click += (s, e) => ShowPPTForm();
        contextMenu.Items.Add(miPPT);

        if (currentMode == DisplayMode.PPT)
        {
            var miExitPPT = new ToolStripMenuItem("退出 PPT 模式");
            miExitPPT.Click += (s, e) => ExitPPMMode();
            contextMenu.Items.Add(miExitPPT);
        }

        contextMenu.Items.Add(new ToolStripSeparator());

        var miCancelCurrent = new ToolStripMenuItem("取消当前闹钟/倒计时");
        miCancelCurrent.Click += (s, e) => CancelCurrentAlarmOrCountdown();
        contextMenu.Items.Add(miCancelCurrent);

        var miClearAll = new ToolStripMenuItem("清除所有闹钟");
        miClearAll.Click += (s, e) => ClearAllAlarms();
        contextMenu.Items.Add(miClearAll);

        var miStopAlert = new ToolStripMenuItem("停止闪烁");
        miStopAlert.Click += (s, e) => StopBlinking();
        contextMenu.Items.Add(miStopAlert);

        contextMenu.Items.Add(new ToolStripSeparator());

        var miAbout = new ToolStripMenuItem("关于 / 版本说明...");
        miAbout.Click += (s, e) => ShowAboutBox();
        contextMenu.Items.Add(miAbout);

        contextMenu.Items.Add(new ToolStripSeparator());

        var miExit = new ToolStripMenuItem("退出程序");
        miExit.Click += (s, e) => Application.Exit();
        contextMenu.Items.Add(miExit);
    }

    /// <summary>快速追加一个「X 分钟后」的闹钟（并列，不替换之前的）。</summary>
    private void QuickAddAlarm(int minutes, string label)
    {
        var t = DateTime.Now.AddMinutes(minutes);
        alarms.Add(new AlarmItem { Time = t, Enabled = true, Label = label });
        if (currentMode == DisplayMode.Normal) currentMode = DisplayMode.Alarm;
        SaveConfiguration();
    }

    /// <summary>弹小窗让用户输入分钟数和可选标签后追加闹钟。</summary>
    private void QuickAddAlarmCustom()
    {
        using (var f = new Form
        {
            Text = "几分钟后响铃", Font = new Font("Segoe UI", 9F),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, TopMost = true,
            ClientSize = new System.Drawing.Size(300, 180)
        })
        {
            var lbl = new Label { Text = "几分钟后响铃：", Location = new System.Drawing.Point(20, 16), AutoSize = true };
            var tb = new TextBox
            {
                Location = new System.Drawing.Point(20, 40), Size = new System.Drawing.Size(260, 27),
                Text = "10", Font = new Font("Segoe UI", 10F)
            };
            var lblLabel = new Label { Text = "标签（可选）：", Location = new System.Drawing.Point(20, 76), AutoSize = true };
            var tbLabel = new TextBox
            {
                Location = new System.Drawing.Point(20, 98), Size = new System.Drawing.Size(260, 27),
                Font = new Font("Segoe UI", 10F), PlaceholderText = "例如：喝水 / 开会 / 提问"
            };
            var ok = new Button { Text = "＋ 追加闹钟", Size = new System.Drawing.Size(120, 32), Location = new System.Drawing.Point(40, 134), DialogResult = DialogResult.OK, Font = new Font("Segoe UI", 9.5F) };
            var c = new Button { Text = "取消", Size = new System.Drawing.Size(100, 32), Location = new System.Drawing.Point(180, 134), DialogResult = DialogResult.Cancel };
            f.Controls.Add(lbl); f.Controls.Add(tb);
            f.Controls.Add(lblLabel); f.Controls.Add(tbLabel);
            f.Controls.Add(ok); f.Controls.Add(c);
            f.AcceptButton = ok; f.CancelButton = c;
            if (f.ShowDialog(this) == DialogResult.OK && int.TryParse(tb.Text, out int m) && m > 0)
            {
                QuickAddAlarm(m, tbLabel.Text.Trim());
            }
        }
    }

    private void CancelCurrentAlarmOrCountdown()
    {
        StopBlinking();
        if (countdownTarget.HasValue) { countdownTarget = null; if (currentMode == DisplayMode.Countdown) currentMode = DisplayMode.Normal; }
        foreach (var a in alarms) a.Enabled = false;
        pendingAlerts.Clear();
        SaveConfiguration();
        UpdateDisplay();
    }

    private void ClearAllAlarms()
    {
        if (alarms.Count == 0) return;
        using (var f = new Form
        {
            Text = "确认清除", StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            ClientSize = new System.Drawing.Size(320, 130), Font = new Font("Segoe UI", 9F), TopMost = true
        })
        {
            var lb = new Label { Text = $"确定要清除全部 {alarms.Count} 个闹钟吗？", Dock = DockStyle.Top, Height = 60, TextAlign = System.Drawing.ContentAlignment.MiddleCenter };
            var btnYes = new Button { Text = "全部清除", Size = new System.Drawing.Size(100, 32), Location = new System.Drawing.Point(50, 80), DialogResult = DialogResult.Yes };
            var btnNo = new Button { Text = "取消", Size = new System.Drawing.Size(100, 32), Location = new System.Drawing.Point(170, 80), DialogResult = DialogResult.No };
            f.Controls.Add(btnYes); f.Controls.Add(btnNo); f.Controls.Add(lb);
            f.AcceptButton = btnYes; f.CancelButton = btnNo;
            if (f.ShowDialog() == DialogResult.Yes)
            {
                alarms.Clear(); pendingAlerts.Clear(); countdownTarget = null; StopBlinking();
                if (currentMode == DisplayMode.Alarm || currentMode == DisplayMode.Countdown) currentMode = DisplayMode.Normal;
                SaveConfiguration(); UpdateDisplay();
            }
        }
    }

    private void ShowAboutBox()
    {
        using (var f = new Form
        {
            Text = "关于时间助手", StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            ClientSize = new System.Drawing.Size(340, 190), Font = new Font("Segoe UI", 9F), TopMost = true
        })
        {
            var lbTitle = new Label { Text = "Time Display 桌面时间助手", Location = new System.Drawing.Point(20, 16), AutoSize = true, Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold) };
            var lbVer = new Label { Text = "版本号: V_2.05.09", Location = new System.Drawing.Point(20, 52), AutoSize = true };
            var lbAuthor = new Label { Text = "作者: TONY LAW", Location = new System.Drawing.Point(20, 80), AutoSize = true };
            var lbInfo = new Label { Text = "PPT演讲提醒 · 多闹钟 · 倒计时", Location = new System.Drawing.Point(20, 108), AutoSize = true, ForeColor = Color.FromArgb(120, 120, 120) };
            var btnOK = new Button { Text = "确定", Size = new System.Drawing.Size(100, 34), Location = new System.Drawing.Point(120, 142), DialogResult = DialogResult.OK, Font = new Font("Segoe UI", 10F) };
            f.Controls.Add(lbTitle); f.Controls.Add(lbVer); f.Controls.Add(lbAuthor); f.Controls.Add(lbInfo); f.Controls.Add(btnOK);
            f.AcceptButton = btnOK; f.CancelButton = btnOK;
            f.ShowDialog();
        }
    }

    private void SetWindowTopmost()
    {
        // 启动时一次性写入 WS_EX_TOPMOST 扩展样式（让窗口归类为「常驻顶层」）
        int exStyle = GetWindowLong(this.Handle, GWL_EXSTYLE);
        SetWindowLong(this.Handle, GWL_EXSTYLE, exStyle | (int)WS_EX_TOPMOST);
    }

    /// <summary>
    /// 智能置顶：被遮挡才刷新，平时不动，避免鼠标失效。
    /// </summary>
    private void EnsureTopmostSmart()
    {
        // 已在前台（=获焦=必在最顶层）就什么都不做，零干扰
        IntPtr fg = GetForegroundWindow();
        if (fg == this.Handle) return;

        // 右键菜单打开时绝不抢置顶，否则会把弹在时钟旁的菜单盖住导致点击失效（Bug 2 修复）
        if (contextMenu != null && contextMenu.Visible) return;

        // 若当前前台窗口属于本程序自身（例如正在操作本程序的某个弹窗/菜单），
        // 也不要抢置顶，避免打断该窗口的点击操作。
        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == (uint)Environment.ProcessId) return;

        // 不在前台才把自己拉回 Z 序最顶层；SWP_NOACTIVATE 不抢焦点，
        // 用户正在操作的 PPT/其他软件焦点不变，鼠标左右键全部正常响应。
        SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    private void Form1_Load(object sender, EventArgs e)
    {
        SetWindowTopmost();
        try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        // 按实际文字宽度紧凑布局：左右各留 1px（上一版留白再减一半），Label 宽度刚好容纳 HH:mm:ss + 少量余量
        using (var g = this.CreateGraphics())
        {
            var sz = g.MeasureString("00:00:00", lbCurrentTime.Font);
            int labelW = (int)Math.Ceiling(sz.Width) + 1;
            int leftPad = 1;
            int clientW = labelW + leftPad * 2;
            lbCurrentTime.SuspendLayout();
            lbSecondLine.SuspendLayout();
            lbCurrentTime.Location = new Point(leftPad, lbCurrentTime.Top);
            lbCurrentTime.Size = new Size(labelW, lbCurrentTime.Height);
            lbSecondLine.Location = new Point(leftPad, lbSecondLine.Top);
            lbSecondLine.Size = new Size(labelW, lbSecondLine.Height);
            this.ClientSize = new Size(clientW, this.ClientSize.Height);
            lbCurrentTime.ResumeLayout();
            lbSecondLine.ResumeLayout();
        }

        // 启动位置：屏幕右上角，在Windows窗口关闭按钮「X」的左边 56px 处，不遮挡X
        Screen s = Screen.FromControl(this);
        int winXBtnReserve = 56; // Win11标题栏最右侧X按钮 + 空白约需 48~56px
        int x = s.WorkingArea.Right - this.ClientSize.Width - winXBtnReserve;
        int y = s.WorkingArea.Top + 4; // 与标题栏齐平，不超出屏幕
        this.Location = new Point(x, y);
        timer1.Start();
        UpdateDisplay();
    }

    private void Form1_MouseDoubleClick(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ShowMenuAt(sender, e);
    }

    private void Any_MouseUp_RightClickMenu(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        ShowMenuAt(sender, e);
    }

    private void ShowMenuAt(object sender, MouseEventArgs e)
    {
        CreateContextMenu();
        Control src = sender as Control;
        Point screenPt = src != null ? src.PointToScreen(e.Location) : PointToScreen(e.Location);
        contextMenu.Show(screenPt);
    }

    private void timer1_Tick(object sender, EventArgs e)
    {
        EnsureTopmostSmart();   // 智能置顶：被遮挡才拉回顶层，平时零干扰
        UpdateDisplay();
        CheckAlarms();
        CheckCountdown();
        CheckPPTAlert();
    }

    private void timerBlink_Tick(object sender, EventArgs e)
    {
        if (!isBlinking) return;
        blinkPhase = 1 - blinkPhase;
        if (blinkPhase == 0)
        { BackColor = alertBg; lbCurrentTime.ForeColor = alertTimeColor; }
        else
        { BackColor = normalBg; lbCurrentTime.ForeColor = normalTimeColor; }
    }

    private void UpdateDisplay()
    {
        lbCurrentTime.Text = DateTime.Now.ToString("HH:mm:ss");

        switch (currentMode)
        {
            case DisplayMode.Normal:
                var nextAlarm = alarms.Where(a => a.Enabled && a.Time > DateTime.Now).OrderBy(a => a.Time).FirstOrDefault();
                if (nextAlarm != null)
                {
                    var diff = nextAlarm.Time - DateTime.Now;
                    lbSecondLine.Text = $"⏰{nextAlarm.Time:HHmm} {ShortDuration(diff)}";
                }
                else if (pendingAlerts.Count > 0)
                {
                    lbSecondLine.Text = pendingAlerts.Count + "提醒";
                }
                else
                {
                    lbSecondLine.Text = " ";
                }
                lbSecondLine.ForeColor = normalSecondColor;
                break;

            case DisplayMode.Alarm:
                var nxt = alarms.Where(a => a.Enabled && a.Time > DateTime.Now).OrderBy(a => a.Time).FirstOrDefault();
                if (nxt != null)
                {
                    var diff = nxt.Time - DateTime.Now;
                    lbSecondLine.Text = ShortDuration(diff);
                }
                else currentMode = DisplayMode.Normal;
                break;

            case DisplayMode.Countdown:
                if (countdownTarget.HasValue)
                {
                    var diff = countdownTarget.Value - DateTime.Now;
                    if (diff.TotalSeconds > 0)
                        lbSecondLine.Text = "⏳" + ShortDuration(diff);
                }
                else currentMode = DisplayMode.Normal;
                break;

            case DisplayMode.PPT:
                if (pptStartTime.HasValue)
                {
                    var elapsed = DateTime.Now - pptStartTime.Value;
                    string eStr = ShortDuration(elapsed);
                    if (pptTotalMinutes > 0)
                    {
                        if (elapsed.TotalMinutes < pptTotalMinutes)
                            lbSecondLine.Text = $"{eStr}/{pptTotalMinutes}";
                        else
                            lbSecondLine.Text = $"+{ShortDuration(elapsed - TimeSpan.FromMinutes(pptTotalMinutes))}";
                    }
                    else
                    {
                        lbSecondLine.Text = eStr;
                    }
                }
                else currentMode = DisplayMode.Normal;
                break;
        }
    }

    private void CheckAlarms()
    {
        // 多闹钟并列触发：每个启用的闹钟到点就响，互不影响。
        // 旧版有 `&& DateTime.Now < alarm.Time.AddSeconds(2)` 的 2 秒窗口限制，
        // 当弹窗 (ShowDialog) 阻塞 timer 期间，后续闹钟会错过这 2 秒窗口而漏响。
        // 改为：只要到点就响，弹窗期间被阻塞的闹钟在弹窗关闭后下个 tick 仍会触发。
        foreach (var alarm in alarms.Where(a => a.Enabled).ToList())
        {
            if (DateTime.Now >= alarm.Time)
            {
                alarm.Enabled = false;
                string msg = $"闹钟 {alarm.Time:HH:mm} {alarm.Label}".Trim();
                if (currentMode == DisplayMode.PPT)
                { pendingAlerts.Add(msg); StartBlinking(); }
                else
                { StartBlinking(); ShowAlarmPopup(msg); }
            }
        }
    }

    private void CheckCountdown()
    {
        if (currentMode == DisplayMode.Countdown && countdownTarget.HasValue)
        {
            var diff = countdownTarget.Value - DateTime.Now;
            if (diff.TotalSeconds <= 0)
            {
                countdownTarget = null;
                string msg = "倒计时结束";
                if (currentMode == DisplayMode.PPT)
                { pendingAlerts.Add(msg); StartBlinking(); }
                else
                { StartBlinking(); ShowAlarmPopup(msg); currentMode = DisplayMode.Normal; }
            }
        }
    }

    private void CheckPPTAlert()
    {
        if (currentMode != DisplayMode.PPT || !pptStartTime.HasValue) return;
        var elapsed = DateTime.Now - pptStartTime.Value;
        if (pptTotalMinutes > 0 && pptAlertBefore > 0 && !pptAlertTriggered)
        {
            if (elapsed >= TimeSpan.FromMinutes(pptTotalMinutes - pptAlertBefore))
            { pptAlertTriggered = true; StartBlinking(); }
        }
        if (pptTotalMinutes > 0 && !pptEndTriggered)
        {
            if (elapsed.TotalMinutes >= pptTotalMinutes)
            { pptEndTriggered = true; StartBlinking(); }
        }
    }

    private void StartBlinking()
    {
        isBlinking = true;
        blinkPhase = 0;
        timerBlink.Start();
    }

    private void StopBlinking()
    {
        isBlinking = false;
        timerBlink.Stop();
        BackColor = normalBg;
        lbCurrentTime.ForeColor = normalTimeColor;
    }

    private void ShowAlarmPopup(string message)
    {
        using (var f = new Form())
        {
            f.Text = "提醒";
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.TopMost = true;
            f.ClientSize = new System.Drawing.Size(380, 160);
            f.Font = new Font("Segoe UI", 9F);

            var lb = new Label
            {
                Text = message,
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = 80,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 60, 0)
            };
            var btnDel = new Button
            {
                Text = "删除此闹钟",
                Size = new System.Drawing.Size(110, 34),
                Location = new System.Drawing.Point(40, 100),
                DialogResult = DialogResult.Ignore,
                Font = new Font("Segoe UI", 9.5F)
            };
            var btnOK = new Button
            {
                Text = "确定",
                Size = new System.Drawing.Size(100, 34),
                Location = new System.Drawing.Point(180, 100),
                DialogResult = DialogResult.OK,
                Font = new Font("Segoe UI", 10F)
            };
            f.Controls.Add(btnDel);
            f.Controls.Add(btnOK);
            f.Controls.Add(lb);
            f.AcceptButton = btnOK;
            f.CancelButton = btnOK;
            var r = f.ShowDialog();
            if (r == DialogResult.Ignore)
            {
                alarms.RemoveAll(a => message.Contains(a.Time.ToString("HH:mm")) && a.Enabled == false);
                SaveConfiguration();
            }
        }
        StopBlinking();
    }

    private static string ShortDuration(TimeSpan span)
    {
        if (span.TotalHours >= 1)
            return $"{(int)span.TotalHours}:{span.Minutes:D2}:{span.Seconds:D2}";
        return $"{(int)span.TotalMinutes}:{span.Seconds:D2}";
    }

    private void ShowAlarmForm()
    {
        using (var form = new AlarmForm(alarms))
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                alarms = form.Alarms;
                if (alarms.Any(a => a.Enabled)) currentMode = DisplayMode.Alarm;
                SaveConfiguration();
            }
        }
    }

    private void ShowCountdownForm()
    {
        using (var form = new CountdownForm(defaultCountdownMinutes))
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                countdownTarget = DateTime.Now.AddMinutes(form.Minutes);
                currentMode = DisplayMode.Countdown;
            }
        }
    }

    private void ShowPPTForm()
    {
        using (var form = new PPTForm(pptTotalMinutes, pptAlertBefore))
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                pptStartTime = DateTime.Now;
                pptTotalMinutes = form.TotalMinutes;
                pptAlertBefore = form.AlertBeforeMinutes;
                pptAlertTriggered = false;
                pptEndTriggered = false;
                StopBlinking();
                currentMode = DisplayMode.PPT;
                // PPT模式下再次确保置顶，防止被全屏PPT遮挡
                SetWindowTopmost();
                SaveConfiguration();
            }
        }
    }

    private void ExitPPMMode()
    {
        currentMode = DisplayMode.Normal;
        pptStartTime = null;
        StopBlinking();
        if (pendingAlerts.Count > 0)
        {
            var combined = string.Join(Environment.NewLine + "  • ", pendingAlerts);
            ShowAlarmPopup($"演讲期间有 {pendingAlerts.Count} 条提醒：{Environment.NewLine}  • {combined}");
            pendingAlerts.Clear();
        }
    }

    private void ShowSettingsForm()
    {
        using (var form = new SettingsForm(defaultCountdownMinutes))
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                defaultCountdownMinutes = form.DefaultMinutes;
                SaveConfiguration();
            }
        }
    }

    private void SaveConfiguration()
    {
        var config = new
        {
            DefaultCountdownMinutes = defaultCountdownMinutes,
            PPTTotalMinutes = pptTotalMinutes,
            PPTAlertBefore = pptAlertBefore,
            Alarms = alarms.Select(a => new { a.Time, a.Enabled, a.Label }).ToList()
        };
        string json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText("config.json", json);
    }

    private void LoadConfiguration()
    {
        if (File.Exists("config.json"))
        {
            try
            {
                string json = File.ReadAllText("config.json");
                var config = System.Text.Json.JsonSerializer.Deserialize<dynamic>(json);
                defaultCountdownMinutes = config.DefaultCountdownMinutes;
                pptTotalMinutes = config.PPTTotalMinutes;
                pptAlertBefore = config.PPTAlertBefore;
                foreach (var alarm in config.Alarms)
                {
                    var item = new AlarmItem { Time = alarm.Time, Enabled = alarm.Enabled, Label = alarm.Label };
                    // 加载时把已过期的闹钟直接禁用，避免启动即误响（也避免新逻辑下旧闹钟立即触发）
                    if (item.Enabled && item.Time <= DateTime.Now) item.Enabled = false;
                    alarms.Add(item);
                }
            }
            catch { }
        }
    }
}
