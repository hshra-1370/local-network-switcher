using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NetSwitch
{
    /// <summary>
    /// Generates crisp GDI+ tray icons for each network state.
    /// </summary>
    internal static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateTrayIcon(ActiveNetworkMode mode)
        {
            const int size = 32;
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                Color accent;
                switch (mode)
                {
                    case ActiveNetworkMode.WifiOnly:
                        accent = Color.FromArgb(255, 52, 211, 153);
                        break;
                    case ActiveNetworkMode.EthernetOnly:
                        accent = Color.FromArgb(255, 56, 189, 248);
                        break;
                    case ActiveNetworkMode.BothEnabled:
                        accent = Color.FromArgb(255, 251, 191, 36);
                        break;
                    default:
                        accent = Color.FromArgb(255, 248, 113, 113);
                        break;
                }

                // Dark circular backdrop ensures high contrast on both light and dark taskbars.
                using (var bgBrush = new SolidBrush(Color.FromArgb(245, 17, 24, 39)))
                using (var ringPen = new Pen(accent, 2.2f))
                {
                    g.FillEllipse(bgBrush, 1.5f, 1.5f, size - 3f, size - 3f);
                    g.DrawEllipse(ringPen, 2.2f, 2.2f, size - 4.4f, size - 4.4f);
                }

                switch (mode)
                {
                    case ActiveNetworkMode.WifiOnly:
                        DrawWifiGlyph(g, size, accent);
                        break;
                    case ActiveNetworkMode.EthernetOnly:
                        DrawEthernetGlyph(g, size, accent);
                        break;
                    case ActiveNetworkMode.BothEnabled:
                        DrawDualGlyph(g, accent);
                        break;
                    default:
                        DrawOfflineGlyph(g, size, accent);
                        break;
                }

                IntPtr hIcon = bitmap.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static void DrawWifiGlyph(Graphics g, int size, Color color)
        {
            using (var pen = new Pen(color, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var dotBrush = new SolidBrush(color))
            {
                float cx = size * 0.5f;
                float cy = size * 0.67f;

                float[] radii = new[] { 10.5f, 6.2f };
                foreach (float radius in radii)
                {
                    g.DrawArc(pen, cx - radius, cy - radius, radius * 2f, radius * 2f, 225f, 90f);
                }

                const float dotR = 2.1f;
                g.FillEllipse(dotBrush, cx - dotR, cy - dotR, dotR * 2f, dotR * 2f);
            }
        }

        private static void DrawEthernetGlyph(Graphics g, int size, Color color)
        {
            using (var pen = new Pen(color, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var nodeBrush = new SolidBrush(color))
            {
                float cx = size * 0.5f;
                g.DrawLine(pen, cx, 7.5f, cx, 15.5f);
                g.DrawLine(pen, 9.5f, 15.5f, 22.5f, 15.5f);
                g.DrawLine(pen, 9.5f, 15.5f, 9.5f, 21.5f);
                g.DrawLine(pen, 22.5f, 15.5f, 22.5f, 21.5f);

                g.FillRectangle(nodeBrush, cx - 2.6f, 6.2f, 5.2f, 4.4f);
                g.FillRectangle(nodeBrush, 7.1f, 20.5f, 4.8f, 4.5f);
                g.FillRectangle(nodeBrush, 20.1f, 20.5f, 4.8f, 4.5f);
            }
        }

        private static void DrawDualGlyph(Graphics g, Color color)
        {
            using (var pen = new Pen(color, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 9f, 12f, 23f, 12f);
                g.DrawLine(pen, 18.5f, 8.5f, 23f, 12f);
                g.DrawLine(pen, 18.5f, 15.5f, 23f, 12f);

                g.DrawLine(pen, 23f, 20.5f, 9f, 20.5f);
                g.DrawLine(pen, 13.5f, 17f, 9f, 20.5f);
                g.DrawLine(pen, 13.5f, 24f, 9f, 20.5f);
            }
        }

        private static void DrawOfflineGlyph(Graphics g, int size, Color color)
        {
            using (var pen = new Pen(color, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 10.5f, 10.5f, size - 10.5f, size - 10.5f);
                g.DrawLine(pen, size - 10.5f, 10.5f, 10.5f, size - 10.5f);
            }
        }
    }
}
