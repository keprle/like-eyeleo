using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace WangYuan
{
    internal enum Placement { Center, Corner, Cover, Tray }

    internal sealed class DesktopWindow : Window
    {
        private readonly Placement placement;
        private readonly Forms.Screen target;
        private readonly Drawing.Point anchor;
        private IntPtr handle;
        private bool positioning;
        private bool trayRepositionPending;

        internal DesktopWindow(string title, UIElement content, double width, Placement placement, Drawing.Point? anchor = null)
        {
            this.placement = placement;
            this.anchor = anchor ?? Forms.Cursor.Position;
            target = Forms.Screen.FromPoint(this.anchor);
            Title = title;
            Content = content;
            Width = width;
            FontFamily = Ui.Chinese;
            Foreground = Ui.Ink;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = placement == Placement.Cover ? SizeToContent.Manual : SizeToContent.Height;
            Background = Brushes.White;
            if (placement == Placement.Center)
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                return;
            }

            WindowStyle = WindowStyle.None;
            ShowInTaskbar = false;
            ShowActivated = placement != Placement.Corner;
            Topmost = true;
            if (placement != Placement.Cover)
            {
                AllowsTransparency = true;
                Background = Brushes.Transparent;
            }
        }

        internal void Open()
        {
            handle = new WindowInteropHelper(this).EnsureHandle();
            if (placement == Placement.Corner)
            {
                SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x08000080);
                HwndSource.FromHwnd(handle).AddHook(NoActivate);
            }
            if (placement != Placement.Cover)
            {
                var center = target.WorkingArea;
                SetWindowPos(handle, IntPtr.Zero, center.Left + center.Width / 2, center.Top + center.Height / 2, 0, 0, 0x0015);
                var source = HwndSource.FromHwnd(handle).CompositionTarget;
                double scale = source.TransformToDevice.M11;
                MaxWidth = Math.Max(200, target.WorkingArea.Width / scale - 28);
                MaxHeight = Math.Max(150, target.WorkingArea.Height / scale - 24);
                FrameworkElement element = Content as FrameworkElement;
                if (element != null)
                {
                    element.Measure(new Size(Math.Min(Width, MaxWidth), MaxHeight));
                    ArrangeAt((int)Math.Ceiling(Math.Min(Width, MaxWidth) * scale),
                        (int)Math.Ceiling(element.DesiredSize.Height * scale), false);
                }
            }
            else Reposition();
            SizeChanged += delegate
            {
                if (!IsVisible) return;
                if (placement != Placement.Tray)
                {
                    Reposition();
                    return;
                }
                if (trayRepositionPending) return;

                // SizeToContent updates the native window after WPF raises SizeChanged.
                trayRepositionPending = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                {
                    trayRepositionPending = false;
                    if (IsVisible) Reposition();
                }));
            };
            Show();
            Reposition();
        }

        internal void Reposition()
        {
            Drawing.Rectangle rect;
            if (!TryGetBounds(out rect)) return;
            ArrangeAt(rect.Width, rect.Height, placement == Placement.Cover);
        }

        internal bool TryGetBounds(out Drawing.Rectangle bounds)
        {
            NativeRect rect;
            bounds = Drawing.Rectangle.Empty;
            if (handle == IntPtr.Zero || !GetWindowRect(handle, out rect)) return false;
            bounds = Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return true;
        }

        internal bool IsWithinMonitor()
        {
            Drawing.Rectangle actual;
            if (!TryGetBounds(out actual)) return false;
            var expected = placement == Placement.Cover ? target.Bounds : target.WorkingArea;
            if (placement == Placement.Cover) return actual == expected;
            if (!expected.Contains(actual)) return false;
            return placement != Placement.Corner || (expected.Right - actual.Right >= 12 && expected.Bottom - actual.Bottom >= 12);
        }

        private void ArrangeAt(int width, int height, bool resize)
        {
            if (positioning) return;
            positioning = true;
            try
            {
                var monitor = Array.Find(Forms.Screen.AllScreens, screen => screen.DeviceName == target.DeviceName)
                    ?? Forms.Screen.FromPoint(Forms.Cursor.Position);
                var area = resize ? monitor.Bounds : monitor.WorkingArea;
                var scale = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;
                int x = area.Left;
                int y = area.Top;
                if (placement == Placement.Center)
                {
                    x += Math.Max(0, (area.Width - width) / 2);
                    y += Math.Max(0, (area.Height - height) / 2);
                }
                if (placement == Placement.Corner)
                {
                    x = Math.Max(area.Left, area.Right - width - (int)(22 * scale));
                    y = Math.Max(area.Top, area.Bottom - height - (int)(20 * scale));
                }
                if (placement == Placement.Tray)
                {
                    x = Math.Max(area.Left, Math.Min(anchor.X - width, area.Right - width - 6));
                    y = Math.Max(area.Top, Math.Min(anchor.Y - height, area.Bottom - height - 6));
                }
                SetWindowPos(handle, IntPtr.Zero, x, y, area.Width, area.Height, resize ? 0x0014u : 0x0015u);
            }
            finally { positioning = false; }
        }

        private static IntPtr NoActivate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != 0x0021) return IntPtr.Zero;
            handled = true;
            return new IntPtr(3);
        }

        [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);
    }
}
