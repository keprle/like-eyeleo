using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("望远")]
[assembly: System.Reflection.AssemblyDescription("屏幕休息提醒")]
[assembly: System.Reflection.AssemblyVersion("0.2.5.0")]

namespace WangYuan
{
    internal sealed class DesktopApp : Application
    {
        private readonly BreakTimer timer = new BreakTimer();
        private readonly Stopwatch monotonic = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private double lastTick;
        private ulong lastLongTick;
        private int lastPresentedLong;
        private double nextPositionCheck;
        private BreakTimer demo;
        private int demoCharacter;
        private Notice noticeOnScreen;
        private BreakTimer noticeOwner;
        private DesktopWindow panel;
        private View panelView;
        private string panelPage;
        private DesktopWindow popup;
        private View popupView;
        private DesktopWindow trayMenu;
        private View trayView;
        private Forms.NotifyIcon trayIcon;
        private Drawing.Icon trayArtwork;
        private DispatcherTimer heartbeat;
        private EventWaitHandle reopen;
        internal Preferences Options { get; private set; }

        [STAThread]
        internal static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--self-check") return SelfCheck.Run(args[1]);
            bool first;
            using (var instance = new Mutex(true, @"Local\WangYuan.Desktop.Mutex", out first))
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WangYuan.Desktop.Reopen"))
            {
                bool hidden = Array.IndexOf(args, "--hidden") >= 0;
                if (!first)
                {
                    if (!hidden) signal.Set();
                    return 0;
                }
                var app = new DesktopApp { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Initialize(signal, hidden);
                return app.Run();
            }
        }

        internal DesktopApp()
        {
            Options = new Preferences();
        }

        private void Initialize(EventWaitHandle signal, bool hidden)
        {
            reopen = signal;
            Options = Preferences.Load();
            timer.LongMinutes = Options.Minutes;
            trayArtwork = LoadTrayIcon(Forms.SystemInformation.SmallIconSize);
            trayIcon = new Forms.NotifyIcon { Icon = trayArtwork, Text = "望远", Visible = true };
            trayIcon.MouseClick += delegate(object sender, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left || e.Button == Forms.MouseButtons.Right)
                    Dispatcher.BeginInvoke(new Action(ToggleTray));
            };
            SystemEvents.SessionSwitch += SessionSwitch;
            SystemEvents.PowerModeChanged += PowerChanged;
            Exit += OnExit;
            if (!hidden) ShowHome();
            monotonic.Restart();
            lastTick = 0;
            lastLongTick = GetTickCount64();
            heartbeat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
            heartbeat.Tick += delegate
            {
                Tick();
                if (reopen.WaitOne(0)) ShowHome();
            };
            heartbeat.Start();
        }

        private void Advance()
        {
            double now = monotonic.Elapsed.TotalSeconds;
            double step = now - lastTick;
            lastTick = now;
            ulong longNow = GetTickCount64();
            double longStep = (longNow - lastLongTick) / 1000.0;
            lastLongTick = longNow;
            var localNow = DateTimeOffset.Now;
            timer.Advance(step, localNow, longStep);
            if (demo != null)
            {
                demo.Advance(step, localNow, longStep);
                if (timer.Current != Notice.None || timer.Paused || (demo.Current == Notice.None && !demo.Locked && !demo.Sleeping))
                    demo = null;
            }
        }

        private void Tick()
        {
            Advance();
            Refresh();
            if (lastTick < nextPositionCheck) return;
            nextPositionCheck = lastTick + 2;
            if (popup != null) popup.Reposition();
        }

        private void SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionUnlock ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.ConsoleConnect ||
                e.Reason == SessionSwitchReason.RemoteDisconnect || e.Reason == SessionSwitchReason.RemoteConnect)
            {
                bool locked = e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect ||
                    e.Reason == SessionSwitchReason.RemoteDisconnect;
                QueueSystemState(delegate(BreakTimer clock) { clock.Locked = locked; });
            }
        }

        private void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend || e.Mode == PowerModes.Resume)
                QueueSystemState(delegate(BreakTimer clock) { clock.Sleeping = e.Mode == PowerModes.Suspend; });
        }

        private void QueueSystemState(Action<BreakTimer> state)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(delegate
            {
                Advance();
                state(timer);
                if (demo != null) state(demo);
                Refresh();
            }));
        }

        internal void ShowHome()
        {
            CloseTray();
            ShowPanel(timer.Paused ? "暂停提醒" : "主面板", true);
        }

        internal void ShowSettings() { CloseTray(); ShowPanel("设置", true); }

        private void ShowPanel(string page, bool activate)
        {
            if (panel != null && panelPage == page)
            {
                if (activate) panel.Activate();
                return;
            }
            if (panel != null && page != "暂停提醒" && panelPage != "暂停提醒")
            {
                panelPage = page;
                panelView = page == "设置" ? Views.Settings(this) : Views.Focus(this);
                panel.Title = "望远 · " + page;
                panel.Width = page == "设置" ? 860 : 780;
                panel.Content = panelView.Body;
                panelView.Update(timer);
                if (activate) panel.Activate();
                return;
            }
            if (panel != null) panel.Close();
            panelPage = page;
            if (page == "设置") panelView = Views.Settings(this);
            else if (page == "暂停提醒") panelView = Views.Paused(this, RandomCharacter());
            else panelView = Views.Focus(this);
            var window = new DesktopWindow("望远 · " + page, panelView.Body,
                page == "设置" ? 860 : page == "暂停提醒" ? 556 : 780, Placement.Center);
            panel = window;
            panel.ShowActivated = activate;
            panel.Icon = LoadPanelIcon();
            panel.Closed += delegate
            {
                panel = null;
                panelView = null;
                panelPage = null;
            };
            panelView.Update(timer);
            panel.Open();
            HwndSource.FromHwnd(new WindowInteropHelper(panel).Handle).AddHook(PanelMessages);
        }

        private IntPtr PanelMessages(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0112 && (wParam.ToInt64() & 0xFFF0) == 0xF020)
            {
                handled = true;
                Dispatcher.BeginInvoke(new Action(delegate { if (panel != null) panel.Close(); }));
            }
            return IntPtr.Zero;
        }

        private void ToggleTray()
        {
            if (trayMenu != null) { CloseTray(); return; }
            Advance();
            if (timer.Current == Notice.Long && popup != null) { popup.Activate(); return; }
            trayView = Views.Tray(this, timer);
            trayView.Update(timer);
            var menu = new DesktopWindow("望远托盘菜单", trayView.Body, 320, Placement.Tray);
            trayMenu = menu;
            menu.Deactivated += delegate { if (trayMenu == menu) CloseTray(); };
            menu.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) CloseTray(); };
            menu.Closed += delegate { if (trayMenu == menu) { trayMenu = null; trayView = null; } };
            menu.Open();
            menu.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }

        private void CloseTray()
        {
            if (trayMenu == null) return;
            var closing = trayMenu;
            trayMenu = null;
            trayView = null;
            closing.Close();
        }

        internal void Start(BreakKind kind)
        {
            CloseTray();
            Advance();
            (demo ?? timer).Start(kind);
            Refresh();
        }

        internal void SnoozeLong()
        {
            Advance();
            (demo ?? timer).SnoozeLong();
            Refresh();
        }

        internal void Skip()
        {
            Advance();
            if (demo != null) demo = null;
            else timer.Skip();
            Refresh();
        }

        internal void PauseFor(int minutes)
        {
            ApplyPause(() => timer.Pause(minutes * 60));
        }

        internal void PauseManually()
        {
            ApplyPause(() => timer.Pause(double.PositiveInfinity));
        }

        internal void PauseUntil(TimeSpan time)
        {
            ApplyPause(delegate
            {
                var now = DateTimeOffset.Now;
                timer.PauseUntil(NextPauseDeadline(time, now, TimeZoneInfo.Local), now);
            });
        }

        internal static DateTimeOffset NextPauseDeadline(TimeSpan time, DateTimeOffset now, TimeZoneInfo zone)
        {
            var local = TimeZoneInfo.ConvertTime(now, zone);
            var date = local.Date.Add(time);
            if (date <= local.DateTime) date = date.AddDays(1);
            while (zone.IsInvalidTime(date)) date = date.AddMinutes(1);
            return new DateTimeOffset(date, zone.GetUtcOffset(date));
        }

        private void ApplyPause(Action apply)
        {
            CloseTray();
            Advance();
            if (timer.Current == Notice.Short || timer.Current == Notice.Long)
            {
                Refresh();
                return;
            }
            demo = null;
            apply();
            ShowHome();
            Refresh();
        }

        internal void Resume()
        {
            CloseTray();
            Advance();
            timer.Resume();
            ShowHome();
            Refresh();
        }

        internal void FromCompletion()
        {
            if (demo != null) demo = null;
            else timer.DismissCompletion();
            ShowHome();
            Refresh();
        }

        internal string Save(Preferences updated)
        {
            try
            {
                updated.Save(updated.Startup || Options.Startup);
                Options = updated;
                timer.LongMinutes = updated.Minutes;
                return "设置已保存";
            }
            catch (Exception error)
            {
                if (!(error is System.IO.IOException || error is UnauthorizedAccessException ||
                    error is System.Security.SecurityException))
                    throw;
                return "无法保存设置 · " + error.Message;
            }
        }

        internal string Preview(BreakKind kind, int minutes, int character)
        {
            Advance();
            if (timer.Paused || timer.Locked || timer.Sleeping || timer.Current != Notice.None)
                return "恢复计时或处理当前提醒后可预览";
            demo = new BreakTimer { LongMinutes = minutes };
            demoCharacter = character;
            demo.Start(kind);
            Refresh();
            return "预览中，本轮计时继续";
        }

        internal void Quit() { Shutdown(); }

        private int RandomCharacter() { return random.Next(Art.Names.Length); }

        private void Refresh()
        {
            bool newLong = lastPresentedLong != timer.LongStarts;
            lastPresentedLong = timer.LongStarts;
            if (panelPage == "暂停提醒" && !timer.Paused) ShowPanel("主面板", false);
            if (panelView != null) panelView.Update(timer);
            if (trayView != null) trayView.Update(timer);
            BreakTimer shown = demo ?? timer;
            Notice notice = shown.Current;
            if (notice != noticeOnScreen || shown != noticeOwner)
            {
                if (popup != null) popup.Close();
                popup = null;
                popupView = null;
                noticeOnScreen = notice;
                noticeOwner = shown;
                if (notice != Notice.None)
                {
                    bool covering = notice == Notice.Long;
                    if (covering) CloseTray();
                    int character = notice == Notice.Short ? (demo != null ? demoCharacter : Options.Character) : Preferences.RandomCharacter;
                    if (character == Preferences.RandomCharacter) character = RandomCharacter();
                    double width;
                    popupView = CreateNotice(this, shown, notice, character, out width);
                    popupView.Update(shown);
                    popup = new DesktopWindow(NoticeTitle(notice), popupView.Body, width, covering ? Placement.Cover : Placement.Corner);
                    if (covering)
                    {
                        popup.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
                        {
                            if (e.Key == Key.Escape) { e.Handled = true; SnoozeLong(); }
                        };
                        popup.Closing += PreventCoverClose;
                    }
                    popup.Open();
                    if (Options.Sound && demo == null && (notice == Notice.Warning || notice == Notice.Short || (covering && newLong)))
                        SystemSounds.Asterisk.Play();
                }
            }
            else if (popupView != null) popupView.Update(shown);
            if (trayIcon != null)
            {
                string tooltip = timer.Paused ? (timer.PausedManually ? "望远 · 免打扰，等待手动恢复" :
                    "望远 · 免打扰 " + Views.Time(timer.PauseRemaining)) :
                    "望远 · 下次" + (timer.NextIsLong ? "长休 " : "短休 ") + Views.Time(timer.UntilNext);
                if (trayIcon.Text != tooltip) trayIcon.Text = tooltip;
            }
        }

        private void PreventCoverClose(object sender, CancelEventArgs e)
        {
            if (noticeOwner != null && noticeOwner.Current == Notice.Long && (demo ?? timer) == noticeOwner)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(new Action(SnoozeLong));
            }
        }

        internal static View CreateNotice(DesktopApp app, BreakTimer source, Notice notice, int character, out double width)
        {
            width = 441;
            if (notice == Notice.Short) return Views.Short(app, character);
            if (notice == Notice.Warning) return Views.Warning(app, character);
            if (notice == Notice.SnoozedLong)
            {
                width = 358;
                return Views.SnoozedLong(app, character);
            }
            if (notice == Notice.Long) return Views.Long(app);
            if (source.CompletedKind == BreakKind.Short)
            {
                width = 371;
                return Views.CompleteShort(character);
            }
            width = 572;
            return Views.CompleteLong(app, character);
        }

        private static string NoticeTitle(Notice notice)
        {
            switch (notice)
            {
                case Notice.Short: return "望远 · 短休";
                case Notice.Long: return "望远 · 长休";
                case Notice.Warning: return "望远 · 长休预告";
                case Notice.SnoozedLong: return "望远 · 长休已推迟";
                default: return "望远 · 休息结束";
            }
        }

        private void OnExit(object sender, ExitEventArgs e)
        {
            heartbeat.Stop();
            SystemEvents.SessionSwitch -= SessionSwitch;
            SystemEvents.PowerModeChanged -= PowerChanged;
            if (trayIcon != null) trayIcon.Dispose();
            if (trayArtwork != null) trayArtwork.Dispose();
        }

        internal static BitmapFrame LoadPanelIcon()
        {
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIcon"))
                return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        internal static Drawing.Icon LoadTrayIcon(Drawing.Size size)
        {
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("TrayIcon"))
                return new Drawing.Icon(stream, size);
        }

        [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
    }
}
