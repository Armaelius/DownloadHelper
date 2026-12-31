using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class QueueForm : Form
    {
        private readonly Func<IReadOnlyList<QueueItem>> _getItems;
        private readonly Func<string> _getSummary;
        private readonly ListBox _list;
        private readonly Label _summaryLabel;
        private readonly Timer _timer = new Timer();
        private readonly Font _urlFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        private readonly Font _statusFont = new Font("Segoe UI", 8.25F, FontStyle.Regular);
        private readonly Font _numberFont = new Font("Segoe UI", 8.75F, FontStyle.Bold);
        private int _itemCount = -1;

        public QueueForm(Func<IReadOnlyList<QueueItem>> getItems, Func<string> getSummary)
        {
            _getItems = getItems;
            _getSummary = getSummary;
            Text = "Очередь загрузок — Download Helper";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(560, 430);
            MinimumSize = new Size(500, 320);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = AppTheme.WindowBackground;
            Padding = new Padding(20, 16, 20, 14);
            AppTheme.ApplyWindowIcon(this);
            HandleCreated += (sender, args) => AppTheme.ApplyTitleBar(this);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = AppTheme.WindowBackground
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var title = new Label
            {
                AutoSize = true,
                Text = "Очередь загрузок",
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                Margin = new Padding(0, 0, 0, 2)
            };
            root.Controls.Add(title, 0, 0);

            _summaryLabel = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Text = string.Empty,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
                ForeColor = AppTheme.TextMuted,
                Margin = new Padding(0, 0, 0, 10)
            };
            root.Controls.Add(_summaryLabel, 0, 1);

            var listShell = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.CardBackground,
                CornerRadius = 12,
                Padding = new Padding(8),
                Margin = new Padding(0, 0, 0, 10)
            };
            _list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 44,
                SelectionMode = SelectionMode.None,
                TabStop = false,
                BackColor = AppTheme.CardBackground,
                ForeColor = AppTheme.TextDark,
                IntegralHeight = false
            };
            _list.DrawItem += OnDrawItem;
            listShell.Controls.Add(_list);
            root.Controls.Add(listShell, 0, 2);

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = AppTheme.WindowBackground,
                Height = 38,
                Margin = new Padding(0)
            };
            var close = new RoundedButton
            {
                Size = new Size(120, 36),
                Text = "Закрыть",
                BackColor = AppTheme.Accent,
                ForeColor = AppTheme.AccentText,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Bold),
                Margin = new Padding(0)
            };
            close.Click += (sender, args) => Close();
            bottom.Controls.Add(close);
            root.Controls.Add(bottom, 0, 3);
            CancelButton = close;
            Controls.Add(root);

            _timer.Interval = 350;
            _timer.Tick += (sender, args) => RefreshQueue();
            Shown += (sender, args) =>
            {
                RefreshQueue(true);
                _timer.Start();
            };
            FormClosed += (sender, args) => _timer.Stop();
        }

        public void RefreshQueue(bool force = false)
        {
            var items = _getItems();
            if (force || items.Count != _itemCount)
            {
                _itemCount = items.Count;
                _list.BeginUpdate();
                try
                {
                    _list.Items.Clear();
                    foreach (var item in items) _list.Items.Add(item);
                }
                finally
                {
                    _list.EndUpdate();
                }
            }
            _summaryLabel.Text = _getSummary();
            _list.Invalidate();
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            var item = _list.Items[e.Index] as QueueItem;
            if (item == null) return;

            var g = e.Graphics;
            var bounds = e.Bounds;
            using (var background = new SolidBrush(AppTheme.CardBackground))
            {
                g.FillRectangle(background, bounds);
            }

            int textLeft = bounds.X + 46;
            int textWidth = Math.Max(1, bounds.Width - 58);
            TextRenderer.DrawText(g, item.Number + ".", _numberFont,
                new Rectangle(bounds.X + 8, bounds.Y + 3, 32, 20), AppTheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, item.Request.Url, _urlFont,
                new Rectangle(textLeft, bounds.Y + 2, textWidth, 20), AppTheme.TextDark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, DescribeState(item), _statusFont,
                new Rectangle(textLeft, bounds.Y + 21, textWidth, 18), StateColor(item.State),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
            using (var pen = new Pen(AppTheme.Border))
            {
                g.DrawLine(pen, bounds.X + 8, bounds.Bottom - 1, bounds.Right - 8, bounds.Bottom - 1);
            }
        }

        private static string DescribeState(QueueItem item)
        {
            switch (item.State)
            {
                case QueueItemState.Queued:
                    return "В очереди";
                case QueueItemState.Downloading:
                    if (!string.IsNullOrEmpty(item.Phase))
                    {
                        return item.Percent.HasValue ? item.Phase + " · " + item.Percent.Value + "%" : item.Phase + "…";
                    }
                    return "Получаю информацию…";
                case QueueItemState.Succeeded:
                    string name = string.IsNullOrEmpty(item.FinalPath) ? string.Empty : " · " + Path.GetFileName(item.FinalPath);
                    return "Готово" + name;
                case QueueItemState.Failed:
                    return "Ошибка" + (string.IsNullOrEmpty(item.Error) ? string.Empty : " · " + item.Error);
                case QueueItemState.Cancelled:
                    return "Отменено";
                case QueueItemState.Skipped:
                    return "Пропущено · файл уже есть в папке";
                default:
                    return string.Empty;
            }
        }

        private static Color StateColor(QueueItemState state)
        {
            switch (state)
            {
                case QueueItemState.Downloading:
                    return AppTheme.Link;
                case QueueItemState.Succeeded:
                    return AppTheme.Good;
                case QueueItemState.Failed:
                    return AppTheme.Danger;
                default:
                    return AppTheme.TextMuted;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _urlFont.Dispose();
                _statusFont.Dispose();
                _numberFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class QueueIconButton : RoundedButton
    {
        private int _count;

        public QueueIconButton()
        {
            Text = string.Empty;
        }

        public int Count
        {
            get { return _count; }
            set
            {
                if (_count == value) return;
                _count = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            base.OnPaint(pevent);
            var g = pevent.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int centerX = Width / 2 - (_count > 0 ? 3 : 0);
            int centerY = Height / 2;
            using (var dot = new SolidBrush(ForeColor))
            using (var pen = new Pen(ForeColor, 1.7F))
            {
                for (int i = -1; i <= 1; i++)
                {
                    int y = centerY + i * 7;
                    g.FillEllipse(dot, centerX - 12, y - 1.5F, 3F, 3F);
                    g.DrawLine(pen, centerX - 6, y, centerX + 9, y);
                }
            }
            if (_count <= 0) return;
            var badge = new Rectangle(Width - 19, 2, 16, 16);
            using (var brush = new SolidBrush(AppTheme.Accent))
            {
                g.FillEllipse(brush, badge);
            }
            using (var font = new Font("Segoe UI", 6.75F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, _count > 9 ? "9+" : _count.ToString(), font, badge,
                    AppTheme.AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix);
            }
        }
    }
}
