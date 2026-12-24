using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TimeDisplay;

public class AlarmForm : Form
{
    public List<Form1.AlarmItem> Alarms { get; private set; }
    private ListBox lb;
    private TextBox tbTime, tbLabel;
    private bool _updating = false;
    private int _lastClickZone = -1; // 0=HH, 1=MM, -1=未点击
    private int _hCount = 0; // HH 已输入的位数 0/1/2
    private int _mCount = 0; // MM 已输入的位数 0/1/2

    public AlarmForm(List<Form1.AlarmItem> alarms)
    {
        Alarms = new List<Form1.AlarmItem>(alarms);
        Text = "闹钟管理";
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;   // PPT 全屏时也能弹到最前
        ClientSize = new System.Drawing.Size(420, 400);

        // Row 1: inputs
        var l1 = new Label { Text = "时间 HH:mm", Location = new System.Drawing.Point(16, 16), AutoSize = true };
        tbTime = new TextBox
        {
            Location = new System.Drawing.Point(16, 38),
            Size = new System.Drawing.Size(110, 27),
            Text = "12:00",
            Font = new Font("Segoe UI", 10F)
        };
        tbTime.KeyPress += (s, e) =>
        {
            if (!char.IsDigit(e.KeyChar) && e.KeyChar != (char)8)
                e.Handled = true;
        };
        tbTime.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnAdd_Click(s, EventArgs.Empty);
            }
        };
        tbTime.MouseDown += (s, e) =>
        {
            int idx = tbTime.GetCharIndexFromPosition(e.Location);
            if (idx <= 1)
            {
                _lastClickZone = 0; _hCount = 0; _mCount = 0;
                tbTime.SelectionStart = 0; tbTime.SelectionLength = 2;
            }
            else
            {
                _lastClickZone = 1; _hCount = 0; _mCount = 0;
                tbTime.SelectionStart = 3; tbTime.SelectionLength = 2;
            }
        };
        tbTime.Enter += (s, e) =>
        {
            if (_lastClickZone < 0)
            {
                _lastClickZone = 0; _hCount = 0; _mCount = 0;
                tbTime.SelectionStart = 0; tbTime.SelectionLength = 2;
            }
        };
        tbTime.TextChanged += (s, e) =>
        {
            if (_updating) return;
            _updating = true;

            // 1) 把输入的数字按顺序回填到 HH:MM，未覆盖的位置保持原值（取消左侧自动补零）
            char[] input = tbTime.Text.Where(c => char.IsDigit(c)).ToArray();
            char[] buf = tbTime.Text.PadRight(5, '0').ToCharArray();
            int p = 0;
            for (int i = 0; i < input.Length && p < 4; i++, p++)
            {
                int pos = (p < 2) ? p : p + 1;
                buf[pos] = input[i];
            }
            buf[2] = ':';
            if (buf.Length > 5) Array.Resize(ref buf, 5);
            string nv = new string(buf[0], 1) + buf[1] + ":" + buf[3] + buf[4];
            tbTime.Text = nv;

            // 2) 按计数选中下一位输入位置或自动跳转下一区
            if (_lastClickZone == 0)
            {
                _hCount++;
                if (_hCount == 1)
                {
                    tbTime.SelectionStart = 1; tbTime.SelectionLength = 1;
                }
                else
                {
                    _lastClickZone = 1; _hCount = 0; _mCount = 0;
                    tbTime.SelectionStart = 3; tbTime.SelectionLength = 2;
                }
            }
            else if (_lastClickZone == 1)
            {
                _mCount++;
                if (_mCount == 1)
                {
                    tbTime.SelectionStart = 4; tbTime.SelectionLength = 1;
                }
                else
                {
                    _mCount = 0;
                    tbTime.SelectionStart = 5; tbTime.SelectionLength = 0;
                }
            }
            else
            {
                tbTime.SelectionStart = 5; tbTime.SelectionLength = 0;
            }

            _updating = false;
        };
        var l2 = new Label { Text = "标签", Location = new System.Drawing.Point(140, 16), AutoSize = true };
        tbLabel = new TextBox
        {
            Location = new System.Drawing.Point(140, 38),
            Size = new System.Drawing.Size(150, 27),
            Font = new Font("Segoe UI", 10F)
        };
        var btnQuick = new Button
        {
            Text = "X 分钟后",
            Location = new System.Drawing.Point(300, 36),
            Size = new System.Drawing.Size(100, 30)
        };
        btnQuick.Click += btnQuick_Click;

        // Row 2: add button
        var btnAdd = new Button
        {
            Text = "＋ 添加闹钟",
            Location = new System.Drawing.Point(16, 74),
            Size = new System.Drawing.Size(130, 30)
        };
        btnAdd.Click += btnAdd_Click;
        var btnRemove = new Button
        {
            Text = "删除选中",
            Location = new System.Drawing.Point(156, 74),
            Size = new System.Drawing.Size(110, 30)
        };
        btnRemove.Click += (s, e) =>
        {
            if (lb.SelectedIndex >= 0) { Alarms.RemoveAt(lb.SelectedIndex); RefreshList(); }
        };
        var btnClearAll = new Button
        {
            Text = "清空全部",
            Location = new System.Drawing.Point(276, 74),
            Size = new System.Drawing.Size(90, 30),
            ForeColor = Color.FromArgb(180, 60, 60)
        };
        btnClearAll.Click += (s, e) =>
        {
            if (Alarms.Count == 0) return;
            if (MessageBox.Show($"确定清空全部 {Alarms.Count} 个闹钟吗？", "确认",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            { Alarms.Clear(); RefreshList(); }
        };
        var tip = new Label
        {
            Text = "双击列表可切换启用/停用",
            Location = new System.Drawing.Point(16, 318),
            AutoSize = true,
            ForeColor = Color.FromArgb(120, 120, 120)
        };

        // Listbox
        lb = new ListBox
        {
            Location = new System.Drawing.Point(16, 114),
            Size = new System.Drawing.Size(388, 200),
            Font = new Font("Consolas", 10F)
        };
        lb.DoubleClick += (s, e) =>
        {
            if (lb.SelectedIndex >= 0)
            {
                Alarms[lb.SelectedIndex].Enabled = !Alarms[lb.SelectedIndex].Enabled;
                RefreshList();
            }
        };

        // OK / Cancel
        var btnOK = new Button
        {
            Text = "确定",
            DialogResult = DialogResult.OK,
            Size = new System.Drawing.Size(100, 32),
            Location = new System.Drawing.Point(200, 346)
        };
        var btnCancel = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Size = new System.Drawing.Size(100, 32),
            Location = new System.Drawing.Point(308, 346)
        };
        CancelButton = btnCancel;

        Controls.Add(l1); Controls.Add(tbTime);
        Controls.Add(l2); Controls.Add(tbLabel);
        Controls.Add(btnQuick);
        Controls.Add(btnAdd); Controls.Add(btnRemove); Controls.Add(btnClearAll); Controls.Add(tip);
        Controls.Add(lb);
        Controls.Add(btnOK); Controls.Add(btnCancel);

        RefreshList();
    }

    private void btnQuick_Click(object sender, EventArgs e)
    {
        using (var f = new Form())
        {
            f.Text = "分钟数";
            f.Font = new Font("Segoe UI", 9F);
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false;
            f.TopMost = true;   // 父窗口本身上是置顶的，子窗必须同样置顶，否则会被父窗盖住无法操作（Bug 1 修复）
            f.ClientSize = new System.Drawing.Size(280, 180);

            var lbl = new Label { Text = "几分钟后响铃：", Location = new System.Drawing.Point(18, 16), AutoSize = true };
            var tb = new TextBox
            {
                Location = new System.Drawing.Point(18, 40),
                Size = new System.Drawing.Size(240, 27),
                Text = "10",
                Font = new Font("Segoe UI", 10F)
            };
            var lblLabel = new Label { Text = "标签（可选）：", Location = new System.Drawing.Point(18, 76), AutoSize = true };
            var tbLabel = new TextBox
            {
                Location = new System.Drawing.Point(18, 98),
                Size = new System.Drawing.Size(240, 27),
                Font = new Font("Segoe UI", 10F),
                PlaceholderText = "输入标签说明此闹钟用途"
            };
            var ok = new Button
            {
                Text = "确定",
                Size = new System.Drawing.Size(100, 30),
                Location = new System.Drawing.Point(40, 134),
                DialogResult = DialogResult.OK
            };
            var c = new Button
            {
                Text = "取消",
                Size = new System.Drawing.Size(100, 30),
                Location = new System.Drawing.Point(140, 134),
                DialogResult = DialogResult.Cancel
            };
            f.Controls.Add(lbl); f.Controls.Add(tb);
            f.Controls.Add(lblLabel); f.Controls.Add(tbLabel);
            f.Controls.Add(ok); f.Controls.Add(c);
            f.AcceptButton = ok; f.CancelButton = c;
            if (f.ShowDialog(this) == DialogResult.OK && int.TryParse(tb.Text, out int m) && m > 0)
            {
                var t = DateTime.Now.AddMinutes(m);
                Alarms.Add(new Form1.AlarmItem { Time = t, Enabled = true, Label = tbLabel.Text.Trim() });
                RefreshList();
            }
        }
    }

    private void btnAdd_Click(object sender, EventArgs e)
    {
        if (DateTime.TryParseExact(tbTime.Text.Trim(), "HH:mm", null, System.Globalization.DateTimeStyles.None, out DateTime t))
        {
            var at = DateTime.Today.Add(t.TimeOfDay);
            if (at < DateTime.Now) at = at.AddDays(1);
            Alarms.Add(new Form1.AlarmItem { Time = at, Enabled = true, Label = tbLabel.Text.Trim() });
            tbLabel.Text = "";
            RefreshList();

            // 准备下一个闹钟输入状态
            _updating = true;
            tbTime.Text = "12:00";
            _updating = false;
            _lastClickZone = 0;
            _hCount = 0;
            _mCount = 0;
            tbTime.SelectionStart = 0;
            tbTime.SelectionLength = 2;
            tbTime.Focus();
        }
        else
            MessageBox.Show("请输入正确的时间格式 HH:mm，比如 09:30", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void RefreshList()
    {
        lb.Items.Clear();
        foreach (var a in Alarms)
        {
            string when;
            if (a.Time.Date == DateTime.Today) when = a.Time.ToString("HH:mm");
            else if (a.Time.Date == DateTime.Today.AddDays(1)) when = a.Time.ToString("明天 HH:mm");
            else when = a.Time.ToString("MM-dd HH:mm");
            string flag = a.Enabled ? "✓" : "✗";
            lb.Items.Add($"  {flag}   {when,-14} {a.Label}");
        }
    }
}
