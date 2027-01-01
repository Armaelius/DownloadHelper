using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class QualityOption
    {
        public QualityOption(int maxHeight, string label)
        {
            MaxHeight = maxHeight;
            Label = label;
        }

        public int MaxHeight { get; private set; }
        public string Label { get; private set; }

        public override string ToString()
        {
            return Label;
        }
    }

    internal sealed class MainForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private const int EmSetCueBanner = 0x1501;
        private const int FormWidth = 760;

        private readonly AppSettings _settings;
        private readonly List<QualityOption> _qualities = new List<QualityOption>
        {
            new QualityOption(1080, "1080p"),
            new QualityOption(720, "720p"),
            new QualityOption(480, "480p")
        };
        private readonly List<RoundedButton> _qualityButtons = new List<RoundedButton>();
        private readonly List<QueueItem> _queueItems = new List<QueueItem>();
        private readonly ToolTip _toolTip = new ToolTip();

        private TextBox _urlBox;
        private TextBox _folderBox;
        private RoundedButton _folderButton;
        private FolderOpenIconButton _folderOpenButton;
        private RoundedButton _cookieButton;
        private Label _cookieStateLabel;
        private RoundedButton _downloadButton;
        private RoundedButton _cancelButton;
        private QueueIconButton _queueButton;
        private RoundedButton _themeButton;
        private Label _statusTitle;
        private Label _statusDetail;
        private ThemedProgressBar _progressBar;
        private LinkLabel _openFileLink;
        private LinkLabel _showFolderLink;
        private LinkLabel _detailsLink;
        private Label _footerLabel;
        private LinkLabel _aboutLink;
        private RoundedButton _helpButton;
        private QueueForm _queueWindow;
        private DownloadPipeServer _pipeServer;

        private bool _loadingSettings;
        private bool _toolsOk;
        private bool _isBusy;
        private bool _cancelRequested;
        private bool _closeAfterCancel;
        private bool _updateCheckStarted;
        private Process _process;
        private string _lastLogPath;
        private string _lastFinalPath;
        private DateTime _jobStartedUtc;
        private bool _queueRunning;
        private DateTime _nextAllowedStartUtc = DateTime.MinValue;
        private int _nextQueueNumber = 1;
        private QueueItem _currentQueueItem;

        public MainForm()
        {
            _settings = AppSettings.Load();
            AppTheme.SetDarkMode(_settings.DarkTheme);
            InitializeUi();
            ApplySettingsToUi();
            Activated += (sender, args) => UpdateCookieLabel();
            FormClosing += MainFormOnFormClosing;
        }


        private void InitializeUi()
        {
            SuspendLayout();
            Text = "Download Helper — видео и фото";
            Font = new Font("Segoe UI", 9.75F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(FormWidth, 452);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = AppTheme.WindowBackground;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            const int cardX = 24;
            const int cardW = 712;
            const int left = 20;
            const int right = cardW - left;
            const int labelX = 94;
            const int actionW = 104;

            var mainCard = CreateCard(cardX, 16, cardW, 258);
            var brandLabel = MakeLabel("Download Helper", 10.75F, FontStyle.Bold, AppTheme.TextDark);
            brandLabel.Location = new Point(left, 17);
            mainCard.Controls.Add(brandLabel);

            _themeButton = MakeSecondaryButton("Тёмная тема", new Point(right - 112, 12), new Size(112, 28), 8.5F);
            _themeButton.CornerRadius = 14;
            _themeButton.Name = "ThemeButton";
            _themeButton.AccessibleName = "Переключить тему";
            _themeButton.Click += (sender, args) => ToggleTheme();
            mainCard.Controls.Add(_themeButton);

            _urlBox = new TextBox
            {
                Font = new Font("Segoe UI", 12F, FontStyle.Regular),
                AccessibleName = "Ссылка на видео или фото",
                Name = "UrlBox"
            };
            var urlShell = CreateInputShell(new Point(left, 50), new Size(450, 40), _urlBox);
            mainCard.Controls.Add(urlShell);
            _urlBox.HandleCreated += (sender, args) =>
            {
                try
                {
                    SendMessage(_urlBox.Handle, EmSetCueBanner, new IntPtr(1), "Вставьте ссылку на видео или фото");
                }
                catch
                {
                }
            };
            var urlHint = MakeLabel(
                "YouTube, Instagram, TikTok, VK Video или Rutube · несколько ссылок — через пробел",
                8.25F, FontStyle.Regular, AppTheme.TextMuted);
            urlHint.Location = new Point(left, 96);
            mainCard.Controls.Add(urlHint);

            var divider = new Panel
            {
                Location = new Point(left, 117),
                Size = new Size(right - left, 1),
                BackColor = AppTheme.Border,
                TabStop = false
            };
            mainCard.Controls.Add(divider);

            var qualityLabel = MakeLabel("Качество", 9.25F, FontStyle.Regular, AppTheme.TextMuted);
            qualityLabel.Location = new Point(left, 136);
            mainCard.Controls.Add(qualityLabel);
            const int qualityY = 128;
            const int qualityW = 78;
            for (var i = 0; i < _qualities.Count; i++)
            {
                var option = _qualities[i];
                var button = MakeSecondaryButton(option.Label, new Point(labelX + i * (qualityW + 6), qualityY),
                    new Size(qualityW, 32), 9.25F);
                button.Tag = option;
                button.Name = "Quality_" + option.MaxHeight;
                button.AccessibleName = "Качество " + option.Label;
                button.Click += (sender, args) =>
                {
                    if (_loadingSettings) return;
                    var clicked = ((Control)sender).Tag as QualityOption;
                    if (clicked == null) return;
                    _settings.MaxHeight = clicked.MaxHeight;
                    UpdateQualityButtons();
                    SaveSettingsSafe();
                };
                _toolTip.SetToolTip(button, "Максимальное качество: " + option.Label + ". Чем выше, тем больше размер файла.");
                _qualityButtons.Add(button);
                mainCard.Controls.Add(button);
            }

            var qualityNote = MakeLabel("MP4 · H.264 + AAC", 8.5F, FontStyle.Regular, AppTheme.TextMuted);
            qualityNote.Location = new Point(right - TextRenderer.MeasureText(qualityNote.Text, qualityNote.Font).Width, 137);
            mainCard.Controls.Add(qualityNote);

            var folderLabel = MakeLabel("Папка", 9.25F, FontStyle.Regular, AppTheme.TextMuted);
            folderLabel.Location = new Point(left, 179);
            mainCard.Controls.Add(folderLabel);
            _folderBox = new TextBox
            {
                ReadOnly = true,
                TabStop = false,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                AccessibleName = "Папка для сохранения",
                Name = "FolderBox"
            };
            const int folderIconSize = 32;
            const int folderIconGap = 6;
            int folderBoxWidth = right - labelX - actionW - folderIconSize - folderIconGap * 2;
            var folderShell = CreateInputShell(new Point(labelX, 170),
                new Size(folderBoxWidth, 32), _folderBox);
            mainCard.Controls.Add(folderShell);
            _folderOpenButton = new FolderOpenIconButton
            {
                Location = new Point(labelX + folderBoxWidth + folderIconGap, 170),
                Size = new Size(folderIconSize, 32),
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                CornerRadius = 8,
                Name = "OpenFolderButton",
                AccessibleName = "Открыть папку в Проводнике"
            };
            _folderOpenButton.Click += (sender, args) => OpenDownloadFolder();
            mainCard.Controls.Add(_folderOpenButton);
            _folderButton = MakeSecondaryButton("Обзор…", new Point(right - actionW, 170), new Size(actionW, 32), 9.0F);
            _folderButton.Click += (sender, args) => ChooseFolder();
            mainCard.Controls.Add(_folderButton);

            var cookiesLabel = MakeLabel("Вход", 9.25F, FontStyle.Regular, AppTheme.TextMuted);
            cookiesLabel.Location = new Point(left, 219);
            mainCard.Controls.Add(cookiesLabel);
            _cookieStateLabel = new Label
            {
                Location = new Point(labelX, 210),
                Size = new Size(right - labelX - 10 - actionW, 32),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                ForeColor = AppTheme.TextMuted,
                UseMnemonic = false,
                Cursor = Cursors.Hand,
                AccessibleName = "Состояние входа"
            };
            _cookieStateLabel.Click += (sender, args) => ShowCookieHelp();
            mainCard.Controls.Add(_cookieStateLabel);
            _cookieButton = MakeSecondaryButton("Настроить…", new Point(right - actionW, 210), new Size(actionW, 32), 9.0F);
            _cookieButton.Click += (sender, args) => ChooseCookies();
            mainCard.Controls.Add(_cookieButton);

            _downloadButton = new RoundedButton
            {
                Location = new Point(left + 450 + 10, 50),
                Size = new Size(166, 40),
                Text = "Скачать",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                CornerRadius = 10,
                AccessibleName = "Скачать видео или фото",
                Name = "DownloadButton"
            };
            _downloadButton.Click += async (sender, args) => await StartDownloadAsync();
            mainCard.Controls.Add(_downloadButton);

            _queueButton = new QueueIconButton
            {
                Location = new Point(right - 38, 50),
                Size = new Size(38, 40),
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                CornerRadius = 10,
                Name = "QueueButton",
                AccessibleName = "Очередь загрузок"
            };
            _queueButton.Click += (sender, args) => ShowQueueWindow();
            mainCard.Controls.Add(_queueButton);

            var statusCard = CreateCard(cardX, 286, cardW, 122);
            _cancelButton = MakeSecondaryButton("Отмена", new Point(right - 20 - 88, 10), new Size(88, 26), 8.75F);
            _cancelButton.Name = "CancelButton";
            _cancelButton.AccessibleName = "Остановить очередь";
            _cancelButton.Visible = false;
            _cancelButton.Click += (sender, args) => RequestCancel();
            statusCard.Controls.Add(_cancelButton);
            _statusTitle = new Label
            {
                Location = new Point(left, 13),
                Size = new Size(right - left - 116, 22),
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Готово к работе",
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                UseMnemonic = false,
                Name = "StatusTitle"
            };
            statusCard.Controls.Add(_statusTitle);
            _statusDetail = new Label
            {
                Location = new Point(left, 35),
                Size = new Size(right - left, 36),
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                ForeColor = AppTheme.TextMuted,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.TopLeft,
                Name = "StatusDetail"
            };
            statusCard.Controls.Add(_statusDetail);
            _progressBar = new ThemedProgressBar
            {
                Location = new Point(left, 77),
                Size = new Size(right - left, 8),
                Minimum = 0,
                Maximum = 100,
                Visible = false,
                AccessibleName = "Прогресс загрузки",
                Name = "ProgressBar"
            };
            statusCard.Controls.Add(_progressBar);

            const int linksY = 93;
            _openFileLink = MakeLink("Открыть файл", new Point(left, linksY));
            _openFileLink.Click += (sender, args) => OpenFile();
            statusCard.Controls.Add(_openFileLink);
            int linkX = left + TextRenderer.MeasureText(_openFileLink.Text, _openFileLink.Font).Width + 16;
            _showFolderLink = MakeLink("Показать в папке", new Point(linkX, linksY));
            _showFolderLink.Click += (sender, args) => ShowInFolder();
            statusCard.Controls.Add(_showFolderLink);
            linkX += TextRenderer.MeasureText(_showFolderLink.Text, _showFolderLink.Font).Width + 16;
            _detailsLink = MakeLink("Подробности", new Point(linkX, linksY));
            _detailsLink.Click += (sender, args) => ShowLog();
            statusCard.Controls.Add(_detailsLink);
            _openFileLink.Visible = false;
            _showFolderLink.Visible = false;
            _detailsLink.Visible = false;

            _footerLabel = MakeLabel(
                AppInfo.ProductName + " " + AppInfo.Version + " · yt-dlp, FFmpeg 9.1 и Deno уже внутри",
                8.25F, FontStyle.Regular, AppTheme.TextMuted);
            _footerLabel.Location = new Point(24, 423);
            Controls.Add(_footerLabel);

            _aboutLink = MakeLink("О программе", new Point(0, 422));
            _aboutLink.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _aboutLink.Location = new Point(FormWidth - 24 - TextRenderer.MeasureText(_aboutLink.Text, _aboutLink.Font).Width, 422);
            _aboutLink.Click += (sender, args) => ShowAbout();
            Controls.Add(_aboutLink);

            _helpButton = new HelpCircleButton
            {
                Location = new Point(_aboutLink.Left - 32, 417),
                Size = new Size(24, 24),
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                CornerRadius = 12,
                Name = "HelpButton",
                AccessibleName = "Как настроить вход"
            };
            _helpButton.Click += (sender, args) => ShowCookieHelp();
            Controls.Add(_helpButton);

            _urlBox.TextChanged += (sender, args) =>
            {
                if (_downloadButton != null && _toolsOk) _downloadButton.Enabled = true;
            };
            AcceptButton = _downloadButton;
            _toolTip.SetToolTip(_folderBox, "Готовый MP4 сохраняется в эту папку.");
            _toolTip.SetToolTip(_folderOpenButton, "Открыть папку загрузок в Проводнике");
            _toolTip.SetToolTip(_cookieButton, "Необязательно. Помогает, если сайт просит войти или подтвердить возраст.");
            _toolTip.SetToolTip(_cookieStateLabel, "Текущий способ входа.");
            _toolTip.SetToolTip(_helpButton, "Как настроить вход для сайтов");
            _toolTip.SetToolTip(_queueButton, "Очередь загрузок");
            _toolTip.SetToolTip(_urlBox, "Вставьте полную ссылку на видео или фото (Ctrl+V).");
            UpdateThemeButton();
            ResumeLayout(true);
        }

        private static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            return new Label
            {
                AutoSize = true,
                Text = text,
                Font = new Font("Segoe UI", size, style),
                ForeColor = color,
                UseMnemonic = false
            };
        }

        private static LinkLabel MakeLink(string text, Point location)
        {
            return new LinkLabel
            {
                AutoSize = true,
                Text = text,
                Location = location,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                LinkColor = AppTheme.Link,
                ActiveLinkColor = AppTheme.Link,
                VisitedLinkColor = AppTheme.Link,
                LinkBehavior = LinkBehavior.HoverUnderline,
                TabStop = true
            };
        }

        private RoundedButton MakeSecondaryButton(string text, Point location, Size size, float fontSize)
        {
            return new RoundedButton
            {
                Location = location,
                Size = size,
                Text = text,
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", fontSize, FontStyle.Regular),
                CornerRadius = 8
            };
        }

        private static RoundedPanel CreateInputShell(Point location, Size size, TextBox box)
        {
            const int horizontalPadding = 12;
            var shell = new RoundedPanel
            {
                Location = location,
                Size = size,
                CornerRadius = 9,
                BackColor = AppTheme.InputBackground
            };
            box.BorderStyle = BorderStyle.None;
            box.BackColor = AppTheme.InputBackground;
            box.ForeColor = AppTheme.TextDark;
            box.AutoSize = false;
            int textHeight = box.PreferredHeight;
            box.Size = new Size(Math.Max(1, size.Width - horizontalPadding * 2), textHeight);
            box.Location = new Point(horizontalPadding, Math.Max(0, (size.Height - textHeight) / 2));
            box.Enter += (sender, args) =>
            {
                shell.BorderOverride = AppTheme.Link;
                shell.Invalidate();
            };
            box.Leave += (sender, args) =>
            {
                shell.BorderOverride = null;
                shell.Invalidate();
            };
            shell.Click += (sender, args) =>
            {
                if (box.CanFocus) box.Focus();
            };
            shell.Controls.Add(box);
            return shell;
        }

        private void ToggleTheme()
        {
            bool oldDark = AppTheme.IsDark;
            AppTheme.SetDarkMode(!oldDark);
            AppTheme.RecolorTree(this, oldDark);
            if (_queueWindow != null && !_queueWindow.IsDisposed)
            {
                AppTheme.RecolorTree(_queueWindow, oldDark);
                AppTheme.ApplyTitleBar(_queueWindow);
                _queueWindow.RefreshQueue(true);
            }
            UpdateQualityButtons();
            AppTheme.ApplyTitleBar(this);
            UpdateThemeButton();
            _settings.DarkTheme = AppTheme.IsDark;
            SaveSettingsSafe();
            Invalidate(true);
        }

        private void UpdateThemeButton()
        {
            if (_themeButton == null) return;
            _themeButton.Text = AppTheme.IsDark ? "Светлая тема" : "Тёмная тема";
            _themeButton.AccessibleName = _themeButton.Text;
            _toolTip.SetToolTip(_themeButton,
                AppTheme.IsDark ? "Переключить на светлую тему" : "Переключить на тёмную тему");
            _themeButton.Invalidate();
        }

        private Panel CreateCard(int x, int y, int width, int height)
        {
            var card = new RoundedPanel
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = AppTheme.CardBackground
            };
            Controls.Add(card);
            return card;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AppTheme.ApplyTitleBar(this);
            try
            {
                if (_urlBox != null && _urlBox.IsHandleCreated)
                {
                SendMessage(_urlBox.Handle, EmSetCueBanner, new IntPtr(1), "Вставьте ссылку на видео или фото");
                }
            }
            catch
            {
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                if (_urlBox != null && _urlBox.IsHandleCreated)
                {
                SendMessage(_urlBox.Handle, EmSetCueBanner, new IntPtr(1), "Вставьте ссылку на видео или фото");
                }
            }
            catch
            {
            }
            if (_urlBox != null && _urlBox.CanFocus) _urlBox.Focus();
            if (!_updateCheckStarted)
            {
                _updateCheckStarted = true;
                BeginUpdateCheck();
            }
            if (_pipeServer == null)
            {
                _pipeServer = new DownloadPipeServer(HandleIncomingDownloadUrl);
                _pipeServer.Start();
            }
        }

        private async void BeginUpdateCheck()
        {
            UpdateInfo update = null;
            try
            {
                update = await Task.Run(() => UpdateChecker.Check());
            }
            catch
            {
                return;
            }
            if (update == null || IsDisposed || Disposing || !IsHandleCreated || !Visible)
            {
                return;
            }
            try
            {
                using (var form = new UpdateForm(update))
                {
                    form.ShowDialog(this);
                }
            }
            catch
            {
            }
        }


        private void ApplySettingsToUi()
        {
            _loadingSettings = true;
            try
            {
                _folderBox.Text = _settings.DownloadDirectory;
                UpdateQualityButtons();
                UpdateCookieLabel();
            }
            finally
            {
                _loadingSettings = false;
            }

            try
            {
                AppPaths.EnsureDataDirectories();
            }
            catch (Exception ex)
            {
                ShowFailure("Не удалось создать рабочую папку приложения: " + ex.Message);
                _downloadButton.Enabled = false;
                return;
            }

            var missing = BundledTools.FindMissing();
            _toolsOk = missing == null;
            if (!_toolsOk)
            {
                ShowFailure("В комплекте не найдены файлы: " + missing + ". Переустановите приложение.");
                _downloadButton.Enabled = false;
                return;
            }
            SetIdleStatus();
        }

        private void SyncSettingsFromUi()
        {
            if (!string.IsNullOrWhiteSpace(_folderBox.Text)) _settings.DownloadDirectory = _folderBox.Text;
        }

        private void UpdateQualityButtons()
        {
            foreach (var button in _qualityButtons)
            {
                var option = button.Tag as QualityOption;
                bool selected = option != null && option.MaxHeight == _settings.MaxHeight;
                button.BackColor = selected ? AppTheme.Accent : AppTheme.SecondaryButton;
                button.ForeColor = selected ? AppTheme.AccentText : AppTheme.TextDark;
                button.Invalidate();
            }
        }

        private void SetQualityButtonsEnabled(bool enabled)
        {
            foreach (var button in _qualityButtons) button.Enabled = enabled;
        }

        private void SaveSettingsSafe()
        {
            try
            {
                SyncSettingsFromUi();
                if (ExtensionSetup.Activated)
                {
                    ExtensionSetup.ApplyIntegrationSettings(_settings);
                }
                _settings.Save();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Не удалось сохранить настройки: " + ex.Message);
            }
        }

        private void UpdateCookieLabel()
        {
            if (!string.IsNullOrWhiteSpace(_settings.CookieFile))
            {
                _cookieStateLabel.Text = "файл " + Path.GetFileName(_settings.CookieFile);
                _cookieStateLabel.ForeColor = AppTheme.Link;
                _toolTip.SetToolTip(_cookieStateLabel, _settings.CookieFile);
            }
            else if (!string.IsNullOrWhiteSpace(_settings.CookieBrowser))
            {
                _cookieStateLabel.Text = "браузер " + BrowserDetector.GetDisplayName(_settings.CookieBrowser);
                _cookieStateLabel.ForeColor = AppTheme.Link;
                _toolTip.SetToolTip(_cookieStateLabel, "Вход читается из браузера при запуске загрузки.");
            }
            else if (_settings.UseIntegration || ExtensionSetup.Activated)
            {
                string integrationPath;
                DateTime updatedUtc;
                if (CookieIntegration.TryGetSyncedFile(out integrationPath, out updatedUtc))
                {
                    _cookieStateLabel.Text = "расширение Chrome · " + updatedUtc.ToLocalTime().ToString("dd.MM HH:mm");
                    _cookieStateLabel.ForeColor = AppTheme.Link;
                    _toolTip.SetToolTip(_cookieStateLabel, "Вход синхронизирован расширением «Интеграция с Download Helper».\n" + integrationPath);
                }
                else
                {
                    _cookieStateLabel.Text = "Вход не настроен — нажмите [?]";
                    _cookieStateLabel.ForeColor = AppTheme.Link;
                    _toolTip.SetToolTip(_cookieStateLabel, "Подключите расширение Chrome или выберите файл входа — нажмите, чтобы открыть справку.");
                }
            }
            else
            {
                _cookieStateLabel.Text = "Вход не используется — нажмите [?]";
                _cookieStateLabel.ForeColor = AppTheme.Link;
                _toolTip.SetToolTip(_cookieStateLabel, "Вход отключён — нажмите, чтобы открыть справку.");
            }
        }

        private void ChooseFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Куда сохранять готовые MP4-файлы";
                dlg.ShowNewFolderButton = true;
                try
                {
                    if (!string.IsNullOrEmpty(_settings.DownloadDirectory) && Directory.Exists(_settings.DownloadDirectory))
                    {
                        dlg.SelectedPath = _settings.DownloadDirectory;
                    }
                }
                catch
                {
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _settings.DownloadDirectory = dlg.SelectedPath;
                    _folderBox.Text = dlg.SelectedPath;
                    SaveSettingsSafe();
                }
            }
        }

        private void OpenDownloadFolder()
        {
            var folder = _settings.DownloadDirectory;
            if (string.IsNullOrWhiteSpace(folder)) folder = _folderBox.Text;
            if (string.IsNullOrWhiteSpace(folder)) return;
            try
            {
                folder = Environment.ExpandEnvironmentVariables(folder.Trim());
                Directory.CreateDirectory(folder);
                var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                Process.Start(new ProcessStartInfo
                {
                    FileName = explorer,
                    Arguments = "\"" + folder + "\"",
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось открыть папку: " + ex.Message, "Download Helper",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ChooseCookies()
        {
            if (ExtensionSetup.Activated)
            {
                ExtensionSetup.ApplyIntegrationSettings(_settings);
            }
            var browsers = BrowserDetector.Detect();
            using (var dlg = new CookieForm(_settings.CookieBrowser, _settings.CookieFile, _settings.UseIntegration, browsers))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _settings.CookieBrowser = dlg.SelectedBrowser ?? string.Empty;
                    _settings.CookieFile = dlg.SelectedFile ?? string.Empty;
                    _settings.UseIntegration = dlg.SelectedUseIntegration;
                    ExtensionSetup.Activated = false;
                    _settings.Normalize();
                    SaveSettingsSafe();
                    UpdateCookieLabel();
                }
            }
        }

        private void ShowAbout()
        {
            using (var form = new AboutForm())
            {
                form.ShowDialog(this);
            }
        }

        private void ShowCookieHelp()
        {
            using (var form = new CookieHelpForm())
            {
                form.ShowDialog(this);
            }
        }

        private void HideResultLinks()
        {
            _openFileLink.Visible = false;
            _showFolderLink.Visible = false;
        }

        private void SetIdleStatus()
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Готово к работе";
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = "Вставьте ссылку и нажмите «Скачать». Ссылки можно добавлять подряд — они встанут в очередь.";
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowBusy(string title, string detail)
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = title;
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = detail;
            _progressBar.Visible = true;
            _progressBar.Style = ProgressBarStyle.Marquee;
            _progressBar.Value = 0;
            HideResultLinks();
            _detailsLink.Visible = false;
        }

        private void ShowSuccess(string finalPath)
        {
            _statusTitle.ForeColor = AppTheme.Good;
            _statusTitle.Text = "Готово";
            string name = finalPath;
            string size = string.Empty;
            try
            {
                var info = new FileInfo(finalPath);
                name = info.Name;
                size = "  ·  " + FormatSize(info.Length);
            }
            catch
            {
            }
            _statusDetail.ForeColor = AppTheme.TextDark;
            _statusDetail.Text = "Видео сохранено: " + name + size;
            _progressBar.Visible = true;
            _progressBar.Style = ProgressBarStyle.Blocks;
            _progressBar.Value = 100;
            _lastFinalPath = finalPath;
            _openFileLink.Visible = true;
            _showFolderLink.Visible = true;
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowSkipped(string existingPath)
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Пропущено";
            _statusDetail.ForeColor = AppTheme.TextDark;
            _statusDetail.Text = "Этот файл уже есть в папке: " + Path.GetFileName(existingPath);
            _progressBar.Visible = false;
            _lastFinalPath = existingPath;
            _openFileLink.Visible = true;
            _showFolderLink.Visible = true;
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowPhotoSuccess(InstagramPhotoResult photo)
        {
            _statusTitle.ForeColor = AppTheme.Good;
            _statusTitle.Text = "Готово";
            string detail;
            if (photo == null || string.IsNullOrEmpty(photo.FinalPath))
            {
                detail = "Фото сохранено.";
            }
            else if (!photo.Carousel || photo.TotalCount <= 1)
            {
                detail = "Фото сохранено: " + Path.GetFileName(photo.FinalPath) + "  ·  " + FormatSize(photo.Bytes);
            }
            else
            {
                string names;
                if (photo.Files != null && photo.Files.Count > 1)
                {
                    names = Path.GetFileName(photo.Files[0]) + " … " + Path.GetFileName(photo.Files[photo.Files.Count - 1]);
                }
                else
                {
                    names = Path.GetFileName(photo.FinalPath);
                }
                string counts = photo.ExistingCount > 0
                    ? "Сохранено: " + photo.SavedCount + " из " + photo.TotalCount + " (уже было: " + photo.ExistingCount + ")"
                    : "Сохранено фото: " + photo.TotalCount;
                detail = counts + "  ·  " + names + "  ·  " + FormatSize(photo.Bytes);
            }
            _statusDetail.ForeColor = AppTheme.TextDark;
            _statusDetail.Text = detail;
            _progressBar.Visible = true;
            _progressBar.Style = ProgressBarStyle.Blocks;
            _progressBar.Value = 100;
            _lastFinalPath = photo == null ? null : photo.FinalPath;
            _openFileLink.Visible = true;
            _showFolderLink.Visible = true;
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowPhotoSkipped(InstagramPhotoResult photo)
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Пропущено";
            _statusDetail.ForeColor = AppTheme.TextDark;
            if (photo == null || photo.TotalCount <= 1)
            {
                _statusDetail.Text = "Этот файл уже есть в папке: " +
                    (photo == null || string.IsNullOrEmpty(photo.FinalPath) ? string.Empty : Path.GetFileName(photo.FinalPath));
            }
            else
            {
                _statusDetail.Text = "Все фото уже есть в папке: " + photo.TotalCount + "  ·  " +
                    Path.GetFileName(photo.Files[0]) + " … " + Path.GetFileName(photo.Files[photo.Files.Count - 1]);
            }
            _progressBar.Visible = false;
            _lastFinalPath = photo == null ? null : photo.FinalPath;
            _openFileLink.Visible = true;
            _showFolderLink.Visible = true;
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowFailure(string message)
        {
            _statusTitle.ForeColor = AppTheme.Danger;
            _statusTitle.Text = "Не получилось скачать";
            _statusDetail.ForeColor = AppTheme.TextDark;
            _statusDetail.Text = message;
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private void ShowCancelled()
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Загрузка отменена";
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = "Можно вставить другую ссылку и скачать снова.";
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L)
                return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00") + " ГБ";
            if (bytes >= 1024L * 1024L)
                return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " МБ";
            return Math.Max(1, bytes / 1024) + " КБ";
        }


        private async Task StartDownloadAsync()
        {
            if (!_toolsOk) return;

            string raw = _urlBox.Text ?? string.Empty;
            var tokens = raw.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) tokens = new[] { raw };
            var normalized = new List<string>();
            foreach (var token in tokens)
            {
                string url;
                string error;
                if (!DownloadJobBuilder.TryNormalizeUrl(token, out url, out error))
                {
                    ShowInputError("Проверьте ссылку", error);
                    return;
                }
                normalized.Add(url);
            }

            SyncSettingsFromUi();
            _settings.DownloadDirectory = _settings.DownloadDirectory.Trim();
            try
            {
                Directory.CreateDirectory(_settings.DownloadDirectory);
                AppPaths.EnsureDataDirectories();
            }
            catch (Exception ex)
            {
                ShowInputError("Нет доступа к папке",
                    "Не удалось открыть папку сохранения: " + ex.Message + " Выберите другую папку.");
                return;
            }
            SaveSettingsSafe();

            string preparedCookieFile;
            string cookieBrowser;
            string cookieSourceLabel;
            if (!TryPrepareCookieContext(out preparedCookieFile, out cookieBrowser, out cookieSourceLabel)) return;
            UpdateCookieLabel();

            foreach (var url in normalized)
            {
                _queueItems.Add(new QueueItem
                {
                    Number = _nextQueueNumber++,
                    Request = new DownloadRequest
                    {
                        Url = url,
                        MaxHeight = _settings.MaxHeight,
                        OutputDirectory = _settings.DownloadDirectory,
                        CookieBrowser = cookieBrowser,
                        CookieFile = preparedCookieFile,
                        CookieSourceLabel = cookieSourceLabel
                    },
                    State = QueueItemState.Queued,
                    AddedAt = DateTime.UtcNow
                });
            }

            _urlBox.Clear();
            UpdateQueueUi();
            if (_urlBox.CanFocus) _urlBox.Focus();
            if (!_queueRunning) await RunQueueAsync();
        }

        private bool TryPrepareCookieContext(out string cookieFile, out string cookieBrowser, out string sourceLabel)
        {
            cookieFile = null;
            cookieBrowser = string.Empty;
            sourceLabel = "Вход: не используется";
            try
            {
                if (!string.IsNullOrWhiteSpace(_settings.CookieFile))
                {
                    string prepared;
                    string error;
                    if (!CookieFilePreparer.TryPrepare(_settings.CookieFile, false, out prepared, out error))
                    {
                        ShowInputError("Проверьте файл входа", error);
                        return false;
                    }
                    cookieFile = prepared;
                    sourceLabel = "Вход: файл " + _settings.CookieFile;
                    return true;
                }
                if (!string.IsNullOrWhiteSpace(_settings.CookieBrowser))
                {
                    cookieBrowser = _settings.CookieBrowser;
                    sourceLabel = "Вход: браузер " + BrowserDetector.GetDisplayName(cookieBrowser);
                    return true;
                }
                if (_settings.UseIntegration || ExtensionSetup.Activated)
                {
                    string integrationPath;
                    DateTime updatedUtc;
                    if (CookieIntegration.TryGetSyncedFile(out integrationPath, out updatedUtc))
                    {
                        string prepared;
                        string error;
                        if (!CookieFilePreparer.TryPrepare(integrationPath, true, out prepared, out error))
                        {
                            ShowInputError("Проверьте интеграцию с браузером", error);
                            return false;
                        }
                        cookieFile = prepared;
                        sourceLabel = "Вход: расширение Chrome, синхронизировано " +
                                      updatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                        return true;
                    }
                    sourceLabel = "Вход: не настроен";
                    return true;
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowInputError("Проверьте вход", "Не удалось подготовить вход: " + ex.Message);
                return false;
            }
        }

        private Task<bool> QueueExternalUrlAsync(string rawUrl)
        {
            if (!_toolsOk)
            {
                ShowFailure("Компоненты загрузки не найдены. Переустановите приложение.");
                return Task.FromResult(false);
            }
            string url;
            string error;
            if (!DownloadJobBuilder.TryNormalizeUrl(rawUrl, out url, out error))
            {
                ShowInputError("Проверьте ссылку", error);
                return Task.FromResult(false);
            }
            SyncSettingsFromUi();
            _settings.DownloadDirectory = _settings.DownloadDirectory.Trim();
            try
            {
                Directory.CreateDirectory(_settings.DownloadDirectory);
                AppPaths.EnsureDataDirectories();
            }
            catch (Exception ex)
            {
                ShowInputError("Нет доступа к папке",
                    "Не удалось открыть папку сохранения: " + ex.Message + " Выберите другую папку.");
                return Task.FromResult(false);
            }
            SaveSettingsSafe();

            string preparedCookieFile;
            string cookieBrowser;
            string cookieSourceLabel;
            if (!TryPrepareCookieContext(out preparedCookieFile, out cookieBrowser, out cookieSourceLabel))
            {
                return Task.FromResult(false);
            }
            UpdateCookieLabel();
            _queueItems.Add(new QueueItem
            {
                Number = _nextQueueNumber++,
                Request = new DownloadRequest
                {
                    Url = url,
                    MaxHeight = _settings.MaxHeight,
                    OutputDirectory = _settings.DownloadDirectory,
                    CookieBrowser = cookieBrowser,
                    CookieFile = preparedCookieFile,
                    CookieSourceLabel = cookieSourceLabel
                },
                State = QueueItemState.Queued,
                AddedAt = DateTime.UtcNow
            });
            UpdateQueueUi();
            if (!_queueRunning)
            {
                var task = RunQueueAsync();
                task.ContinueWith(t =>
                {
                    if (t.IsFaulted)
                    {
                        var message = t.Exception == null ? "неизвестная ошибка" : t.Exception.GetBaseException().Message;
                        PostUi(() => ShowFailure("Не удалось запустить очередь: " + message));
                    }
                }, TaskScheduler.Default);
            }
            return Task.FromResult(true);
        }

        private void HandleIncomingDownloadUrl(string url, Action<bool, string> reply)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    reply(false, "Приложение закрывается.");
                    return;
                }
                BeginInvoke(new Action(async () =>
                {
                    try
                    {
                        var ok = await QueueExternalUrlAsync(url);
                        reply(ok, ok ? null : "Не удалось поставить ссылку в очередь. Подробности — в окне Download Helper.");
                    }
                    catch (Exception ex)
                    {
                        reply(false, "Не удалось поставить ссылку в очередь: " + ex.Message);
                    }
                }));
            }
            catch (Exception ex)
            {
                reply(false, "Не удалось передать ссылку в приложение: " + ex.Message);
            }
        }

        private void ShowInputError(string title, string message)
        {
            _statusTitle.ForeColor = AppTheme.Danger;
            _statusTitle.Text = title;
            _statusDetail.ForeColor = AppTheme.TextDark;
            _statusDetail.Text = message;
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = false;
            if (_urlBox.CanFocus)
            {
                _urlBox.Focus();
                _urlBox.SelectAll();
            }
        }

        private void UpdateQueueUi()
        {
            int active = 0;
            foreach (var item in _queueItems)
            {
                if (item.State == QueueItemState.Queued || item.State == QueueItemState.Downloading) active++;
            }
            _queueButton.Count = active;
            _toolTip.SetToolTip(_queueButton, active > 0 ? "Очередь загрузок: " + active : "Очередь загрузок");
            if (_queueWindow != null && !_queueWindow.IsDisposed) _queueWindow.RefreshQueue();
        }

        private string BuildQueueSummary()
        {
            if (_queueItems.Count == 0) return "Очередь пуста. Вставьте ссылку и нажмите «Скачать».";
            int queued = _queueItems.Count(item => item.State == QueueItemState.Queued);
            if (_currentQueueItem != null) return "Сейчас загружается №" + _currentQueueItem.Number + " · ожидают: " + queued;
            if (_queueRunning)
            {
                int seconds = Math.Max(0, (int)Math.Ceiling((_nextAllowedStartUtc - DateTime.UtcNow).TotalSeconds));
                return "Пауза перед следующей: " + seconds + " с · ожидают: " + queued;
            }
            int ok = _queueItems.Count(item => item.State == QueueItemState.Succeeded);
            int skipped = _queueItems.Count(item => item.State == QueueItemState.Skipped);
            int failed = _queueItems.Count(item => item.State == QueueItemState.Failed);
            int cancelled = _queueItems.Count(item => item.State == QueueItemState.Cancelled);
            return "Всего: " + _queueItems.Count + " · готово: " + ok + " · пропущено: " + skipped +
                   " · ошибок: " + failed + (cancelled > 0 ? " · отменено: " + cancelled : "");
        }

        private void ShowQueueWindow()
        {
            if (_queueWindow == null || _queueWindow.IsDisposed)
            {
                var form = new QueueForm(() => _queueItems, BuildQueueSummary);
                if (_settings.QueuePositionSaved)
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = ClampQueueLocation(
                        new Point(Left + _settings.QueueOffsetX, Top + _settings.QueueOffsetY), form.Size);
                }
                form.FormClosed += (sender, args) =>
                {
                    SaveQueueWindowPosition((Form)sender);
                    _queueWindow = null;
                };
                _queueWindow = form;
                _queueWindow.Show(this);
            }
            else
            {
                if (_queueWindow.WindowState == FormWindowState.Minimized) _queueWindow.WindowState = FormWindowState.Normal;
                _queueWindow.Activate();
                _queueWindow.RefreshQueue(true);
            }
        }

        private void SaveQueueWindowPosition(Form form)
        {
            if (form == null || IsDisposed || Disposing) return;
            var bounds = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
            var offset = new Point(bounds.Left - Left, bounds.Top - Top);
            if (offset.X < -10000 || offset.X > 10000 || offset.Y < -10000 || offset.Y > 10000) return;
            _settings.QueuePositionSaved = true;
            _settings.QueueOffsetX = offset.X;
            _settings.QueueOffsetY = offset.Y;
            SaveSettingsSafe();
        }

        private Point ClampQueueLocation(Point desired, Size size)
        {
            var bounds = new Rectangle(desired, size);
            Screen target = null;
            foreach (var screen in Screen.AllScreens)
            {
                if (screen.WorkingArea.IntersectsWith(bounds))
                {
                    target = screen;
                    break;
                }
            }
            if (target == null) target = Screen.FromControl(this);
            var area = target.WorkingArea;
            int x = Math.Max(area.Left, Math.Min(area.Right - size.Width, desired.X));
            int y = Math.Max(area.Top, Math.Min(area.Bottom - size.Height, desired.Y));
            return new Point(x, y);
        }

        private async Task RunQueueAsync()
        {
            if (_queueRunning || !_toolsOk) return;
            _queueRunning = true;
            _isBusy = true;
            _cancelRequested = false;
            _cancelButton.Enabled = true;
            _cancelButton.Visible = true;
            UpdateQueueUi();
            try
            {
                while (!_cancelRequested)
                {
                    QueueItem next = null;
                    foreach (var item in _queueItems)
                    {
                        if (item.State == QueueItemState.Queued)
                        {
                            next = item;
                            break;
                        }
                    }
                    if (next == null) break;

                    string existingPath;
                    if (TryFindExistingVideoFile(next.Request, out existingPath))
                    {
                        next.State = QueueItemState.Skipped;
                        next.FinalPath = existingPath;
                        next.FinishedAt = DateTime.UtcNow;
                        _lastLogPath = null;
                        ShowSkipped(existingPath);
                        UpdateQueueUi();
                        continue;
                    }

                    int lastShown = -1;
                    while (!_cancelRequested && _nextAllowedStartUtc > DateTime.UtcNow)
                    {
                        int seconds = (int)Math.Ceiling((_nextAllowedStartUtc - DateTime.UtcNow).TotalSeconds);
                        if (seconds != lastShown)
                        {
                            lastShown = seconds;
                            int pending = _queueItems.Count(item => item.State == QueueItemState.Queued);
                            ShowQueueCooldown(TimeSpan.FromSeconds(Math.Max(0, seconds)), pending);
                            UpdateQueueUi();
                        }
                        await Task.Delay(200);
                    }
                    if (_cancelRequested) break;

                    next.State = QueueItemState.Downloading;
                    next.StartedAt = DateTime.UtcNow;
                    next.Percent = null;
                    next.Phase = null;
                    _currentQueueItem = next;
                    await RunQueueItemAsync(next);
                    _currentQueueItem = null;
                    if (next.State == QueueItemState.Succeeded || next.State == QueueItemState.Failed)
                    {
                        _nextAllowedStartUtc = DateTime.UtcNow.AddSeconds(QueuePolicy.NextDelaySeconds());
                    }
                    UpdateQueueUi();
                }
            }
            finally
            {
                bool cancelled = _cancelRequested;
                if (cancelled)
                {
                    foreach (var item in _queueItems)
                    {
                        if (item.State == QueueItemState.Queued) item.State = QueueItemState.Cancelled;
                    }
                }
                _currentQueueItem = null;
                _queueRunning = false;
                _isBusy = false;
                _cancelRequested = false;
                _cancelButton.Visible = false;
                _cancelButton.Enabled = true;
                UpdateQueueUi();
                if (cancelled) ShowQueueStopped();
                if (_closeAfterCancel)
                {
                    _closeAfterCancel = false;
                    Close();
                }
            }
        }

        private void ShowQueueCooldown(TimeSpan remaining, int pendingCount)
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Пауза перед следующей загрузкой";
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = "Осталось " + Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds)) +
                                " с · в очереди: " + pendingCount;
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = false;
        }

        private async Task RunQueueItemAsync(QueueItem item)
        {
            var request = item.Request;
            _jobStartedUtc = DateTime.UtcNow;
            _lastFinalPath = null;
            _lastLogPath = null;

            var tempDirectory = Path.Combine(AppPaths.TempDirectory, "job-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempDirectory);
            }
            catch (Exception ex)
            {
                item.State = QueueItemState.Failed;
                item.Error = "Не удалось создать временную папку: " + ex.Message;
                item.FinishedAt = DateTime.UtcNow;
                ShowFailure(item.Error);
                return;
            }

            request.TempDirectory = tempDirectory;
            ShowBusy("Получаю информацию о видео…", "Подключение к " + DownloadJobBuilder.GetSiteLabel(request.Url) + "…");

            var runtime = new DownloadRuntime();
            var stopwatch = Stopwatch.StartNew();
            var process = (Process)null;
            Exception startError = null;
            var exitCode = -1;
            for (var attempt = 1; attempt <= DownloadRetryPolicy.MaxAttempts; attempt++)
            {
                if (_cancelRequested) break;
                runtime.BeginAttempt(attempt, DownloadRetryPolicy.MaxAttempts);
                exitCode = -1;
                startError = null;
                if (attempt > 1)
                {
                    ShowBusy("Загрузка не началась", "Повторная попытка " + attempt + " из " + DownloadRetryPolicy.MaxAttempts + "…");
                    TryDeleteDirectory(tempDirectory);
                    try
                    {
                        Directory.CreateDirectory(tempDirectory);
                    }
                    catch (Exception ex)
                    {
                        startError = ex;
                        runtime.AddErrorLine("ERROR: " + ex.Message);
                    }
                    await Task.Delay(1000).ConfigureAwait(true);
                    if (_cancelRequested) break;
                }
                process = null;
                if (startError == null)
                {
                    try
                    {
                        var psi = BuildStartInfo(DownloadJobBuilder.BuildArguments(request));
                        process = new Process { StartInfo = psi };
                        if (!process.Start()) throw new InvalidOperationException("Компонент загрузки не запустился.");
                        _process = process;
                    }
                    catch (Exception ex)
                    {
                        startError = ex;
                        runtime.AddErrorLine("ERROR: " + ex.Message);
                        try { if (process != null) process.Dispose(); } catch { }
                        process = null;
                        _process = null;
                    }
                }
                if (process != null && startError == null)
                {
                    try
                    {
                        var outTask = Task.Run(() => ReadStream(process.StandardOutput, line => OnStdout(line, runtime)));
                        var errTask = Task.Run(() => ReadStream(process.StandardError, line => OnStderr(line, runtime)));
                        await Task.WhenAll(outTask, errTask).ConfigureAwait(true);
                        await Task.Run(() => process.WaitForExit()).ConfigureAwait(true);
                        exitCode = process.ExitCode;
                    }
                    catch (Exception ex)
                    {
                        startError = ex;
                        runtime.AddErrorLine("ERROR: " + ex.Message);
                    }
                    finally
                    {
                        if (ReferenceEquals(_process, process)) _process = null;
                        try { process.Dispose(); } catch { }
                        process = null;
                    }
                }
                if (_cancelRequested) break;
                if (startError == null && exitCode == 0) break;
                if (runtime.DownloadStarted) break;
                string fallbackShortcode;
                var photoFallback = startError == null && exitCode != 0 &&
                                    InstagramPhotoDownloader.IsPhotoFallbackError(runtime.LastErrorLine) &&
                                    InstagramPhotoDownloader.TryGetPhotoShortcode(request.Url, out fallbackShortcode);
                if (!DownloadRetryPolicy.ShouldRetry(attempt, DownloadRetryPolicy.MaxAttempts, runtime.DownloadStarted,
                        _cancelRequested, photoFallback, startError, exitCode))
                {
                    break;
                }
            }
            stopwatch.Stop();
            runtime.AddLogLine("Попыток запуска: " + runtime.Attempts + " из " + DownloadRetryPolicy.MaxAttempts);
            var cancelled = _cancelRequested;

            string finalPath = null;
            string skippedPath = null;
            string failure = null;
            InstagramPhotoResult photoResult = null;
            bool photoMode = false;
            string photoShortcode;
            if (!cancelled && startError == null && exitCode != 0 &&
                InstagramPhotoDownloader.IsPhotoFallbackError(runtime.LastErrorLine) &&
                InstagramPhotoDownloader.TryGetPhotoShortcode(request.Url, out photoShortcode))
            {
                ShowBusy("Получаю фото из Instagram…", "Открываю публикацию…");
                var photoRequest = request;
                photoResult = await Task.Run(() => InstagramPhotoDownloader.Download(photoRequest));
                photoMode = true;
            }
            if (startError != null)
            {
                failure = "Не удалось запустить загрузку: " + startError.Message;
                if (runtime.Attempts > 1 && !runtime.DownloadStarted)
                {
                    failure = "Не удалось начать загрузку после " + runtime.Attempts + " попыток. " + failure;
                }
            }
            else if (cancelled)
            {
            }
            else if (photoMode)
            {
                if (photoResult != null && photoResult.Success)
                {
                    if (photoResult.AlreadyExists) skippedPath = photoResult.FinalPath;
                    else finalPath = photoResult.FinalPath;
                }
                else
                {
                    failure = photoResult == null ? "Не удалось получить фото из Instagram." : photoResult.Error;
                }
            }
            else if (exitCode == 0)
            {
                if (!string.IsNullOrWhiteSpace(runtime.AlreadyDownloadedPath))
                {
                    skippedPath = ResolveDownloadedPath(request.OutputDirectory, runtime.AlreadyDownloadedPath);
                }
                if (skippedPath == null)
                {
                    finalPath = ValidateFinalFile(runtime, request.OutputDirectory);
                    if (finalPath == null)
                    {
                        failure = "Загрузка завершилась, но итоговый MP4 не найден. Нажмите «Подробности» — там вывод yt-dlp.";
                    }
                }
            }
            else
            {
                failure = DownloadJobBuilder.BuildFriendlyError(runtime, exitCode,
                    !string.IsNullOrWhiteSpace(request.CookieBrowser) || !string.IsNullOrWhiteSpace(request.CookieFile));
                if (runtime.Attempts > 1 && !runtime.DownloadStarted)
                {
                    failure = "Не удалось начать загрузку после " + runtime.Attempts + " попыток. " + failure;
                }
            }

            var logText = photoMode
                ? BuildInstagramPhotoLog(request, photoResult, stopwatch.Elapsed)
                : BuildLogText(request, runtime, exitCode, startError, skippedPath ?? finalPath, cancelled, stopwatch.Elapsed);
            _lastLogPath = TrySaveLog(logText);
            item.LogPath = _lastLogPath;

            try { if (process != null) process.Dispose(); } catch { }
            _process = null;
            TryDeleteDirectory(tempDirectory);
            item.FinishedAt = DateTime.UtcNow;

            if (cancelled)
            {
                item.State = QueueItemState.Cancelled;
            }
            else if (skippedPath != null)
            {
                item.State = QueueItemState.Skipped;
                item.FinalPath = skippedPath;
                item.Error = null;
                if (photoMode && photoResult != null && photoResult.TotalCount > 1) ShowPhotoSkipped(photoResult);
                else ShowSkipped(skippedPath);
            }
            else if (failure != null)
            {
                item.State = QueueItemState.Failed;
                item.Error = failure;
                item.FinalPath = null;
                ShowFailure(failure);
            }
            else if (finalPath != null)
            {
                item.State = QueueItemState.Succeeded;
                item.FinalPath = finalPath;
                item.Error = null;
                if (photoMode) ShowPhotoSuccess(photoResult);
                else ShowSuccess(finalPath);
            }
            else
            {
                item.State = QueueItemState.Failed;
                item.Error = "Не удалось определить результат загрузки. Нажмите «Подробности».";
                ShowFailure(item.Error);
            }
        }

        private void ShowQueueStopped()
        {
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Очередь остановлена";
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = "Текущая загрузка и ожидающие ссылки отменены.";
            _progressBar.Visible = false;
            HideResultLinks();
            _detailsLink.Visible = !string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath);
        }

        private ProcessStartInfo BuildStartInfo(List<string> argumentList)
        {
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(AppPaths.ToolsDirectory, "yt-dlp.exe"),
                Arguments = BuildArgumentLine(argumentList),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = AppPaths.ToolsDirectory
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            var oldPath = psi.EnvironmentVariables["PATH"] ?? string.Empty;
            psi.EnvironmentVariables["PATH"] = AppPaths.ToolsDirectory + ";" + oldPath;
            return psi;
        }

        private static string BuildArgumentLine(IEnumerable<string> args)
        {
            return string.Join(" ", args.Select(QuoteArgument));
        }

        private static string QuoteArgument(string arg)
        {
            arg = arg ?? string.Empty;
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
            var sb = new StringBuilder();
            sb.Append('"');
            var backslashes = 0;
            foreach (var ch in arg)
            {
                if (ch == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (ch == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                    continue;
                }
                if (backslashes > 0) sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(ch);
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static void ReadStream(StreamReader reader, Action<string> onLine)
        {
            try
            {
                string line;
                while ((line = reader.ReadLine()) != null) onLine(line);
            }
            catch
            {
            }
        }

        private void OnStdout(string line, DownloadRuntime runtime)
        {
            string existingPath;
            if (DownloadJobBuilder.TryParseAlreadyDownloaded(line, out existingPath))
            {
                runtime.DownloadStarted = true;
                runtime.AlreadyDownloadedPath = existingPath;
                runtime.AddLogLine(line);
                return;
            }
            string title;
            if (DownloadJobBuilder.TryParseTitle(line, out title))
            {
                runtime.Title = title;
                return;
            }
            string finalPath;
            if (DownloadJobBuilder.TryParseFinalPath(line, out finalPath))
            {
                runtime.DownloadStarted = true;
                runtime.FinalPath = finalPath;
                return;
            }
            DownloadProgress progress;
            if (DownloadJobBuilder.TryParseProgress(line, out progress))
            {
                runtime.DownloadStarted = true;
                var item = _currentQueueItem;
                PostUi(() => ApplyProgress(item, progress));
                return;
            }
            var trimmed = line == null ? string.Empty : line.TrimStart();
            if (trimmed.StartsWith("[download] Destination:", StringComparison.OrdinalIgnoreCase))
            {
                runtime.DownloadStarted = true;
            }
            else if (trimmed.StartsWith("[download] ", StringComparison.OrdinalIgnoreCase) && trimmed.IndexOf('%') >= 0)
            {
                runtime.DownloadStarted = true;
            }
            runtime.AddLogLine(line);
        }

        private void OnStderr(string line, DownloadRuntime runtime)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            runtime.AddLogLine("[stderr] " + line);
            runtime.AddErrorLine(line);
        }

        private void ApplyProgress(QueueItem item, DownloadProgress progress)
        {
            if (!_isBusy || item == null || !ReferenceEquals(item, _currentQueueItem)) return;
            item.Phase = progress.Phase;
            item.Percent = (int)Math.Round(progress.Percent);
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = progress.Phase;
            if (progress.Percent >= 99.95)
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
                _statusDetail.Text = "Загрузка завершена — готовлю итоговый файл…";
                _statusDetail.ForeColor = AppTheme.TextMuted;
                return;
            }
            _progressBar.Style = ProgressBarStyle.Blocks;
            _progressBar.Value = (int)Math.Round(progress.Percent);
            var details = progress.Percent.ToString("0") + "%";
            if (IsKnown(progress.Speed)) details += "  ·  " + progress.Speed;
            if (IsKnown(progress.Eta)) details += "  ·  осталось " + progress.Eta;
            _statusDetail.Text = details;
            _statusDetail.ForeColor = AppTheme.TextMuted;
        }

        private static bool IsKnown(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var v = value.Trim();
            if (string.Equals(v, "NA", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(v, "N/A", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(v, "Unknown", StringComparison.OrdinalIgnoreCase)) return false;
            if (v.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private void PostUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(action); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void RequestCancel()
        {
            if (!_isBusy || _cancelRequested) return;
            _cancelRequested = true;
            _cancelButton.Enabled = false;
            _statusTitle.ForeColor = AppTheme.TextDark;
            _statusTitle.Text = "Останавливаю очередь…";
            _statusDetail.ForeColor = AppTheme.TextMuted;
            _statusDetail.Text = "Прерываю текущую загрузку и очищаю ожидающие ссылки.";
            _progressBar.Visible = true;
            _progressBar.Style = ProgressBarStyle.Marquee;
            KillProcessTree();
        }

        private void KillProcessTree()
        {
            var proc = _process;
            if (proc == null) return;
            try
            {
                if (proc.HasExited) return;
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                    Arguments = "/PID " + proc.Id + " /T /F",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var killer = Process.Start(psi))
                {
                    if (killer != null) killer.WaitForExit(5000);
                }
            }
            catch
            {
            }
            try { if (!proc.HasExited) proc.Kill(); } catch { }
        }

        private string ValidateFinalFile(DownloadRuntime runtime, string outputDirectory)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(runtime.FinalPath) && File.Exists(runtime.FinalPath) &&
                    new FileInfo(runtime.FinalPath).Length > 0)
                {
                    return runtime.FinalPath;
                }
            }
            catch
            {
            }

            try
            {
                var newest = Directory.EnumerateFiles(outputDirectory, "*.mp4")
                    .Select(path => new FileInfo(path))
                    .Where(info => info.LastWriteTimeUtc >= _jobStartedUtc.AddSeconds(-2))
                    .OrderByDescending(info => info.LastWriteTimeUtc)
                    .FirstOrDefault();
                return newest == null ? null : newest.FullName;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryFindExistingVideoFile(DownloadRequest request, out string existingPath)
        {
            existingPath = null;
            string videoId;
            if (!DownloadJobBuilder.TryGetVideoId(request.Url, out videoId)) return false;
            try
            {
                if (!Directory.Exists(request.OutputDirectory)) return false;
                var pattern = new Regex(" \\[" + Regex.Escape(videoId) + "\\] " + request.MaxHeight + "p\\.mp4$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                foreach (var path in Directory.EnumerateFiles(request.OutputDirectory, "*.mp4"))
                {
                    if (!pattern.IsMatch(Path.GetFileName(path))) continue;
                    var info = new FileInfo(path);
                    if (info.Length <= 0) continue;
                    existingPath = info.FullName;
                    return true;
                }
            }
            catch
            {
            }
            string photoShortcode;
            if (InstagramPhotoDownloader.TryGetPhotoShortcode(request.Url, out photoShortcode))
            {
                try
                {
                    var photoPath = InstagramPhotoDownloader.GetTargetPath(request.OutputDirectory, photoShortcode);
                    if (File.Exists(photoPath) && new FileInfo(photoPath).Length > 0)
                    {
                        existingPath = photoPath;
                        return true;
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        private static string ResolveDownloadedPath(string outputDirectory, string reportedPath)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(reportedPath) && File.Exists(reportedPath) &&
                    new FileInfo(reportedPath).Length > 0)
                {
                    return reportedPath;
                }
                if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory)) return null;
                var reportedName = Path.GetFileName(reportedPath ?? string.Empty);
                var match = Regex.Match(reportedName, " \\[[A-Za-z0-9_-]{5,64}\\] \\d+p\\.mp4$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!match.Success) return null;
                var suffix = reportedName.Substring(match.Index);
                foreach (var path in Directory.EnumerateFiles(outputDirectory, "*.mp4"))
                {
                    if (!Path.GetFileName(path).EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                    var info = new FileInfo(path);
                    if (info.Length <= 0) continue;
                    return info.FullName;
                }
            }
            catch
            {
            }
            return null;
        }

        private void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    if (!Directory.Exists(path)) return;
                    Directory.Delete(path, true);
                    return;
                }
                catch
                {
                    System.Threading.Thread.Sleep(150);
                }
            }
        }

        private string BuildLogText(DownloadRequest request, DownloadRuntime runtime, int exitCode,
            Exception startError, string finalPath, bool cancelled, TimeSpan elapsed)
        {
            var sb = new StringBuilder();
            sb.AppendLine(AppInfo.ProductName + " " + AppInfo.Version + " — журнал загрузки");
            sb.AppendLine("Дата: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Ссылка: " + request.Url);
            sb.AppendLine("Качество: до " + request.MaxHeight + "p; контейнер MP4");
            sb.AppendLine("Папка: " + request.OutputDirectory);
            if (!string.IsNullOrEmpty(request.CookieSourceLabel)) sb.AppendLine(request.CookieSourceLabel);
            else if (!string.IsNullOrEmpty(request.CookieFile)) sb.AppendLine("Вход: файл " + request.CookieFile);
            else if (!string.IsNullOrEmpty(request.CookieBrowser)) sb.AppendLine("Вход: браузер " + request.CookieBrowser);
            else sb.AppendLine("Вход: не используется");
            sb.AppendLine("Компоненты: " + BundledTools.VersionSummary);
            sb.AppendLine("Код выхода yt-dlp: " + exitCode);
            sb.AppendLine("Попыток запуска: " + runtime.Attempts + " из " + DownloadRetryPolicy.MaxAttempts);
            sb.AppendLine("Время: " + elapsed.TotalSeconds.ToString("0.0") + " с");
            if (cancelled) sb.AppendLine("Статус: отменено пользователем");
            if (startError != null) sb.AppendLine("Ошибка запуска: " + startError);
            if (!string.IsNullOrEmpty(runtime.Title)) sb.AppendLine("Название: " + runtime.Title);
            if (!string.IsNullOrEmpty(finalPath)) sb.AppendLine("Итоговый файл: " + finalPath);
            sb.AppendLine();
            sb.AppendLine("----- Вывод yt-dlp -----");
            if (runtime.LogLines.Count == 0)
            {
                sb.AppendLine("(yt-dlp не вывел дополнительных сообщений)");
            }
            foreach (var line in runtime.LogLines) sb.AppendLine(line);
            return sb.ToString();
        }

        private string BuildInstagramPhotoLog(DownloadRequest request, InstagramPhotoResult photo, TimeSpan elapsed)
        {
            var sb = new StringBuilder();
            sb.AppendLine(AppInfo.ProductName + " " + AppInfo.Version + " — журнал загрузки");
            sb.AppendLine("Дата: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Ссылка: " + request.Url);
            sb.AppendLine("Тип: " + (photo != null && photo.Carousel ? "карусель Instagram" : "одиночное фото Instagram"));
            sb.AppendLine("Папка: " + request.OutputDirectory);
            if (!string.IsNullOrEmpty(request.CookieSourceLabel)) sb.AppendLine(request.CookieSourceLabel);
            sb.AppendLine("Время: " + elapsed.TotalSeconds.ToString("0.0") + " с");
            if (photo != null && photo.Success)
            {
                if (photo.AlreadyExists) sb.AppendLine("Статус: фото уже были в папке");
                else if (photo.ExistingCount > 0) sb.AppendLine("Статус: сохранено " + photo.SavedCount + " из " + photo.TotalCount + ", уже было: " + photo.ExistingCount);
                else sb.AppendLine("Статус: фото сохранено");
                sb.AppendLine("Всего фото: " + photo.TotalCount);
                if (photo.TotalCount > 1)
                {
                    foreach (var file in photo.Files) sb.AppendLine("Файл: " + file);
                }
                else
                {
                    sb.AppendLine("Файл: " + photo.FinalPath);
                }
                sb.AppendLine("Размер: " + photo.Bytes + " байт");
            }
            else
            {
                sb.AppendLine("Статус: ошибка");
                sb.AppendLine("Ошибка: " + (photo == null ? "не удалось получить фото" : photo.Error));
            }
            return sb.ToString();
        }

        private string TrySaveLog(string text)
        {
            try
            {
                AppPaths.EnsureDataDirectories();
                var name = "download-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log";
                var path = Path.Combine(AppPaths.LogsDirectory, name);
                File.WriteAllText(path, text, new UTF8Encoding(false));
                return path;
            }
            catch
            {
                return null;
            }
        }

        private void ShowLog()
        {
            if (string.IsNullOrEmpty(_lastLogPath) || !File.Exists(_lastLogPath)) return;
            try
            {
                var text = File.ReadAllText(_lastLogPath, Encoding.UTF8);
                using (var form = new LogForm("Журнал загрузки — Download Helper", text))
                {
                    form.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось открыть журнал: " + ex.Message, "Download Helper",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenFile()
        {
            if (string.IsNullOrEmpty(_lastFinalPath) || !File.Exists(_lastFinalPath)) return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _lastFinalPath, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось открыть файл: " + ex.Message, "Download Helper",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowInFolder()
        {
            if (string.IsNullOrEmpty(_lastFinalPath) || !File.Exists(_lastFinalPath)) return;
            try
            {
                var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                Process.Start(new ProcessStartInfo
                {
                    FileName = explorer,
                    Arguments = "/select,\"" + _lastFinalPath + "\"",
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось открыть папку: " + ex.Message, "Download Helper",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }


        private void MainFormOnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_isBusy)
            {
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    var answer = MessageBox.Show(this,
                        "Идёт загрузка или очередь ещё не пуста. Остановить очередь и закрыть программу?",
                        "Download Helper", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2);
                    if (answer != DialogResult.Yes)
                    {
                        e.Cancel = true;
                        return;
                    }
                }
                _closeAfterCancel = true;
                e.Cancel = true;
                RequestCancel();
                return;
            }
            SaveSettingsSafe();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_pipeServer != null)
                {
                    _pipeServer.Dispose();
                    _pipeServer = null;
                }
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
