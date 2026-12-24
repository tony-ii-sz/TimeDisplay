using System;
using System.Windows.Forms;

namespace TimeDisplay;

public class CountdownForm : Form
{
    public int Minutes { get; private set; }

    public CountdownForm(int defaultMinutes)
    {
        Text = "倒计时";
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;   // PPT 全屏时也能弹到最前
        ClientSize = new System.Drawing.Size(260, 140);

        var lbl = new Label
        {
            Text = "分钟数：",
            Location = new System.Drawing.Point(20, 18),
            AutoSize = true
        };
        var tb = new TextBox
        {
            Location = new System.Drawing.Point(20, 42),
            Size = new System.Drawing.Size(220, 27),
            Text = defaultMinutes.ToString(),
            Font = new Font("Segoe UI", 10F)
        };

        var btnOK = new Button
        {
            Text = "确定",
            DialogResult = DialogResult.OK,
            Size = new System.Drawing.Size(90, 32),
            Location = new System.Drawing.Point(60, 90)
        };
        var btnCancel = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Size = new System.Drawing.Size(90, 32),
            Location = new System.Drawing.Point(155, 90)
        };
        AcceptButton = btnOK;
        CancelButton = btnCancel;

        Controls.Add(lbl);
        Controls.Add(tb);
        Controls.Add(btnOK);
        Controls.Add(btnCancel);

        btnOK.Click += (s, e) =>
        {
            if (int.TryParse(tb.Text, out int m) && m > 0) { Minutes = m; DialogResult = DialogResult.OK; }
            else MessageBox.Show("请输入大于 0 的分钟数", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
    }
}
