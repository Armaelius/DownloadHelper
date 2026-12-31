using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class CookieForm : Form
    {
        private readonly List<RadioButton> _browserRadios = new List<RadioButton>();
        private readonly RadioButton _integrationRadio;
        private readonly RadioButton _noneRadio;
        private readonly RadioButton _fileRadio;
        private readonly Label _integrationStatus;
        private readonly Label _fileLabel;
        private readonly Button _chooseFileButton;
        private readonly Button _connectButton;
        private readonly ToolTip _toolTip = new ToolTip();
        private string _filePath;

        public CookieForm(string currentBrowser, string currentFile, bool useIntegration, List<BrowserInfo> detectedBrowsers)
        {
            SelectedBrowser = string.Empty;
            SelectedFile = string.Empty;
            SelectedUseIntegration = false;
            _filePath = currentFile ?? string.Empty;

            Text = "Вход в браузере";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(630, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = AppTheme.WindowBackground;
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);
            Padding = new Padding(22, 18, 22, 16);

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = AppTheme.WindowBackground,
                Padding = new Padding(0)
            };

            var title = new Label
            {
                AutoSize = true,
                Text = "Вход в браузере",
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                Margin = new Padding(0, 0, 0, 6)
            };
            flow.Controls.Add(title);

            var intro = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(565, 0),
                Text = "Для обычных видео и фото вход не нужен. Он помогает, если сайт просит войти, подтвердить возраст или что вы не робот. Данные входа используются только на этом компьютере.",
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 0, 0, 12)
            };
            flow.Controls.Add(intro);

            _integrationRadio = new RadioButton
            {
                AutoSize = true,
                Text = "Интеграция с расширением Chrome (рекомендуется)",
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.WindowBackground,
                Margin = new Padding(0, 0, 0, 3)
            };
            flow.Controls.Add(_integrationRadio);

            _integrationStatus = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(545, 0),
                ForeColor = AppTheme.TextMuted,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Regular),
                Margin = new Padding(18, 0, 0, 4)
            };
            flow.Controls.Add(_integrationStatus);

            _connectButton = new Button
            {
                AutoSize = false,
                Size = new Size(210, 30),
                Text = "Подключить Chrome…",
                FlatStyle = FlatStyle.Flat,
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                FlatAppearance = { BorderSize = 0 },
                Cursor = Cursors.Hand,
                Margin = new Padding(18, 0, 0, 10)
            };
            _connectButton.Click += (sender, args) =>
            {
                if (ExtensionSetup.TryConnect(this)) _integrationRadio.Checked = true;
                UpdateIntegrationStatus();
            };
            flow.Controls.Add(_connectButton);

            var browserLabel = new Label
            {
                AutoSize = true,
                Text = "Или брать вход из браузера:",
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 0, 0, 4)
            };
            flow.Controls.Add(browserLabel);

            var browsers = new List<BrowserInfo>(detectedBrowsers ?? new List<BrowserInfo>());
            var current = (currentBrowser ?? string.Empty).Trim().ToLowerInvariant();
            var hasCurrent = false;
            foreach (var b in browsers)
            {
                if (b.Id == current) hasCurrent = true;
            }
            if (!string.IsNullOrEmpty(current) && !hasCurrent)
            {
                browsers.Add(new BrowserInfo(current, BrowserDetector.GetDisplayName(current) + " (сохранённый выбор)"));
            }

            foreach (var browser in browsers)
            {
                var radio = new RadioButton
                {
                    AutoSize = true,
                    Text = browser.DisplayName,
                    Tag = browser.Id,
                    ForeColor = AppTheme.TextDark,
                    BackColor = AppTheme.WindowBackground,
                    Margin = new Padding(18, 0, 0, 3)
                };
                _browserRadios.Add(radio);
                flow.Controls.Add(radio);
            }
            if (browsers.Count == 0)
            {
                flow.Controls.Add(new Label
                {
                    AutoSize = true,
                    Text = "Установленные браузеры не найдены — используйте расширение или файл входа.",
                    ForeColor = AppTheme.TextMuted,
                    Margin = new Padding(18, 0, 0, 4)
                });
            }

            var orLabel = new Label
            {
                AutoSize = true,
                Text = "Или использовать готовый файл входа:",
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 8, 0, 4)
            };
            flow.Controls.Add(orLabel);

            _fileRadio = new RadioButton
            {
                AutoSize = true,
                Text = "Файл cookies.txt (Netscape) или JSON",
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.WindowBackground,
                Margin = new Padding(0, 0, 0, 4)
            };
            _fileRadio.CheckedChanged += (sender, args) => UpdateFileControls();
            flow.Controls.Add(_fileRadio);

            var fileRow = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.WindowBackground,
                Margin = new Padding(18, 0, 0, 4)
            };
            _chooseFileButton = new Button
            {
                AutoSize = false,
                Size = new Size(145, 32),
                Text = "Выбрать файл…",
                FlatStyle = FlatStyle.Flat,
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                FlatAppearance = { BorderSize = 0 },
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            _chooseFileButton.Click += (sender, args) => ChooseCookieFile();
            fileRow.Controls.Add(_chooseFileButton);
            _fileLabel = new Label
            {
                AutoSize = false,
                Size = new Size(350, 24),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 5, 0, 0)
            };
            fileRow.Controls.Add(_fileLabel);
            flow.Controls.Add(fileRow);

            _noneRadio = new RadioButton
            {
                AutoSize = true,
                Text = "Не использовать вход",
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.WindowBackground,
                Margin = new Padding(0, 6, 0, 8)
            };
            flow.Controls.Add(_noneRadio);

            var note = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(565, 0),
                Text = "Файлы .txt и .json читаются локально; JSON автоматически переводится в нужный формат. Файл входа даёт доступ к аккаунтам — не передавайте его другим людям.",
                ForeColor = AppTheme.TextMuted,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Regular),
                Margin = new Padding(0, 0, 0, 10)
            };
            flow.Controls.Add(note);

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.WindowBackground,
                Margin = new Padding(0, 4, 0, 0)
            };
            var ok = new RoundedButton
            {
                Size = new Size(150, 38),
                Text = "Сохранить выбор",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Margin = new Padding(0, 0, 10, 0)
            };
            var cancel = new RoundedButton
            {
                Size = new Size(110, 38),
                Text = "Отмена",
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular)
            };
            ok.Click += OkOnClick;
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            flow.Controls.Add(buttons);

            Controls.Add(flow);
            AcceptButton = ok;
            CancelButton = cancel;

            var browserMatched = false;
            if (!string.IsNullOrEmpty(current))
            {
                foreach (var r in _browserRadios)
                {
                    if (string.Equals((string)r.Tag, current, StringComparison.OrdinalIgnoreCase))
                    {
                        r.Checked = true;
                        browserMatched = true;
                    }
                }
            }
            if (!string.IsNullOrEmpty(_filePath)) _fileRadio.Checked = true;
            if (!_fileRadio.Checked && !browserMatched)
            {
                if (useIntegration) _integrationRadio.Checked = true;
                else _noneRadio.Checked = true;
            }
            UpdateIntegrationStatus();
            UpdateFileControls();
        }

        public string SelectedBrowser { get; private set; }
        public string SelectedFile { get; private set; }
        public bool SelectedUseIntegration { get; private set; }

        private bool AnyBrowserChecked()
        {
            foreach (var r in _browserRadios) if (r.Checked) return true;
            return false;
        }

        private void UpdateIntegrationStatus()
        {
            string path;
            DateTime updatedUtc;
            if (CookieIntegration.TryGetSyncedFile(out path, out updatedUtc))
            {
                _integrationStatus.Text = "Вход синхронизирован: " + updatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm") + ".";
                _toolTip.SetToolTip(_integrationStatus, path);
            }
            else
            {
                _integrationStatus.Text = "Вход ещё не синхронизирован. Подключите расширение и войдите на нужные сайты в Chrome.";
                _toolTip.SetToolTip(_integrationStatus, "Файл входа появится после синхронизации в папке «Загрузки».");
            }
        }

        private void UpdateFileControls()
        {
            _fileLabel.Text = string.IsNullOrEmpty(_filePath) ? "файл не выбран" : Path.GetFileName(_filePath);
            _toolTip.SetToolTip(_fileLabel, string.IsNullOrEmpty(_filePath) ? string.Empty : _filePath);
            _chooseFileButton.Enabled = _fileRadio.Checked;
        }

        private void ChooseCookieFile()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Выберите файл входа (cookies.txt или JSON)";
                dlg.Filter = "Файлы входа (*.txt;*.json)|*.txt;*.json|Все файлы (*.*)|*.*";
                dlg.CheckFileExists = true;
                try
                {
                    if (!string.IsNullOrEmpty(_filePath) && File.Exists(_filePath))
                    {
                        dlg.InitialDirectory = Path.GetDirectoryName(_filePath);
                    }
                }
                catch
                {
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _filePath = dlg.FileName;
                    _fileRadio.Checked = true;
                    UpdateFileControls();
                }
            }
        }

        private void OkOnClick(object sender, EventArgs e)
        {
            if (_integrationRadio.Checked)
            {
                SelectedUseIntegration = true;
                SelectedBrowser = string.Empty;
                SelectedFile = string.Empty;
            }
            else if (_fileRadio.Checked)
            {
                if (string.IsNullOrWhiteSpace(_filePath) || !File.Exists(_filePath))
                {
                    MessageBox.Show(this, "Сначала выберите существующий файл входа.", "Download Helper",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string prepared;
                string error;
                if (!CookieFilePreparer.TryPrepare(_filePath, false, out prepared, out error))
                {
                    MessageBox.Show(this, error, "Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SelectedUseIntegration = false;
                SelectedFile = _filePath;
                SelectedBrowser = string.Empty;
            }
            else if (AnyBrowserChecked())
            {
                foreach (var r in _browserRadios)
                {
                    if (r.Checked)
                    {
                        SelectedBrowser = (string)r.Tag;
                        break;
                    }
                }
                SelectedUseIntegration = false;
                SelectedFile = string.Empty;
            }
            else
            {
                SelectedUseIntegration = false;
                SelectedBrowser = string.Empty;
                SelectedFile = string.Empty;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
