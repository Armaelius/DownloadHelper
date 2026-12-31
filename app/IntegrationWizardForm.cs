using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class IntegrationWizardForm : Form
    {
        private sealed class WizardStep
        {
            public string Title;
            public string Lead;
            public string ImageResource;
            public string LocationCaption;
            public string LocationText;
            public string LocationAction;
            public string Bottom;
            public string NextText;
        }

        private readonly string _browserExe;
        private readonly string _shortBrowserName;
        private readonly string _extensionsUrl;
        private readonly string _extensionsDisplay;
        private readonly string _extensionPath;
        private readonly string _extensionVersion;
        private readonly WizardStep[] _steps;

        private readonly Label _stepLabel;
        private readonly Label _titleLabel;
        private readonly Label _leadLabel;
        private readonly RoundedPanel _shotPanel;
        private readonly PictureBox _pictureBox;
        private readonly Label _placeholderLabel;
        private readonly RoundedPanel _locationPanel;
        private readonly Label _locationCaption;
        private readonly Label _locationValue;
        private readonly RoundedButton _locationButton;
        private readonly Label _bottomLabel;
        private readonly RoundedButton _backButton;
        private readonly RoundedButton _nextButton;
        private readonly Timer _copyResetTimer = new Timer();

        private Image _currentImage;
        private int _index;

        public IntegrationWizardForm(string browserExe, string extensionPath)
        {
            _browserExe = browserExe ?? string.Empty;
            _extensionPath = extensionPath ?? string.Empty;
            _shortBrowserName = ShortBrowserName(_browserExe);
            _extensionsUrl = _shortBrowserName == "Edge" ? "edge://extensions/" : "chrome://extensions/";
            _extensionsDisplay = _extensionsUrl.TrimEnd('/');
            _extensionVersion = ReadExtensionVersion(_extensionPath);
            _steps = BuildSteps();

            Text = "Мастер подключения расширения — Download Helper";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(860, 770);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = AppTheme.WindowBackground;
            Padding = new Padding(0);
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);
            Shown += (sender, args) =>
            {
                OpenBrowser();
                CopyExtensionsUrl(false);
            };
            FormClosed += (sender, args) => DisposeCurrentImage();

            _stepLabel = new Label
            {
                Location = new Point(26, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = AppTheme.Accent
            };
            Controls.Add(_stepLabel);

            _titleLabel = new Label
            {
                Location = new Point(26, 38),
                Size = new Size(808, 34),
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            Controls.Add(_titleLabel);

            _leadLabel = new Label
            {
                Location = new Point(26, 78),
                Size = new Size(808, 64),
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = AppTheme.TextDark,
                UseMnemonic = false
            };
            Controls.Add(_leadLabel);

            _shotPanel = new RoundedPanel
            {
                Location = new Point(26, 148),
                Size = new Size(808, 300),
                Padding = new Padding(4),
                CornerRadius = 12,
                BackColor = AppTheme.CardBackground
            };
            _placeholderLabel = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Иллюстрация шага",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = AppTheme.TextMuted,
                BackColor = AppTheme.CardBackground,
                Visible = false
            };
            _pictureBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = AppTheme.CardBackground
            };
            _shotPanel.Controls.Add(_placeholderLabel);
            _shotPanel.Controls.Add(_pictureBox);
            Controls.Add(_shotPanel);

            _locationPanel = new RoundedPanel
            {
                Location = new Point(26, 462),
                Size = new Size(808, 64),
                CornerRadius = 12,
                BackColor = AppTheme.CardBackground
            };
            _locationCaption = new Label
            {
                Location = new Point(16, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = AppTheme.TextMuted,
                UseMnemonic = false
            };
            _locationPanel.Controls.Add(_locationCaption);
            _locationValue = new Label
            {
                Location = new Point(16, 27),
                Size = new Size(598, 26),
                Font = new Font("Segoe UI", 9.75F, FontStyle.Regular),
                ForeColor = AppTheme.TextDark,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _locationPanel.Controls.Add(_locationValue);
            _locationButton = new RoundedButton
            {
                Location = new Point(628, 15),
                Size = new Size(164, 34),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText
            };
            _locationButton.Click += (sender, args) => RunLocationAction();
            _locationPanel.Controls.Add(_locationButton);
            Controls.Add(_locationPanel);

            _bottomLabel = new Label
            {
                Location = new Point(26, 540),
                Size = new Size(808, 84),
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = AppTheme.TextDark,
                UseMnemonic = false
            };
            Controls.Add(_bottomLabel);

            _backButton = new RoundedButton
            {
                Location = new Point(522, 708),
                Size = new Size(150, 42),
                Text = "Назад",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark
            };
            _backButton.Click += (sender, args) =>
            {
                if (_index > 0)
                {
                    _index--;
                    ShowStep();
                }
            };
            Controls.Add(_backButton);

            _nextButton = new RoundedButton
            {
                Location = new Point(684, 708),
                Size = new Size(150, 42),
                Text = "Далее",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText
            };
            _nextButton.Click += (sender, args) =>
            {
                if (_index >= _steps.Length - 1)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }
                _index++;
                ShowStep();
            };
            Controls.Add(_nextButton);
            AcceptButton = _nextButton;

            _copyResetTimer.Interval = 1800;
            _copyResetTimer.Tick += (sender, args) =>
            {
                _copyResetTimer.Stop();
                if (_index < _steps.Length && _steps[_index].LocationAction == "copy")
                {
                    _locationButton.Text = "Скопировать путь";
                }
                else if (_index < _steps.Length && _steps[_index].LocationAction == "copyurl")
                {
                    _locationButton.Text = "Скопировать адрес";
                }
            };

            ShowStep();
        }

        private WizardStep[] BuildSteps()
        {
            string browser = _shortBrowserName;
            return new[]
            {
                new WizardStep
                {
                    Title = "Подключение расширения " + browser,
                    Lead = "Настроим вход в браузере за несколько шагов. Сейчас откроется " + browser + ". Адрес " + _extensionsDisplay + " уже скопирован — вставьте его в адресную строку (Ctrl+L, Ctrl+V, Enter).",
                    ImageResource = "step1.png",
                    LocationCaption = "Адрес страницы расширений",
                    LocationText = _extensionsDisplay,
                    LocationAction = "copyurl",
                    Bottom = "Понадобится только " + browser + ". Права администратора и установка дополнительных программ не нужны. Нажмите «Далее».",
                    NextText = "Далее"
                },
                new WizardStep
                {
                    Title = "Откройте страницу расширений",
                    Lead = "Перейдите в " + browser + " и откройте страницу расширений. Если браузер уже открыт на ней — просто переключитесь в него.",
                    ImageResource = "step2.png",
                    LocationCaption = "Адрес в браузере",
                    LocationText = _extensionsDisplay,
                    LocationAction = "copyurl",
                    Bottom = "Адрес можно вставить вручную: нажмите Ctrl+L, вставьте " + _extensionsDisplay + " и нажмите Enter. Кнопка «Скопировать адрес» скопирует его ещё раз.",
                    NextText = "Далее"
                },
                new WizardStep
                {
                    Title = "Включите режим разработчика",
                    Lead = "В правом верхнем углу страницы расширений включите переключатель «Режим разработчика».",
                    ImageResource = "step3.png",
                    LocationCaption = "Где это",
                    LocationText = _extensionsDisplay + " → справа вверху → «Режим разработчика»",
                    LocationAction = "copyurl",
                    Bottom = "Когда режим включён, вверху слева появятся кнопки «Загрузить распакованное расширение» и «Упаковать расширение».",
                    NextText = "Далее"
                },
                new WizardStep
                {
                    Title = "Загрузите папку расширения",
                    Lead = "Нажмите «Загрузить распакованное расширение». Откроется окно выбора папки — вставьте в него путь из строки ниже.",
                    ImageResource = "step4.png",
                    LocationCaption = "Папка расширения",
                    LocationText = _extensionPath,
                    LocationAction = "copy",
                    Bottom = "В окне выбора папки нажмите Ctrl+V, затем Enter и «Выбор папки».",
                    NextText = "Далее"
                },
                new WizardStep
                {
                    Title = "Проверьте расширение",
                    Lead = "В списке должна появиться карточка «Интеграция с Download Helper» версии " + _extensionVersion + " с включённым переключателем.",
                    ImageResource = "step5.png",
                    LocationCaption = "Что должно появиться",
                    LocationText = _extensionsDisplay + " → «Интеграция с Download Helper» " + _extensionVersion,
                    LocationAction = "copyurl",
                    Bottom = "Готово. Закройте или оставьте " + browser + " открытым и войдите на нужные сайты — расширение само передаст вход приложению. В строке «Вход» появится «расширение Chrome · дата и время».",
                    NextText = "Готово"
                }
            };
        }

        private void ShowStep()
        {
            var step = _steps[_index];
            _stepLabel.Text = "ШАГ " + (_index + 1) + " ИЗ " + _steps.Length;
            _titleLabel.Text = step.Title;
            _leadLabel.Text = step.Lead;
            _locationCaption.Text = step.LocationCaption;
            _locationValue.Text = step.LocationText;
            _bottomLabel.Text = step.Bottom;
            _backButton.Enabled = _index > 0;
            _nextButton.Text = step.NextText;

            _copyResetTimer.Stop();
            if (step.LocationAction == "copy")
            {
                _locationButton.Visible = true;
                _locationButton.Enabled = true;
                _locationButton.Text = "Скопировать путь";
            }
            else if (step.LocationAction == "copyurl")
            {
                _locationButton.Visible = true;
                _locationButton.Enabled = true;
                _locationButton.Text = "Скопировать адрес";
            }
            else
            {
                _locationButton.Visible = false;
            }

            LoadImage(step.ImageResource);
        }

        private void RunLocationAction()
        {
            if (_index < 0 || _index >= _steps.Length) return;
            var action = _steps[_index].LocationAction;
            if (action == "copy")
            {
                CopyExtensionPath(true);
            }
            else if (action == "copyurl")
            {
                CopyExtensionsUrl(true);
            }
        }

        private void OpenBrowser()
        {
            if (string.IsNullOrEmpty(_browserExe)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _browserExe,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private void CopyExtensionsUrl(bool feedback)
        {
            try
            {
                Clipboard.SetText(_extensionsDisplay);
            }
            catch
            {
                return;
            }
            if (feedback)
            {
                _copyResetTimer.Stop();
                _locationButton.Text = "Скопировано";
                _copyResetTimer.Start();
            }
        }

        private void CopyExtensionPath(bool feedback)
        {
            if (string.IsNullOrEmpty(_extensionPath)) return;
            try
            {
                Clipboard.SetText(_extensionPath);
            }
            catch
            {
                return;
            }
            if (feedback)
            {
                _copyResetTimer.Stop();
                _locationButton.Text = "Скопировано";
                _copyResetTimer.Start();
            }
        }

        private void LoadImage(string resourceName)
        {
            DisposeCurrentImage();
            Image loaded = null;
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                using (var stream = assembly.GetManifestResourceStream("DownloadHelper.Assets.wizard." + resourceName))
                {
                    if (stream != null)
                    {
                        using (var image = Image.FromStream(stream))
                        {
                            loaded = new Bitmap(image);
                        }
                    }
                }
            }
            catch
            {
                loaded = null;
            }
            _currentImage = loaded;
            _pictureBox.Image = _currentImage;
            if (_currentImage != null)
            {
                _pictureBox.Visible = true;
                _placeholderLabel.Visible = false;
            }
            else
            {
                _pictureBox.Visible = false;
                _placeholderLabel.Visible = true;
            }
        }

        private void DisposeCurrentImage()
        {
            _pictureBox.Image = null;
            if (_currentImage != null)
            {
                _currentImage.Dispose();
                _currentImage = null;
            }
        }

        private static string ShortBrowserName(string browserExe)
        {
            var exe = (browserExe ?? string.Empty).ToLowerInvariant();
            if (exe.IndexOf("msedge", StringComparison.OrdinalIgnoreCase) >= 0) return "Edge";
            if (exe.IndexOf("brave", StringComparison.OrdinalIgnoreCase) >= 0) return "Brave";
            if (exe.IndexOf("chromium", StringComparison.OrdinalIgnoreCase) >= 0) return "Chromium";
            return "Chrome";
        }

        private static string ReadExtensionVersion(string extensionPath)
        {
            try
            {
                var manifest = Path.Combine(extensionPath ?? string.Empty, "manifest.json");
                if (File.Exists(manifest))
                {
                    var text = File.ReadAllText(manifest);
                    var match = Regex.Match(text, "\"version\"\\s*:\\s*\"([^\"]+)\"");
                    if (match.Success) return match.Groups[1].Value;
                }
            }
            catch
            {
            }
            return "1.0.3";
        }
    }
}
