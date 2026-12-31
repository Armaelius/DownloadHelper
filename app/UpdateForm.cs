using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class UpdateForm : Form
    {
        private readonly UpdateInfo _update;
        private readonly Label _statusLabel;
        private readonly ProgressBar _progressBar;
        private readonly RoundedButton _primaryButton;
        private readonly RoundedButton _secondaryButton;
        private CancellationTokenSource _cancellation;
        private bool _updating;
        private bool _installing;
        private bool _allowClose;

        public UpdateForm(UpdateInfo update)
        {
            _update = update;
            Text = "Обновление Download Helper";
            Font = new Font("Segoe UI", 9.75F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(640, 430);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = AppTheme.WindowBackground;
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);

            var content = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = AppTheme.WindowBackground,
                Padding = new Padding(24, 20, 24, 8)
            };

            var heading = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(575, 0),
                Text = "Доступна новая версия Download Helper " + update.VersionText,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                Margin = new Padding(0, 0, 0, 6),
                UseMnemonic = false
            };
            content.Controls.Add(heading);

            var installed = new Label
            {
                AutoSize = true,
                Text = "Установлена версия " + AppInfo.Version + ".",
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 0, 0, 12),
                UseMnemonic = false
            };
            content.Controls.Add(installed);

            var notes = BuildNotes(update.Notes);
            if (!string.IsNullOrEmpty(notes))
            {
                var notesLabel = new Label
                {
                    AutoSize = true,
                    MaximumSize = new Size(575, 0),
                    Text = notes,
                    ForeColor = AppTheme.TextDark,
                    Margin = new Padding(0, 0, 0, 14),
                    UseMnemonic = false
                };
                content.Controls.Add(notesLabel);
            }

            var question = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(575, 0),
                Text = "Скачать обновление и установить сейчас?\nПриложение закроется, установит обновление и запустится снова.",
                ForeColor = AppTheme.TextDark,
                Margin = new Padding(0, 0, 0, 12),
                UseMnemonic = false
            };
            content.Controls.Add(question);

            _statusLabel = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(575, 0),
                ForeColor = AppTheme.TextDark,
                Margin = new Padding(0, 0, 0, 6),
                Visible = false,
                UseMnemonic = false,
                Name = "UpdateStatusLabel"
            };
            content.Controls.Add(_statusLabel);

            _progressBar = new ProgressBar
            {
                Width = 575,
                Height = 18,
                Minimum = 0,
                Maximum = 1000,
                Style = ProgressBarStyle.Continuous,
                Margin = new Padding(0, 0, 0, 6),
                Visible = false,
                Name = "UpdateProgressBar"
            };
            content.Controls.Add(_progressBar);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = AppTheme.WindowBackground,
                Padding = new Padding(24, 10, 24, 12),
                Height = 60
            };

            _primaryButton = new RoundedButton
            {
                Size = new Size(210, 38),
                Text = "Обновить сейчас",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Margin = new Padding(8, 0, 0, 0),
                Name = "UpdateNowButton"
            };
            _primaryButton.Click += (sender, args) => StartUpdate();
            buttons.Controls.Add(_primaryButton);

            _secondaryButton = new RoundedButton
            {
                Size = new Size(130, 38),
                Text = "Позже",
                BackColor = AppTheme.SecondaryButton,
                ForeColor = AppTheme.TextDark,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Margin = new Padding(0, 0, 0, 0),
                Name = "UpdateLaterButton"
            };
            _secondaryButton.Click += (sender, args) =>
            {
                if (_updating)
                {
                    CancelUpdate();
                }
                else
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            buttons.Controls.Add(_secondaryButton);

            Controls.Add(content);
            Controls.Add(buttons);
            AcceptButton = _primaryButton;
            CancelButton = _secondaryButton;
            FormClosing += OnFormClosing;
        }

        private static string BuildNotes(string[] notes)
        {
            if (notes == null || notes.Length == 0) return string.Empty;
            var builder = new StringBuilder();
            var shown = 0;
            foreach (var raw in notes)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                if (shown > 0) builder.Append('\n');
                builder.Append("• ").Append(raw.Trim());
                shown++;
                if (shown >= 4) break;
            }
            return builder.ToString();
        }

        private void StartUpdate()
        {
            if (_updating) return;
            _updating = true;
            _cancellation = new CancellationTokenSource();
            _primaryButton.Visible = false;
            _secondaryButton.Text = "Отмена";
            _secondaryButton.Enabled = true;
            _statusLabel.Visible = true;
            _statusLabel.Text = "Скачивание обновления…";
            _progressBar.Visible = true;
            _progressBar.Value = 0;
            AcceptButton = null;
            CancelButton = null;
            var token = _cancellation.Token;
            Task.Run(delegate { RunUpdate(token); });
        }

        private void RunUpdate(CancellationToken token)
        {
            try
            {
                var directory = UpdateInstaller.GetUpdatesDirectory();
                long lastPercent = -1;
                Action<long, long> progress = delegate(long done, long total)
                {
                    var percent = total > 0 ? done * 100 / total : 0;
                    if (percent == lastPercent && done != total) return;
                    lastPercent = percent;
                    ReportProgress(done, total);
                };
                var installerPath = UpdateInstaller.DownloadInstaller(_update, directory, progress, token);
                token.ThrowIfCancellationRequested();
                if (!UpdateInstaller.VerifyDownloadedFile(installerPath, _update.Size, _update.Sha256))
                {
                    throw new InvalidDataException("Скачанный файл не прошёл проверку размера или контрольной суммы.");
                }
                ReportInstalling();
                var logDirectory = AppPaths.LogsDirectory;
                Directory.CreateDirectory(logDirectory);
                var logPath = Path.Combine(logDirectory, "update-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                var arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /AUTOUPDATE=1 /LOG=\"" + logPath + "\"";
                int exitCode;
                using (var installer = Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = arguments,
                    UseShellExecute = false
                }))
                {
                    if (installer == null)
                    {
                        throw new InvalidOperationException("Не удалось запустить установщик обновления.");
                    }
                    installer.WaitForExit();
                    exitCode = installer.ExitCode;
                }
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(delegate { OnInstallFinished(exitCode, installerPath, logPath); }));
                }
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(OnCanceled));
            }
            catch (Exception ex)
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(delegate { OnUpdateError(ex); }));
            }
        }

        private void ReportProgress(long done, long total)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed || _installing) return;
                    if (total <= 0) return;
                    var permille = (int)Math.Min(1000L, done * 1000L / total);
                    _progressBar.Value = Math.Max(0, Math.Min(1000, permille));
                    _statusLabel.Text = "Скачивание обновления… " +
                                        (done / 1048576.0).ToString("0.0") + " из " +
                                        (total / 1048576.0).ToString("0.0") + " МБ (" +
                                        (permille / 10) + " %)";
                }));
            }
            catch
            {
            }
        }

        private void ReportInstalling()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed) return;
                    _installing = true;
                    _secondaryButton.Enabled = false;
                    _statusLabel.Text = "Файл проверен. Установка обновления…";
                    _progressBar.Value = 1000;
                }));
            }
            catch
            {
            }
        }

        private void OnInstallFinished(int exitCode, string installerPath, string logPath)
        {
            if (IsDisposed) return;
            if (exitCode == 0)
            {
                _allowClose = true;
                Application.Exit();
                return;
            }
            _allowClose = true;
            MessageBox.Show(this,
                "Не удалось установить обновление (код установщика " + exitCode + ").\n\n" +
                "Установщик сохранён: " + installerPath + "\n" +
                "Журнал установки: " + logPath + "\n\n" +
                "Приложение продолжит работать в текущей версии. Можно запустить установщик вручную.",
                "Обновление Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
        }

        private void OnUpdateError(Exception ex)
        {
            if (IsDisposed) return;
            var aggregate = ex as AggregateException;
            if (aggregate != null && aggregate.InnerExceptions.Count == 1) ex = aggregate.InnerExceptions[0];
            if (ex is OperationCanceledException)
            {
                RestorePrompt();
                return;
            }
            MessageBox.Show(this,
                "Не удалось скачать обновление.\n\n" + ex.Message +
                "\n\nПриложение продолжит работать в текущей версии. Проверьте подключение к интернету и попробуйте ещё раз.",
                "Обновление Download Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RestorePrompt();
        }

        private void OnCanceled()
        {
            if (IsDisposed) return;
            RestorePrompt();
        }

        private void RestorePrompt()
        {
            _updating = false;
            _installing = false;
            _primaryButton.Visible = true;
            _primaryButton.Enabled = true;
            _secondaryButton.Text = "Позже";
            _secondaryButton.Enabled = true;
            _statusLabel.Visible = false;
            _progressBar.Visible = false;
            AcceptButton = _primaryButton;
            CancelButton = _secondaryButton;
            if (_cancellation != null)
            {
                _cancellation.Dispose();
                _cancellation = null;
            }
        }

        private void CancelUpdate()
        {
            if (!_updating || _installing || _cancellation == null) return;
            _secondaryButton.Enabled = false;
            _statusLabel.Text = "Отмена загрузки…";
            try
            {
                _cancellation.Cancel();
            }
            catch
            {
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_updating && !_installing && !_allowClose)
            {
                e.Cancel = true;
                CancelUpdate();
            }
        }
    }
}
