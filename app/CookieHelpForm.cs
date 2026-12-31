using System;
using System.Drawing;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class CookieHelpForm : Form
    {
        private const int TextWidth = 640;

        public CookieHelpForm()
        {
            Text = "Как настроить вход";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(700, 720);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = AppTheme.WindowBackground;
            Padding = new Padding(22, 18, 22, 16);
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = AppTheme.WindowBackground,
                Padding = new Padding(0)
            };
            Controls.Add(flow);

            AddText(flow, "Как настроить вход", 15F, FontStyle.Bold, AppTheme.TextDark, 8);
            AddText(flow,
                "Обычно загрузка работает без входа. Если сайт (YouTube, Instagram, TikTok, VK Video или Rutube) просит войти, подтвердить возраст или что вы не робот — выберите способ ниже.",
                9.75F, FontStyle.Regular, AppTheme.TextMuted, 12);

            AddText(flow, "Способ 1 — расширение «Интеграция с Download Helper»", 11F, FontStyle.Bold, AppTheme.TextDark, 4);
            AddText(flow,
                "1. Нажмите «Подключить расширение…» ниже — программа подготовит расширение, скопирует его путь и откроет chrome://extensions в Chrome.\n2. В Chrome включите «Режим разработчика», нажмите «Загрузить распакованное расширение», вставьте путь (Ctrl+V), нажмите Enter и «Выбрать папку».\n3. Убедитесь, что появилась карточка «Интеграция с Download Helper» 1.0.3. Закройте окна «ОК» и «Понятно»; Chrome можно закрыть — расширение останется в профиле.\n4. Вернитесь в Download Helper — в строке «Вход» появится «расширение Chrome · дата и время». Откройте Chrome и войдите на нужные сайты: расширение само передаст вход приложению в «Загрузки\\DownloadHelper-Integration\\login.txt» (кнопка «Синхронизировать вход» сохраняет сразу).\n5. Chrome 137 и новее не разрешает автоматически загружать распакованные расширения, поэтому загрузка ручная — один раз.",
                9.75F, FontStyle.Regular, AppTheme.TextDark, 6);

            var connect = new RoundedButton
            {
                Size = new Size(220, 36),
                Text = "Подключить расширение…",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 12)
            };
            connect.Click += (sender, args) => ExtensionSetup.TryConnect(this);
            flow.Controls.Add(connect);

            AddText(flow, "Способ 2 — вход из браузера", 11F, FontStyle.Bold, AppTheme.TextDark, 4);
            AddText(flow,
                "Нажмите «Настроить…» в строке «Вход», выберите браузер, где выполнен вход, и нажмите «Сохранить выбор». Chrome и Edge на Windows 11 иногда не отдают вход напрямую — тогда используйте способ 1 или 3.",
                9.75F, FontStyle.Regular, AppTheme.TextDark, 12);

            AddText(flow, "Способ 3 — файл входа", 11F, FontStyle.Bold, AppTheme.TextDark, 4);
            AddText(flow,
                "В окне «Настроить…» выберите «Файл cookies.txt (Netscape) или JSON» → «Выбрать файл…». Подходят .txt в формате Netscape и .json-экспорт входа; JSON переводится автоматически. Файл можно получить, например, через расширение Get cookies.txt LOCALLY или наш плагин интеграции.",
                9.75F, FontStyle.Regular, AppTheme.TextDark, 8);
            AddText(flow,
                "Любой файл входа даёт доступ к аккаунтам. Не передавайте его другим людям и не публикуйте.",
                9F, FontStyle.Regular, AppTheme.TextMuted, 10);

            var close = new RoundedButton
            {
                Size = new Size(130, 36),
                Text = "Понятно",
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Margin = new Padding(0, 4, 0, 0)
            };
            flow.Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
        }

        private static void AddText(FlowLayoutPanel flow, string text, float size, FontStyle style, Color color,
            int bottomMargin)
        {
            var label = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(TextWidth, 0),
                Text = text,
                Font = new Font("Segoe UI", size, style),
                ForeColor = color,
                Margin = new Padding(0, 0, 0, bottomMargin),
                UseMnemonic = false
            };
            flow.Controls.Add(label);
        }
    }
}
