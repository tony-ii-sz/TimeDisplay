﻿﻿﻿﻿﻿﻿﻿namespace TimeDisplay;

partial class Form1
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        this.components = new System.ComponentModel.Container();
        this.lbCurrentTime = new System.Windows.Forms.Label();
        this.lbSecondLine = new System.Windows.Forms.Label();
        this.timer1 = new System.Windows.Forms.Timer(this.components);
        this.timerBlink = new System.Windows.Forms.Timer(this.components);
        this.SuspendLayout();

        // 第一行：时间（8字符 HH:mm:ss，12pt Bold，约70px宽）—— 绝对定位，居顶
        this.lbCurrentTime.AutoSize = false;
        this.lbCurrentTime.Location = new System.Drawing.Point(1, 2);
        this.lbCurrentTime.Size = new System.Drawing.Size(76, 20);
        this.lbCurrentTime.Font = new System.Drawing.Font("Segoe UI Semibold", 11.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
        this.lbCurrentTime.ForeColor = System.Drawing.Color.FromArgb(32, 32, 32);
        this.lbCurrentTime.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        this.lbCurrentTime.Name = "lbCurrentTime";
        this.lbCurrentTime.TabIndex = 0;
        this.lbCurrentTime.Text = "00:00:00";

        // 第二行：辅助信息 —— 紧贴第一行下方，间距2px，字号8pt
        this.lbSecondLine.AutoSize = false;
        this.lbSecondLine.Location = new System.Drawing.Point(1, 24);
        this.lbSecondLine.Size = new System.Drawing.Size(76, 11);
        this.lbSecondLine.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
        this.lbSecondLine.ForeColor = System.Drawing.Color.FromArgb(96, 96, 96);
        this.lbSecondLine.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        this.lbSecondLine.AutoEllipsis = true;
        this.lbSecondLine.Name = "lbSecondLine";
        this.lbSecondLine.TabIndex = 1;
        this.lbSecondLine.Text = " ";

        this.timer1.Interval = 1000;
        this.timer1.Tick += new System.EventHandler(this.timer1_Tick);

        this.timerBlink.Interval = 600;
        this.timerBlink.Tick += new System.EventHandler(this.timerBlink_Tick);

        this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        this.BackColor = System.Drawing.Color.FromArgb(243, 243, 243);
        this.ClientSize = new System.Drawing.Size(78, 37);
        this.Padding = new System.Windows.Forms.Padding(0);
        this.Margin = new System.Windows.Forms.Padding(0);
        this.Controls.Add(this.lbSecondLine);
        this.Controls.Add(this.lbCurrentTime);
        this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
        this.Name = "Form1";
        this.ShowInTaskbar = false;
        this.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
        this.Text = "TimeDisplay";
        this.TopMost = true;
        this.Opacity = 0.95D;
        this.Load += new System.EventHandler(this.Form1_Load);
        this.MouseDoubleClick += new System.Windows.Forms.MouseEventHandler(this.Form1_MouseDoubleClick);
        this.ResumeLayout(false);
    }

    #endregion

    private System.Windows.Forms.Label lbCurrentTime;
    private System.Windows.Forms.Label lbSecondLine;
    private System.Windows.Forms.Timer timer1;
    private System.Windows.Forms.Timer timerBlink;
}
