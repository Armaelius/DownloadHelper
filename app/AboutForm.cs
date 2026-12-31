using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "О программе — Download Helper";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(680, 548);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = AppTheme.WindowBackground;
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);

            var title = new Label
            {
                Text = AppInfo.ProductName,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                AutoSize = true,
                Location = new Point(24, 18)
            };
            Controls.Add(title);

            var version = new Label
            {
                Text = "Версия " + AppInfo.Version,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = AppTheme.TextMuted,
                AutoSize = true,
                Location = new Point(28, 56)
            };
            Controls.Add(version);

            var author = MakeLink("Автор: " + AppInfo.Author + " — " + AppInfo.AuthorUrl, AppInfo.AuthorUrl, 150, 56);
            Controls.Add(author);

            var descriptionCard = CreateCard(24, 92, 632, 86);
            descriptionCard.Controls.Add(MakeText(
                "Скачивание видео и фото с YouTube, Instagram, TikTok, VK Video и Rutube. " +
                "Для видео — один готовый MP4 не выше 1080p, со звуком и вшитой обложкой. " +
                "Для Instagram — одиночные фото и карусели.",
                9.5F, AppTheme.TextDark, 16, 12, 600));
            Controls.Add(descriptionCard);

            var legalCard = CreateCard(24, 190, 632, 142);
            legalCard.Controls.Add(MakeHeading("Правовая информация", 16, 10));
            legalCard.Controls.Add(MakeText(
                "Программа предназначена для сохранения видео и фото, которые вы вправе загрузить: " +
                "собственных публикаций, материалов с разрешения правообладателя, произведений в " +
                "общественном достоянии или контента, загрузка которого разрешена условиями площадки. " +
                "Она не обходит DRM, платные подписки, системы оплаты и ограничения доступа. " +
                "Ответственность за использование программы несёт пользователь.",
                9.25F, AppTheme.TextDark, 16, 32, 600));
            Controls.Add(legalCard);

            var linksCard = CreateCard(24, 344, 632, 150);
            linksCard.Controls.Add(MakeText(
                "Исходный код Download Helper: MIT. Загрузка: yt-dlp (Unlicense). " +
                "Сборка: FFmpeg 9.1 (GPL v3). JS-движок для YouTube: Deno 2.9.10 (MIT).",
                9.25F, AppTheme.TextMuted, 16, 10, 598));
            linksCard.Controls.Add(MakeLink("Исходный код на GitHub: " + AppInfo.SourceCodeUrl, AppInfo.SourceCodeUrl, 16, 50));
            linksCard.Controls.Add(MakeLink("Исходный код на сайте: " + AppInfo.SiteSourceUrl, AppInfo.SiteSourceUrl, 16, 74));
            linksCard.Controls.Add(MakeLink("Сайт программы: " + AppInfo.WebsiteUrl, AppInfo.WebsiteUrl, 16, 98));
            Controls.Add(linksCard);

            var copyright = new Label
            {
                Text = "© 2026 " + AppInfo.Author + " · " + AppInfo.AuthorUrl,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = AppTheme.TextMuted,
                AutoSize = true,
                Location = new Point(24, 508)
            };
            Controls.Add(copyright);

            var close = new RoundedButton
            {
                Location = new Point(566, 500),
                Size = new Size(90, 34),
                Text = "Закрыть",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                DialogResult = DialogResult.OK
            };
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
        }

        private static RoundedPanel CreateCard(int x, int y, int width, int height)
        {
            var card = new RoundedPanel
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = AppTheme.CardBackground
            };
            return card;
        }

        private static Label MakeHeading(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                AutoSize = true,
                Location = new Point(x, y),
                UseMnemonic = false
            };
        }

        private static Label MakeText(string text, float size, Color color, int x, int y, int width)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", size, FontStyle.Regular),
                ForeColor = color,
                AutoSize = true,
                MaximumSize = new Size(width, 0),
                Location = new Point(x, y),
                UseMnemonic = false
            };
        }

        private static LinkLabel MakeLink(string text, string url, int x, int y)
        {
            var link = new LinkLabel
            {
                Text = text,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                LinkColor = AppTheme.Link,
                ActiveLinkColor = AppTheme.AccentHover,
                VisitedLinkColor = AppTheme.Link,
                AutoSize = true,
                Location = new Point(x, y),
                UseMnemonic = false
            };
            link.LinkClicked += (sender, args) => OpenUrl(url);
            return link;
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch
            {
            }
        }
    }
}
