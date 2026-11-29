using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WangYuan
{
    internal static class SelfCheck
    {
        internal static int Run(string directory)
        {
            Directory.CreateDirectory(directory);
            try
            {
                VerifyTimer();
                VerifyIcon(directory);
                if (Environment.UserInteractive) VerifyWindows(directory);
                File.WriteAllText(Path.Combine(directory, "result.txt"), "PASS: icon, timer, artwork, native layouts and placement");
                return 0;
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(directory, "result.txt"), error.ToString());
                return 1;
            }
        }

        private static void VerifyIcon(string directory)
        {
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            using (var shellIcon = System.Drawing.Icon.ExtractAssociatedIcon(exe))
            using (var embedded = DesktopApp.LoadAppIcon(shellIcon.Size))
            using (var shellBitmap = shellIcon.ToBitmap())
            using (var rawBitmap = embedded.ToBitmap())
            using (var embeddedBitmap = new System.Drawing.Bitmap(rawBitmap, shellBitmap.Size))
            {
                Check(shellBitmap.GetPixel(0, 0).A == 0, "File icon preserves transparency");
                int difference = 0;
                int area = shellBitmap.Width * shellBitmap.Height;
                for (int y = 0; y < shellBitmap.Height; y++)
                    for (int x = 0; x < shellBitmap.Width; x++)
                    {
                        var shell = shellBitmap.GetPixel(x, y);
                        var tray = embeddedBitmap.GetPixel(x, y);
                        difference += Math.Abs(shell.A - tray.A);
                        if (shell.A > 200 && tray.A > 200)
                            difference += Math.Abs(shell.R - tray.R) + Math.Abs(shell.G - tray.G) + Math.Abs(shell.B - tray.B);
                    }
                shellBitmap.Save(Path.Combine(directory, "shell-icon.png"), System.Drawing.Imaging.ImageFormat.Png);
                embeddedBitmap.Save(Path.Combine(directory, "embedded-icon.png"), System.Drawing.Imaging.ImageFormat.Png);
                Check(difference / (double)area < 18, "File and tray use the same artwork, difference " + (difference / (double)area));
            }
            using (var trayIcon = DesktopApp.LoadAppIcon(new System.Drawing.Size(16, 16)))
            using (var trayBitmap = trayIcon.ToBitmap())
            {
                Check(trayBitmap.Width == 16 && trayBitmap.Height == 16, "Tray icon has a native 16-pixel frame");
                trayBitmap.Save(Path.Combine(directory, "tray-icon.png"), System.Drawing.Imaging.ImageFormat.Png);
                Check(trayBitmap.GetPixel(0, 0).A == 0 && trayBitmap.GetPixel(8, 8).A >= 230,
                    "Tray artwork preserves its outline");
            }
        }

        private static void VerifyTimer()
        {
            var clock = new BreakTimer();
            clock.Advance(1199);
            Check(clock.Current == Notice.None, "No early reminder");
            clock.Advance(1);
            Check(clock.Current == Notice.Short && clock.RestRemaining == 20, "20-minute short reminder");
            clock.SnoozeLong();
            clock.Advance(19);
            Check(clock.Current == Notice.Short && clock.RestRemaining == 1 && clock.Elapsed == 1200, "Only long breaks can be snoozed");
            clock.Advance(1);
            Check(clock.Current == Notice.Complete && clock.Elapsed == 1200, "Short break freezes work");
            Check(clock.CompletionRemaining == 3, "Short completion is shown for three seconds");
            clock.Advance(3);
            Check(clock.Current == Notice.None && clock.Elapsed == 1203, "Short completion dismisses while work continues");
            clock.Advance(1197);
            Check(clock.Current == Notice.Short && clock.Elapsed == 2400, "40-minute short reminder");
            clock.Skip();
            Check(clock.Current == Notice.None && clock.Elapsed == 2400, "Skipping short break resumes work");
            clock.Advance(540);
            Check(clock.Current == Notice.Warning && clock.UntilLong == 60, "Long warning at 49 minutes");
            clock.SnoozeLong();
            clock.Advance(299);
            Check(clock.Current == Notice.SnoozedLong && clock.UntilLong == 1, "Persistent long snooze continues work");
            clock.Advance(1);
            Check(clock.Current == Notice.Long && clock.RestRemaining == 300, "Long snooze expires");
            clock.Advance(300);
            Check(clock.Current == Notice.Complete && clock.Elapsed == 0, "Long rest starts a new round");
            Check(clock.CompletionRemaining == 8, "Long completion keeps its previous duration");
            clock.Advance(1200);
            Check(clock.Current == Notice.Short, "New round schedules short break");

            clock = new BreakTimer { LongMinutes = 3 };
            clock.Advance(1200);
            clock.Skip();
            clock.Advance(1200);
            clock.Skip();
            clock.Advance(600);
            Check(clock.Current == Notice.Long && clock.RestRemaining == 180, "50-minute long uses configured duration");
            clock.SnoozeLong();
            Check(clock.Current == Notice.SnoozedLong, "An active long break can be snoozed");
            clock.Advance(300);
            clock.Skip();
            Check(clock.Elapsed == 0 && clock.Current == Notice.None, "Skipping a long break resets the round");
            clock.Advance(30);
            clock.Pause();
            clock.Advance(BreakTimer.PauseLength - 1);
            Check(clock.Paused && clock.Elapsed == 30, "Manual pause freezes work");
            clock.Advance(2);
            Check(!clock.Paused && clock.Elapsed == 31, "Automatic resume keeps progress");
            clock.Pause();
            clock.Resume();
            clock.Locked = true;
            clock.Advance(120);
            clock.Locked = false;
            clock.Sleeping = true;
            clock.Advance(120);
            clock.Sleeping = false;
            clock.Advance(1);
            Check(clock.Elapsed == 32, "Lock and suspend preserve elapsed time");

            foreach (int minutes in new[] { 15, 30, 60 })
            {
                clock.Pause(minutes * 60);
                clock.Advance(minutes * 60 - 1);
                Check(clock.PauseRemaining == 1 && clock.Elapsed == 32, "Preset DND preserves progress");
                clock.Advance(1);
                Check(!clock.Paused && clock.Elapsed == 32, "Preset DND restores exactly on expiry");
            }
            clock.Pause(double.PositiveInfinity);
            clock.Advance(3600);
            Check(clock.PausedManually && clock.Elapsed == 32, "Manual DND waits indefinitely");
            clock.Resume();
            var now = new DateTimeOffset(2026, 11, 29, 20, 30, 0, TimeSpan.FromHours(8));
            var zone = TimeZoneInfo.CreateCustomTimeZone("QA", TimeSpan.FromHours(8), "QA", "QA");
            var deadline = DesktopApp.NextPauseDeadline(new TimeSpan(21, 0, 0), now, zone);
            Check(deadline == now.AddMinutes(30), "A future local time is today");
            Check(DesktopApp.NextPauseDeadline(new TimeSpan(20, 15, 0), now, zone) == now.AddDays(1).AddMinutes(-15),
                "A passed local time is tomorrow");
            clock.PauseUntil(deadline, now);
            clock.Advance(10, deadline.AddSeconds(-1));
            Check(clock.PauseRemaining == 1 && clock.Elapsed == 32, "Custom DND follows its wall-clock deadline");
            clock.Advance(2, deadline.AddSeconds(1));
            Check(!clock.Paused && clock.Elapsed == 33, "Custom DND restores progress");
            clock.PauseUntil(deadline, now);
            clock.Sleeping = true;
            clock.Advance(1801, deadline.AddSeconds(1));
            Check(!clock.Paused && clock.Elapsed == 33, "Custom time can elapse during sleep without counting screen time");
        }

        private static void VerifyWindows(string directory)
        {
            var app = new DesktopApp { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var clock = new BreakTimer();
            var home = Capture(directory, "focus", Views.Focus(app), clock, 780, Placement.Center, true);
            var settings = Views.Settings(app);
            Find<RadioButton>(settings.Body, "随机").IsChecked = true;
            Capture(directory, "settings", settings, clock, 860, Placement.Center);
            var tray = Views.Tray(app, clock);
            Capture(directory, "tray", tray, clock, 320, Placement.Tray, afterOpen: () =>
                Find<Button>(tray.Body, "免打扰").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
            home.Activate();
            Pump();
            var foreground = GetForegroundWindow();
            clock.Start(BreakKind.Short);
            CaptureNotice(directory, "short", app, clock, 0);
            Check(GetForegroundWindow() == foreground, "Short reminder keeps the foreground window");
            clock.Advance(20);
            CaptureNotice(directory, "complete-short", app, clock, 3);
            clock.Pause();
            Capture(directory, "paused", Views.Paused(app, 2), clock, 556, Placement.Center);
            clock.Pause(double.PositiveInfinity);
            Capture(directory, "paused-manual", Views.Paused(app, 1), clock, 556, Placement.Center);
            clock = new BreakTimer();
            clock.Advance(1200);
            clock.Skip();
            clock.Advance(1200);
            clock.Skip();
            clock.Advance(540);
            CaptureNotice(directory, "warning", app, clock, 1);
            clock.SnoozeLong();
            CaptureNotice(directory, "snoozed-long", app, clock, 2);
            clock.Advance(300);
            CaptureNotice(directory, "long", app, clock, 0);
            clock.Advance(300);
            CaptureNotice(directory, "complete-long", app, clock, 0);
            home.Close();
            app.Shutdown();
        }

        private static T Find<T>(DependencyObject root, string name) where T : FrameworkElement
        {
            var match = root as T;
            if (match != null && AutomationProperties.GetName(match) == name) return match;
            foreach (var child in LogicalTreeHelper.GetChildren(root))
            {
                var element = child as DependencyObject;
                if (element == null) continue;
                var found = Find<T>(element, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void CaptureNotice(string directory, string name, DesktopApp app, BreakTimer clock, int character)
        {
            Check(clock.Current != Notice.None, name + " has an active reminder");
            double width;
            var view = DesktopApp.CreateNotice(app, clock, clock.Current, character, out width);
            Capture(directory, name, view, clock, width, clock.Current == Notice.Long ? Placement.Cover : Placement.Corner);
        }

        private static DesktopWindow Capture(string directory, string name, View view, BreakTimer clock,
            double width, Placement placement, bool keepOpen = false, Action afterOpen = null)
        {
            var window = new DesktopWindow(name, view.Body, width, placement);
            view.Update(clock);
            window.Open();
            Pump();
            if (afterOpen != null) afterOpen();
            window.UpdateLayout();
            Pump();
            window.Reposition();
            Check(window.IsWithinMonitor(), name + " is inside monitor bounds");
            view.Update(clock);
            Pump();
            int pixelsWide = (int)Math.Ceiling(window.ActualWidth);
            int pixelsHigh = (int)Math.Ceiling(window.ActualHeight);
            Check(pixelsWide >= 200 && pixelsHigh >= 75, name + " has visible content");
            var bitmap = new RenderTargetBitmap(pixelsWide, pixelsHigh, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(Path.Combine(directory, name + ".png"))) encoder.Save(file);
            if (!keepOpen) window.Close();
            return window;
        }

        private static void Pump()
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
        }

        private static void Check(bool passed, string label)
        {
            if (!passed) throw new InvalidOperationException(label);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    }
}
