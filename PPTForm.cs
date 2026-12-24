using System;
using System.Windows.Forms;

namespace TimeDisplay;

public class PPTForm : Form
{
    public int TotalMinutes { get; private set; }
    public int AlertBeforeMinutes { get; private set; }

    public PPTForm(int curTotal, int curBefore)
    {
        Text = "PPT 演讲模式";
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;   // PPT 全屏时也能弹到最前
        ClientSize = new System.Drawing.Size(350, 240);

        var title = new Label
        {
            Text = "PPT 演讲模式",
            Location = new System.Drawing.Point(20, 14),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold)
        };

        var l1 = new Label
        {
            Text = "预计总时长（分钟）：",
            Location = new System.Drawing.Point(20, 52),
            AutoSize = true
        };
        var tbTotal = new TextBox
        {
            Location = new System.Drawing.Point(20, 74),
            Size = new System.Drawing.Size(310, 27),
            Text = curTotal.ToString(),
            Font = new Font("Segoe UI", 10F)
        };

        var l2 = new Label
        {
            Text = "提前 N 分钟提醒：",
            Location = new System.Drawing.Point(20, 112),
            AutoSize = true
        };
        var tbBefore = new TextBox
        {
            Location = new System.Drawing.Point(20, 134),
            Size = new System.Drawing.Size(310, 27),
            Text = curBefore.ToString(),
            Font = new Font("Segoe UI", 10F)
        };

        var tip = new Label
        {
            Text = "提醒方式：低调闪烁背景，不弹窗打断 PPT",
            Location = new System.Drawing.Point(20, 170),
            AutoSize = true,
            ForeColor = Color.FromArgb(0, 120, 0)
        };

        var btnOK = new Button
        {
            Text = "开始演讲",
            DialogResult = DialogResult.OK,
            Size = new System.Drawing.Size(120, 32),
            Location = new System.Drawing.Point(100, 195),
            Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold)
        };
        var btnCancel = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Size = new System.Drawing.Size(100, 32),
            Location = new System.Drawing.Point(228, 195)
        };
        AcceptButton = btnOK;
        CancelButton = btnCancel;

        Controls.Add(title);
        Controls.Add(l1); Controls.Add(tbTotal);
        Controls.Add(l2); Controls.Add(tbBefore);
        Controls.Add(tip);
        Controls.Add(btnOK); Controls.Add(btnCancel);

        btnOK.Click += (s, e) =>
        {
            if (!int.TryParse(tbTotal.Text, out int total) || total < 0)
            { MessageBox.Show("总时长：请输入 ≥ 0 的整数分钟", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!int.TryParse(tbBefore.Text, out int before) || before < 0)
            { MessageBox.Show("提前提醒：请输入 ≥ 0 的整数分钟", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (before > 0 && total == 0)
            { MessageBox.Show("若要提前提醒，总时长要大于 0", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (before >= total && total > 0)
            { MessageBox.Show("提前提醒分钟数要小于总时长", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            TotalMinutes = total; AlertBeforeMinutes = before; DialogResult = DialogResult.OK;
        };
    }
}
