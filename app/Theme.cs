using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DownloadHelper
{
    internal sealed class ThemePalette
    {
        public Color WindowBackground { get; set; }
        public Color CardBackground { get; set; }
        public Color Border { get; set; }
        public Color TextDark { get; set; }
        public Color TextMuted { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color Link { get; set; }
        public Color Good { get; set; }
        public Color Danger { get; set; }
        public Color SecondaryButton { get; set; }
        public Color InputBackground { get; set; }
        public Color LogBackground { get; set; }
        public Color DisabledButton { get; set; }
        public Color DisabledText { get; set; }
        public Color AccentText { get; set; }

        public static readonly ThemePalette Light = new ThemePalette
        {
            WindowBackground = Color.FromArgb(244, 247, 251),
            CardBackground = Color.White,
            Border = Color.FromArgb(217, 226, 237),
            TextDark = Color.FromArgb(22, 34, 48),
            TextMuted = Color.FromArgb(94, 110, 128),
            Accent = Color.FromArgb(20, 102, 214),
            AccentHover = Color.FromArgb(34, 118, 230),
            Link = Color.FromArgb(20, 102, 214),
            Good = Color.FromArgb(18, 122, 71),
            Danger = Color.FromArgb(184, 38, 38),
            SecondaryButton = Color.FromArgb(233, 239, 248),
            InputBackground = Color.FromArgb(247, 250, 253),
            LogBackground = Color.FromArgb(249, 251, 254),
            DisabledButton = Color.FromArgb(196, 205, 217),
            DisabledText = Color.White,
            AccentText = Color.White
        };

        public static readonly ThemePalette Dark = new ThemePalette
        {
            WindowBackground = Color.FromArgb(16, 22, 29),
            CardBackground = Color.FromArgb(24, 32, 43),
            Border = Color.FromArgb(48, 62, 79),
            TextDark = Color.FromArgb(234, 241, 250),
            TextMuted = Color.FromArgb(152, 168, 188),
            Accent = Color.FromArgb(45, 108, 220),
            AccentHover = Color.FromArgb(65, 128, 240),
            Link = Color.FromArgb(106, 169, 255),
            Good = Color.FromArgb(91, 212, 151),
            Danger = Color.FromArgb(255, 131, 131),
            SecondaryButton = Color.FromArgb(38, 51, 67),
            InputBackground = Color.FromArgb(17, 24, 33),
            LogBackground = Color.FromArgb(12, 18, 25),
            DisabledButton = Color.FromArgb(51, 64, 82),
            DisabledText = Color.FromArgb(184, 197, 214),
            AccentText = Color.White
        };
    }

    internal static class AppTheme
    {
        public static bool IsDark { get; private set; }

        public static ThemePalette Current
        {
            get { return IsDark ? ThemePalette.Dark : ThemePalette.Light; }
        }

        public static Color WindowBackground { get { return Current.WindowBackground; } }
        public static Color CardBackground { get { return Current.CardBackground; } }
        public static Color Border { get { return Current.Border; } }
        public static Color TextDark { get { return Current.TextDark; } }
        public static Color TextMuted { get { return Current.TextMuted; } }
        public static Color Accent { get { return Current.Accent; } }
        public static Color AccentHover { get { return Current.AccentHover; } }
        public static Color Link { get { return Current.Link; } }
        public static Color Good { get { return Current.Good; } }
        public static Color Danger { get { return Current.Danger; } }
        public static Color SecondaryButton { get { return Current.SecondaryButton; } }
        public static Color InputBackground { get { return Current.InputBackground; } }
        public static Color LogBackground { get { return Current.LogBackground; } }
        public static Color DisabledButton { get { return Current.DisabledButton; } }
        public static Color DisabledText { get { return Current.DisabledText; } }
        public static Color AccentText { get { return Current.AccentText; } }

        public static void SetDarkMode(bool dark)
        {
            IsDark = dark;
        }

        public static void RecolorTree(Control root, bool oldDark)
        {
            if (root == null) return;
            var oldPalette = oldDark ? ThemePalette.Dark : ThemePalette.Light;
            var newPalette = Current;
            RecolorRecursive(root, oldPalette, newPalette);
            root.Invalidate(true);
        }

        private static void RecolorRecursive(Control control, ThemePalette oldPalette, ThemePalette newPalette)
        {
            control.BackColor = MapBackColor(control.BackColor, oldPalette, newPalette);
            control.ForeColor = MapForeColor(control.ForeColor, oldPalette, newPalette);
            var link = control as LinkLabel;
            if (link != null)
            {
                link.LinkColor = newPalette.Link;
                link.ActiveLinkColor = newPalette.Link;
                link.VisitedLinkColor = newPalette.Link;
            }
            var rounded = control as RoundedPanel;
            if (rounded != null && rounded.BorderOverride.HasValue)
            {
                rounded.BorderOverride = MapForeColor(rounded.BorderOverride.Value, oldPalette, newPalette);
            }
            foreach (Control child in control.Controls)
            {
                RecolorRecursive(child, oldPalette, newPalette);
            }
        }

        private static Color MapBackColor(Color color, ThemePalette oldPalette, ThemePalette newPalette)
        {
            if (color.IsEmpty || color.A == 0) return color;
            int argb = color.ToArgb();
            if (argb == oldPalette.WindowBackground.ToArgb()) return newPalette.WindowBackground;
            if (argb == oldPalette.CardBackground.ToArgb()) return newPalette.CardBackground;
            if (argb == oldPalette.InputBackground.ToArgb()) return newPalette.InputBackground;
            if (argb == oldPalette.LogBackground.ToArgb()) return newPalette.LogBackground;
            if (argb == oldPalette.SecondaryButton.ToArgb()) return newPalette.SecondaryButton;
            if (argb == oldPalette.Accent.ToArgb()) return newPalette.Accent;
            if (argb == oldPalette.AccentHover.ToArgb()) return newPalette.AccentHover;
            if (argb == oldPalette.DisabledButton.ToArgb()) return newPalette.DisabledButton;
            if (argb == oldPalette.Border.ToArgb()) return newPalette.Border;
            return color;
        }

        private static Color MapForeColor(Color color, ThemePalette oldPalette, ThemePalette newPalette)
        {
            if (color.IsEmpty || color.A == 0) return color;
            int argb = color.ToArgb();
            if (argb == oldPalette.TextDark.ToArgb()) return newPalette.TextDark;
            if (argb == oldPalette.TextMuted.ToArgb()) return newPalette.TextMuted;
            if (argb == oldPalette.Link.ToArgb()) return newPalette.Link;
            if (argb == oldPalette.Accent.ToArgb()) return newPalette.Accent;
            if (argb == oldPalette.Good.ToArgb()) return newPalette.Good;
            if (argb == oldPalette.Danger.ToArgb()) return newPalette.Danger;
            if (argb == oldPalette.DisabledText.ToArgb()) return newPalette.DisabledText;
            if (argb == oldPalette.AccentText.ToArgb()) return newPalette.AccentText;
            return color;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        public static void ApplyTitleBar(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int useDark = IsDark ? 1 : 0;
                int result = DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
                if (result != 0)
                {
                    DwmSetWindowAttribute(form.Handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static void ApplyWindowIcon(Form form)
        {
            if (form == null) return;
            try
            {
                var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) form.Icon = icon;
            }
            catch
            {
            }
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = AppTheme.CardBackground;
            CornerRadius = 14;
        }

        public int CornerRadius { get; set; }
        public Color? BorderOverride { get; set; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : AppTheme.WindowBackground);
            var bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (var path = RoundedRect(bounds, CornerRadius))
            using (var fill = new SolidBrush(BackColor))
            using (var border = new Pen(BorderOverride ?? AppTheme.Border))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            var arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ThemedProgressBar : Control
    {
        private readonly Timer _timer = new Timer();
        private int _minimum;
        private int _maximum = 100;
        private int _value;
        private ProgressBarStyle _style = ProgressBarStyle.Blocks;
        private float _marqueePosition;

        public ThemedProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.ProgressBar;
            TabStop = false;
            _timer.Interval = 30;
            _timer.Tick += (sender, args) =>
            {
                _marqueePosition += 0.025f;
                if (_marqueePosition > 1f) _marqueePosition = 0f;
                Invalidate();
            };
        }

        public int Minimum
        {
            get { return _minimum; }
            set
            {
                _minimum = value;
                if (_maximum <= _minimum) _maximum = _minimum + 1;
                Invalidate();
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = Math.Max(_minimum + 1, value);
                if (_value > _maximum) _value = _maximum;
                if (_value < _minimum) _value = _minimum;
                Invalidate();
            }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(_minimum, Math.Min(_maximum, value));
                Invalidate();
            }
        }

        public ProgressBarStyle Style
        {
            get { return _style; }
            set
            {
                _style = value;
                _timer.Enabled = _style == ProgressBarStyle.Marquee && Visible;
                Invalidate();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            _timer.Enabled = _style == ProgressBarStyle.Marquee && Visible;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : AppTheme.CardBackground);
            int radius = Math.Max(1, Height / 2);
            var track = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (var trackPath = RoundedRect(track, radius))
            using (var trackBrush = new SolidBrush(AppTheme.Border))
            {
                g.FillPath(trackBrush, trackPath);
            }

            if (_style == ProgressBarStyle.Marquee)
            {
                int barWidth = Math.Max(36, Width / 4);
                int x = (int)Math.Round((Width - barWidth) * _marqueePosition);
                FillBar(g, new Rectangle(x, 0, barWidth, Height), radius);
                return;
            }
            double fraction = (_value - _minimum) / (double)(_maximum - _minimum);
            int filled = (int)Math.Round((Width - 1) * Math.Max(0.0, Math.Min(1.0, fraction)));
            if (filled > 0) FillBar(g, new Rectangle(0, 0, Math.Max(1, filled), Height), radius);
        }

        private static void FillBar(Graphics g, Rectangle bounds, int radius)
        {
            using (var path = RoundedRect(bounds, radius))
            using (var brush = new SolidBrush(AppTheme.Accent))
            {
                g.FillPath(brush, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            var arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal class RoundedButton : Button
    {
        private bool _hovering;
        private bool _pressed;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            CornerRadius = 9;
            Cursor = Cursors.Hand;
        }

        public int CornerRadius { get; set; }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left) _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : AppTheme.WindowBackground);

            Color fill = BackColor;
            Color text = ForeColor;
            if (!Enabled)
            {
                fill = AppTheme.DisabledButton;
                text = AppTheme.DisabledText;
            }
            else if (_pressed) fill = Darken(fill, 0.84f);
            else if (_hovering) fill = Lighten(fill, 0.08f);

            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (var path = RoundedRect(rect, CornerRadius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Text, Font, rect, text, flags);
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Color Darken(Color color, float amount)
        {
            return Color.FromArgb(color.A,
                (int)(color.R * amount), (int)(color.G * amount), (int)(color.B * amount));
        }

        private static Color Lighten(Color color, float amount)
        {
            return Color.FromArgb(color.A,
                (int)(color.R + (255 - color.R) * amount),
                (int)(color.G + (255 - color.G) * amount),
                (int)(color.B + (255 - color.B) * amount));
        }
    }

    internal sealed class FolderOpenIconButton : RoundedButton
    {
        public FolderOpenIconButton()
        {
            Text = string.Empty;
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            base.OnPaint(pevent);
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color color = Enabled ? ForeColor : AppTheme.DisabledText;
            float x = (Width - 22F) / 2F;
            float y = (Height - 13F) / 2F - 5F;
            var points = new[]
            {
                new PointF(x + 1F, y + 5F),
                new PointF(x + 7F, y + 5F),
                new PointF(x + 9F, y + 7F),
                new PointF(x + 20F, y + 7F),
                new PointF(x + 21F, y + 8F),
                new PointF(x + 21F, y + 18F),
                new PointF(x + 1F, y + 18F),
                new PointF(x + 1F, y + 5F)
            };
            using (var path = new GraphicsPath())
            {
                path.AddLines(points);
                using (var fill = new SolidBrush(Color.FromArgb(42, color)))
                {
                    g.FillPath(fill, path);
                }
                using (var pen = new Pen(color, 1.8F))
                {
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }
            }
            using (var pen = new Pen(color, 1.8F))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float ax = x + 12F;
                float ay = y + 15F;
                g.DrawLine(pen, ax, ay, ax + 6F, ay - 6F);
                g.DrawLine(pen, ax + 1F, ay - 6F, ax + 6F, ay - 6F);
                g.DrawLine(pen, ax + 6F, ay - 6F, ax + 6F, ay - 1F);
            }
        }
    }

    internal sealed class HelpCircleButton : RoundedButton
    {
        public HelpCircleButton()
        {
            Text = string.Empty;
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            base.OnPaint(pevent);
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color color = Enabled ? ForeColor : AppTheme.DisabledText;
            using (var family = new FontFamily(Font.FontFamily.Name))
            using (var path = new GraphicsPath())
            {
                float emSize = Font.SizeInPoints * g.DpiY / 72F;
                path.AddString("?", family, (int)Font.Style, emSize, PointF.Empty, StringFormat.GenericTypographic);
                var bounds = path.GetBounds();
                using (var matrix = new Matrix())
                {
                    matrix.Translate((Width - bounds.Width) / 2F - bounds.Left,
                        (Height - bounds.Height) / 2F - bounds.Top);
                    path.Transform(matrix);
                }
                using (var brush = new SolidBrush(color))
                {
                    g.FillPath(brush, path);
                }
            }
        }
    }
}
