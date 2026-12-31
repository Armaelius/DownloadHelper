using System;
using System.Drawing;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class LogForm : Form
    {
        private readonly string _text;

        public LogForm(string title, string text)
        {
            _text = text ?? string.Empty;
            Text = title;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            ClientSize = new Size(860, 640);
            MinimumSize = new Size(600, 400);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = AppTheme.WindowBackground;
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);
            Padding = new Padding(14);
            MinimizeBox = false;

            var box = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                Font = new Font("Consolas", 9.25F, FontStyle.Regular),
                BackColor = AppTheme.LogBackground,
                ForeColor = AppTheme.TextDark,
                BorderStyle = BorderStyle.FixedSingle,
                Text = _text
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0),
                BackColor = AppTheme.WindowBackground
            };
            var close = new RoundedButton
            {
                Size = new Size(110, 34),
                Text = "Закрыть",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Margin = new Padding(0, 0, 0, 0)
            };
            var copy = new RoundedButton
            {
                Size = new Size(170, 34),
                Text = "Скопировать всё",
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Margin = new Padding(0, 0, 8, 0)
            };
            copy.Click += (sender, args) =>
            {
                try
                {
                    Clipboard.SetText(_text);
                    copy.Text = "Скопировано";
                }
                catch
                {
                }
            };
            bottom.Controls.Add(close);
            bottom.Controls.Add(copy);

            Controls.Add(box);
            Controls.Add(bottom);
            AcceptButton = close;
            CancelButton = close;
        }
    }
}
