using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NetSwitch
{
    internal enum ToastKind
    {
        Wifi,
        Ethernet,
        Info,
        Error
    }

    /// <summary>
    /// Sleek, non-focus-stealing RTL Windows 11 floating mini-toast in the bottom-right corner.
    /// Works reliably even when Windows system toast notifications are disabled.
    /// </summary>
    internal sealed class ToastForm : Form
    {
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int attr,
            ref int attrValue,
            int attrSize);

        private static ToastForm _activeToast;

        private readonly Timer _lifetimeTimer;
        private readonly Timer _fadeTimer;
        private readonly Color _accentColor;
        private readonly ToastKind _kind;
        private bool _fadingOut;

        private ToastForm(string title, string message, ToastKind kind, int durationMs)
        {
            _kind = kind;
            switch (kind)
            {
                case ToastKind.Wifi:
                    _accentColor = Color.FromArgb(255, 52, 211, 153);
                    break;
                case ToastKind.Ethernet:
                    _accentColor = Color.FromArgb(255, 56, 189, 248);
                    break;
                case ToastKind.Error:
                    _accentColor = Color.FromArgb(255, 248, 113, 113);
                    break;
                default:
                    _accentColor = Color.FromArgb(255, 251, 191, 36);
                    break;
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(255, 22, 27, 38);
            Size = new Size(340, 82);
            Opacity = 0.0;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;
            Cursor = Cursors.Hand;

            var titleLabel = new Label
            {
                Text = title,
                ForeColor = Color.FromArgb(255, 243, 244, 246),
                Font = new Font("Tahoma", 9.5f, FontStyle.Bold),
                AutoSize = false,
                Location = new Point(56, 13),
                Size = new Size(268, 24),
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };

            var bodyLabel = new Label
            {
                Text = message,
                ForeColor = Color.FromArgb(255, 196, 204, 218),
                Font = new Font("Tahoma", 8.5f, FontStyle.Regular),
                AutoSize = false,
                Location = new Point(56, 39),
                Size = new Size(268, 32),
                TextAlign = ContentAlignment.TopRight,
                RightToLeft = RightToLeft.Yes,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };

            Controls.Add(titleLabel);
            Controls.Add(bodyLabel);

            EventHandler dismissHandler = delegate { BeginFadeOut(); };
            Click += dismissHandler;
            titleLabel.Click += dismissHandler;
            bodyLabel.Click += dismissHandler;

            _lifetimeTimer = new Timer { Interval = Math.Max(800, durationMs) };
            _lifetimeTimer.Tick += delegate
            {
                _lifetimeTimer.Stop();
                BeginFadeOut();
            };

            _fadeTimer = new Timer { Interval = 16 };
            _fadeTimer.Tick += OnFadeTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int preference = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var borderPen = new Pen(Color.FromArgb(90, _accentColor), 1.2f))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }

            using (var accentBrush = new SolidBrush(_accentColor))
            using (var badgeBg = new SolidBrush(Color.FromArgb(38, _accentColor)))
            using (var glyphPen = new Pen(_accentColor, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // Right-side RTL accent stripe
                g.FillRectangle(accentBrush, Width - 5, 0, 5, Height);

                // Left-side status badge icon
                g.FillEllipse(badgeBg, 14, 24, 34, 34);

                if (_kind == ToastKind.Wifi)
                {
                    g.DrawArc(glyphPen, 22, 35, 18, 18, 225, 90);
                    g.DrawArc(glyphPen, 26, 39, 10, 10, 225, 90);
                    g.FillEllipse(accentBrush, 29.5f, 45.5f, 3.2f, 3.2f);
                }
                else if (_kind == ToastKind.Ethernet)
                {
                    g.DrawLine(glyphPen, 31, 32, 31, 40);
                    g.DrawLine(glyphPen, 23, 40, 39, 40);
                    g.DrawLine(glyphPen, 23, 40, 23, 46);
                    g.DrawLine(glyphPen, 39, 40, 39, 46);
                    g.FillRectangle(accentBrush, 28.5f, 30, 5, 4);
                    g.FillRectangle(accentBrush, 20.5f, 45, 5, 4);
                    g.FillRectangle(accentBrush, 36.5f, 45, 5, 4);
                }
                else if (_kind == ToastKind.Error)
                {
                    g.DrawLine(glyphPen, 25, 35, 37, 47);
                    g.DrawLine(glyphPen, 37, 35, 25, 47);
                }
                else
                {
                    g.DrawLine(glyphPen, 31, 34, 31, 36);
                    g.DrawLine(glyphPen, 31, 40, 31, 48);
                }
            }
        }

        private void OnFadeTick(object sender, EventArgs e)
        {
            if (!_fadingOut)
            {
                Opacity = Math.Min(0.96, Opacity + 0.16);
                if (Opacity >= 0.95)
                {
                    _fadeTimer.Stop();
                }
                return;
            }

            Opacity = Math.Max(0.0, Opacity - 0.12);
            if (Opacity <= 0.01)
            {
                _fadeTimer.Stop();
                Close();
            }
        }

        private void BeginFadeOut()
        {
            _lifetimeTimer.Stop();
            _fadingOut = true;
            _fadeTimer.Start();
        }

        private void PositionBottomRight()
        {
            Rectangle area = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1920, 1080);
            Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _fadeTimer.Start();
            _lifetimeTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _lifetimeTimer.Dispose();
                _fadeTimer.Dispose();
                if (ReferenceEquals(_activeToast, this))
                {
                    _activeToast = null;
                }
            }
            base.Dispose(disposing);
        }

        public static void ShowNonBlocking(string title, string message, ToastKind kind, int durationMs)
        {
            if (_activeToast != null && !_activeToast.IsDisposed)
            {
                _activeToast.Close();
                _activeToast.Dispose();
                _activeToast = null;
            }

            var toast = new ToastForm(title, message, kind, durationMs);
            toast.PositionBottomRight();
            _activeToast = toast;
            toast.Show();
        }

        public static void ShowBlocking(string title, string message, ToastKind kind, int durationMs)
        {
            using (var toast = new ToastForm(title, message, kind, durationMs))
            {
                toast.PositionBottomRight();
                Application.Run(toast);
            }
        }

        public static ToastKind KindFromOutcome(bool success, SwitchTarget? target)
        {
            if (!success)
            {
                return ToastKind.Error;
            }

            if (target == SwitchTarget.Wifi)
            {
                return ToastKind.Wifi;
            }

            if (target == SwitchTarget.Ethernet)
            {
                return ToastKind.Ethernet;
            }

            return ToastKind.Info;
        }
    }
}
