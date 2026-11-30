using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace WangYuan
{
    internal sealed class View
    {
        internal UIElement Body;
        internal Action<BreakTimer> Update;

        internal View(UIElement body, Action<BreakTimer> update = null)
        {
            Body = body;
            Update = update ?? delegate { };
        }
    }

    internal static class Views
    {
        internal static string Time(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0, seconds - .00001));
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", total / 60, total % 60);
        }

        internal static View Focus(DesktopApp app)
        {
            var state = Ui.Text("●  计时中", 13, Ui.Green, true);
            var title = Ui.Text("", 23, Ui.Ink, true, 8);
            var clock = Ui.Clock(82, 1);
            Ui.Label(clock, "距离下一次休息");
            var hint = Ui.Text("", 14, Ui.Muted, false, 4);
            var choices = PauseChoices(app);
            choices.BorderBrush = Ui.Line;
            choices.BorderThickness = new Thickness(1);
            var options = new Popup { Child = choices, Placement = PlacementMode.Bottom, VerticalOffset = 6, AllowsTransparency = true };
            var pause = Ui.Button("免打扰", () => options.IsOpen = !options.IsOpen, ButtonLook.Secondary);
            options.PlacementTarget = pause;
            var start = Ui.Button("立即短休", delegate { app.Start(BreakKind.Short); });
            var copy = Ui.Stack(state, title, clock, hint, Ui.Row(20, start, pause), options);
            copy.Margin = new Thickness(26);
            var hero = new Grid { MinHeight = 299, Background = Ui.Brush("#F7F3FC") };
            var artwork = new Grid { HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false };
            artwork.Children.Add(new System.Windows.Shapes.Rectangle
            {
                Fill = new ImageBrush(Art.Courtyard()) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right }
            });
            var fade = new LinearGradientBrush { StartPoint = new Point(0, .5), EndPoint = new Point(1, .5) };
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(255, 247, 243, 252), 0));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(224, 247, 243, 252), .11));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(25, 247, 243, 252), .44));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 247, 243, 252), .68));
            artwork.Children.Add(new System.Windows.Shapes.Rectangle { Fill = fade });
            hero.Children.Add(artwork);
            hero.Children.Add(copy);
            hero.SizeChanged += delegate
            {
                artwork.Width = hero.ActualWidth * .65;
                hero.Clip = new RectangleGeometry(new Rect(0, 0, hero.ActualWidth, hero.ActualHeight), 17, 17);
            };
            var track = new Track(7);
            var elapsed = Ui.Text("", 15, Ui.Ink, true);
            var progress = Stat("本轮已用屏", elapsed, Ui.Stack(track, Timeline()));
            var longClock = Ui.Text("", 15, Ui.Ink, true);
            var longHint = Ui.Text("", 12, Ui.Muted);
            var nextLong = Stat("下次长休", longClock, longHint);
            var details = Ui.Columns(progress, nextLong, new GridLength(1.35, GridUnitType.Star), new GridLength(1, GridUnitType.Star), 12);
            details.Margin = new Thickness(0, 12, 0, 0);
            var dashboard = Ui.Stack(Ui.Surface(hero, 18, Brushes.Transparent, new Thickness(0), Ui.Brush("#EEE8F7")), details);
            dashboard.Margin = new Thickness(23);
            var frame = Frame(dashboard, "设置", app.ShowSettings);
            Window owner = null;
            EventHandler dismiss = (sender, e) => options.IsOpen = false;
            options.Opened += delegate
            {
                owner = Window.GetWindow(pause);
                if (owner != null)
                {
                    owner.Deactivated += dismiss;
                    owner.LocationChanged += dismiss;
                }
                choices.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            };
            options.Closed += delegate
            {
                if (owner == null) return;
                owner.Deactivated -= dismiss;
                owner.LocationChanged -= dismiss;
                owner = null;
            };
            pause.Unloaded += delegate { options.IsOpen = false; };
            frame.PreviewMouseDown += delegate
            {
                if (!pause.IsMouseOver && !choices.IsMouseOver) options.IsOpen = false;
            };
            KeyEventHandler escape = delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Escape || !options.IsOpen) return;
                options.IsOpen = false;
                pause.Focus();
                e.Handled = true;
            };
            frame.PreviewKeyDown += escape;
            choices.PreviewKeyDown += escape;
            return new View(frame, timer =>
            {
                bool nextLongBreak = timer.NextIsLong;
                title.Text = nextLongBreak ? "距离下次长休" : "距离下次短休";
                clock.Text = Time(timer.UntilNext);
                hint.Text = nextLongBreak ? "长休 " + timer.LongMinutes + " 分钟，起身活动一下" : "短休 20 秒，看看约 6 米外";
                elapsed.Text = Time(Math.Floor(timer.Elapsed)) + " / 50:00";
                track.Set(timer.Elapsed / BreakTimer.Round);
                longClock.Text = Time(timer.UntilLong);
                longHint.Text = "长休 " + timer.LongMinutes + " 分钟，结束后开始新一轮";
                bool resting = timer.Current == Notice.Short || timer.Current == Notice.Long;
                state.Text = resting ? "●  休息中" : "●  计时中";
                start.IsEnabled = !resting;
                pause.IsEnabled = !resting;
                if (resting) options.IsOpen = false;
            });
        }

        internal static View Paused(DesktopApp app, int character)
        {
            var clock = Ui.Clock(72, 7);
            Ui.Label(clock, "距离自动恢复");
            var elapsed = Ui.Text("", 14, Ui.Ink, true);
            var progress = new Track(7);
            var stat = Stat("暂停前已用屏", elapsed, progress);
            stat.Margin = new Thickness(0, 12, 0, 0);
            var detail = Ui.Text("", 14, Ui.Muted, false, 5);
            var copy = Ui.Stack(Ui.Kicker("免打扰 · 计时已暂停", Ui.Gold), Ui.Text("已开启免打扰", 27, Ui.Ink, true, 8),
                detail, clock, stat,
                Ui.Row(18, Ui.Button("立即恢复", app.Resume)));
            return new View(Ui.Surface(PortraitColumns(copy, character, 164, 230), 0, Brushes.White, new Thickness(30)), timer =>
            {
                clock.Visibility = timer.PausedManually ? Visibility.Collapsed : Visibility.Visible;
                if (timer.PausedManually) detail.Text = "等待手动恢复，用屏进度已保留。";
                else
                {
                    clock.Text = Time(timer.PauseRemaining);
                    detail.Text = timer.PauseDeadline.HasValue ? ResumeLabel(timer.PauseDeadline.Value) : "距离自动恢复";
                }
                elapsed.Text = Time(Math.Floor(timer.Elapsed)) + " / 50:00";
                progress.Set(timer.Elapsed / BreakTimer.Round);
            });
        }

        private static string ResumeLabel(DateTimeOffset deadline)
        {
            var local = deadline.ToLocalTime();
            string day = local.Date == DateTime.Today ? "今天 " : "明天 ";
            return day + local.ToString("HH:mm", CultureInfo.InvariantCulture) + " 自动恢复";
        }

        internal static View Short(DesktopApp app, int character)
        {
            var clock = Ui.Clock(52, 11);
            Ui.Label(clock, "短休剩余时间");
            var progress = new Track(4);
            var copy = Ui.Stack(Ui.Kicker("20-20-20 短休", Ui.Purple), Ui.Text("看向约 6 米外", 24, Ui.Ink, true, 7),
                Ui.Text("让视线停留 20 秒", 13, Ui.Muted, false, 4), clock,
                Ui.Row(10, Ui.Button("跳过", app.Skip, ButtonLook.Quiet)));
            var columns = PortraitColumns(copy, character, 158, 221);
            columns.Margin = new Thickness(23, 11, 9, 8);
            return new View(Card(Ui.Stack(columns, progress), 20), timer =>
            {
                clock.Text = Time(timer.RestRemaining);
                progress.Set(timer.RestRemaining / timer.RestLength);
            });
        }

        internal static View Warning(DesktopApp app, int character)
        {
            var clock = Ui.Text("", 13, Ui.Gold, true);
            var hint = Ui.Text("", 13, Ui.Muted);
            var description = Ui.Row(7, clock, hint);
            var copy = Ui.Stack(Ui.Kicker("长休预告", Ui.Gold), Ui.Text("准备离开屏幕", 24, Ui.Ink, true, 6), description,
                Ui.Row(13, Ui.Button("现在休息", delegate { app.Start(BreakKind.Long); }),
                    Ui.Button("推迟 5 分钟", app.SnoozeLong, ButtonLook.Secondary)));
            var columns = PortraitColumns(copy, character, 122, 148);
            columns.Margin = new Thickness(23, 12, 13, 12);
            var track = new Track(4);
            return new View(Card(Ui.Stack(columns, track), 20), timer =>
            {
                clock.Text = Time(timer.UntilLong);
                hint.Text = "后开始 " + timer.LongMinutes + " 分钟长休。";
                track.Set(timer.UntilLong / 60);
            });
        }

        internal static View SnoozedLong(DesktopApp app, int character)
        {
            var clock = Ui.Clock(34);
            Ui.Label(clock, "距离再次提醒");
            var hint = Ui.Text("后再次提醒", 12, Ui.Muted);
            hint.VerticalAlignment = VerticalAlignment.Bottom;
            var countdown = Ui.Row(3, clock, hint);
            hint.Margin = new Thickness(8, 0, 0, 8);
            var action = Ui.Button("现在长休", delegate { app.Start(BreakKind.Long); }, ButtonLook.Quiet, 32);
            var copy = Ui.Stack(Ui.Kicker("长休已推迟", Ui.Purple), countdown, Ui.Row(1, action));
            return new View(Card(PortraitColumns(copy, character, 82, 104), 20, new Thickness(17, 9, 12, 9)), timer =>
            {
                clock.Text = Time(timer.UntilLong);
            });
        }

        internal static View CompleteShort(int character)
        {
            var check = Ui.Text("✓", 16, Ui.Green, true);
            check.HorizontalAlignment = HorizontalAlignment.Center;
            check.VerticalAlignment = VerticalAlignment.Center;
            var mark = Ui.Surface(check, 15, Ui.Brush("#E9F3EC"), new Thickness(0));
            mark.Width = mark.Height = 30;
            var text = Ui.Stack(Ui.Text("短休完成", 15, Ui.Ink, true), Ui.Text("继续用屏计时", 12, Ui.Muted, false, 2));
            text.VerticalAlignment = VerticalAlignment.Center;
            var message = Ui.Columns(mark, text, GridLength.Auto, new GridLength(1, GridUnitType.Star), 9);
            return new View(Card(Ui.Columns(message, Art.Portrait(character, 62),
                new GridLength(1, GridUnitType.Star), new GridLength(54), 8), 16, new Thickness(12, 10, 12, 10)));
        }

        internal static View CompleteLong(DesktopApp app, int character)
        {
            var check = Ui.Text("✓", 22, Ui.Green, true);
            check.HorizontalAlignment = HorizontalAlignment.Center;
            check.VerticalAlignment = VerticalAlignment.Center;
            var mark = Ui.Surface(check, 22, Ui.Brush("#E9F3EC"), new Thickness(0));
            mark.Width = mark.Height = 43;
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.Margin = new Thickness(0, 0, 0, 10);
            var title = Ui.Text("", 27, Ui.Ink, true, 7);
            var description = Ui.Text("新一轮用屏计时已开始。", 14, Ui.Muted, false, 7);
            var track = new Track(7, true) { Margin = new Thickness(0, 19, 0, 0) };
            var copy = Ui.Stack(mark, Ui.Text("休息结束", 14, Ui.Green, true), title, description, track,
                Ui.Row(14, Ui.Button("回到主面板", app.FromCompletion)));
            return new View(Card(PortraitColumns(copy, character, 166, 246), 24, new Thickness(28)), timer =>
            {
                title.Text = timer.CompletedMinutes + " 分钟长休已完成";
                track.Set(timer.CompletionRemaining / BreakTimer.LongCompletionLength);
            });
        }

        internal static View Long(DesktopApp app)
        {
            var frame = new Grid { Background = Ui.Brush("#211B29"), ClipToBounds = true };
            var background = new System.Windows.Shapes.Rectangle
            {
                Fill = new ImageBrush(Art.Sunset()) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right }
            };
            var shade = new LinearGradientBrush { StartPoint = new Point(0, .5), EndPoint = new Point(1, .5) };
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(242, 33, 27, 41), 0));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(217, 36, 28, 42), .26));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(84, 48, 34, 50), .56));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 47, 30, 41), .78));
            frame.Children.Add(background);
            frame.Children.Add(new System.Windows.Shapes.Rectangle { Fill = shade });
            frame.Children.Add(new System.Windows.Shapes.Rectangle
            {
                Fill = new LinearGradientBrush(Color.FromArgb(99, 32, 24, 33), Color.FromArgb(0, 32, 24, 33),
                    new Point(.5, 1), new Point(.5, .6))
            });
            var clock = Ui.Clock(118, 9, Ui.Brush("#FFF2E8"), true);
            Ui.Label(clock, "长休剩余时间");
            var title = Ui.Text("起身走走", 54, Ui.Brush("#FAF4F1"), true, 8);
            var start = Ui.Stack(Ui.Text("长休", 15, Ui.Brush("#EAD2DF"), true), title,
                Ui.Text("离开屏幕，喝口水，活动一下肩颈。", 16, Ui.Brush("#EDE0E0"), false, 10), clock,
                Ui.Row(19, Ui.Button("推迟 5 分钟", app.SnoozeLong, ButtonLook.Dark),
                    Ui.Button("跳过长休", app.Skip, ButtonLook.DarkQuiet)));
            start.HorizontalAlignment = HorizontalAlignment.Left;
            start.VerticalAlignment = VerticalAlignment.Center;
            frame.Children.Add(start);
            frame.SizeChanged += delegate
            {
                start.Margin = new Thickness(Math.Max(26, Math.Min(168, frame.ActualWidth * .09)), 0, 18, 0);
                title.FontSize = Math.Max(32, Math.Min(54, frame.ActualWidth * .037));
                clock.FontSize = Math.Max(70, Math.Min(126, frame.ActualWidth * .09));
            };
            return new View(frame, timer => { clock.Text = Time(timer.RestRemaining); });
        }

        internal static View Tray(DesktopApp app, BreakTimer timer)
        {
            var time = Ui.Text("", 13, Ui.Muted, false, 5);
            var heading = Ui.Stack(Ui.Brand(), time);
            heading.Margin = new Thickness(12, 9, 12, 10);
            var choices = PauseChoices(app);
            choices.Visibility = Visibility.Collapsed;
            var pause = Ui.MenuButton("Ⅱ", "免打扰", () => TogglePauseChoices(choices));
            var resume = Ui.MenuButton("▷", "立即恢复", app.Resume);
            var rest = Ui.MenuButton("◷", "立即短休", delegate { app.Start(BreakKind.Short); });
            var buttons = new FrameworkElement[] { Ui.MenuButton("⌂", "打开主面板", app.ShowHome), rest, pause, choices, resume,
                Ui.MenuButton("⚙", "设置", app.ShowSettings), Ui.MenuButton("↗", "退出", app.Quit) };
            var menu = Ui.Stack(heading, new Border { Height = 1, Background = Ui.Line });
            foreach (var button in buttons)
            {
                button.Margin = new Thickness(0, 2, 0, 0);
                menu.Children.Add(button);
            }
            var view = new View(Card(menu, 16, new Thickness(8)), value =>
            {
                bool resting = value.Current == Notice.Short || value.Current == Notice.Long;
                rest.IsEnabled = !value.Paused && !resting;
                pause.IsEnabled = !resting;
                choices.IsEnabled = !resting;
                pause.Visibility = value.Paused ? Visibility.Collapsed : Visibility.Visible;
                resume.Visibility = value.Paused ? Visibility.Visible : Visibility.Collapsed;
                if (value.Paused) choices.Visibility = Visibility.Collapsed;
                time.Text = value.Paused ? (value.PausedManually ? "免打扰 · 等待手动恢复" : Time(value.PauseRemaining) + " 后恢复") :
                    "距离下次" + (value.NextIsLong ? "长休 " : "短休 ") + Time(value.UntilNext);
            });
            view.Update(timer);
            return view;
        }

        private static void TogglePauseChoices(Border choices)
        {
            choices.Visibility = choices.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (choices.Visibility == Visibility.Visible) choices.BringIntoView();
        }

        private static Border PauseChoices(DesktopApp app)
        {
            var presets = Ui.Row(0, Ui.Button("15 分钟", () => app.PauseFor(15), ButtonLook.Secondary, 33),
                Ui.Button("30 分钟", () => app.PauseFor(30), ButtonLook.Secondary, 33),
                Ui.Button("1 小时", () => app.PauseFor(60), ButtonLook.Secondary, 33));
            var time = new TextBox { Width = 68, Height = 30, MaxLength = 5, FontSize = 14,
                Padding = new Thickness(5, 0, 5, 0), VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
                BorderBrush = Ui.Line, ToolTip = "24 小时制，例如 18:30" };
            Ui.Label(time, "恢复时间，24 小时制");
            var feedback = Ui.Text("24 小时制，例如 18:30", 11, Ui.Muted, false, 5);
            Action apply = delegate
            {
                DateTime selected;
                if (DateTime.TryParseExact(time.Text.Trim().Replace('：', ':'),
                    new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out selected))
                {
                    app.PauseUntil(selected.TimeOfDay);
                    return;
                }
                feedback.Text = "请输入有效时间，例如 18:30";
                feedback.Foreground = Ui.Gold;
                time.Focus();
            };
            time.KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key != System.Windows.Input.Key.Enter) return;
                e.Handled = true;
                apply();
            };
            var label = Ui.Text("恢复时间", 12, Ui.Muted);
            label.VerticalAlignment = VerticalAlignment.Center;
            var custom = Ui.Row(9, label, time, Ui.Button("确定", apply, ButtonLook.Primary, 32));
            var manual = Ui.Row(4, Ui.Button("直到我恢复", app.PauseManually, ButtonLook.Quiet, 32));
            return Ui.Surface(Ui.Stack(presets, custom, feedback, manual), 11, Ui.Brush("#F5F1FB"), new Thickness(10));
        }

        internal static View Settings(DesktopApp app)
        {
            int minutes = app.Options.Minutes;
            int character = app.Options.Character;
            var sound = Ui.Switch("提示音", app.Options.Sound);
            var startup = Ui.Switch("开机启动", app.Options.Startup);
            var lengths = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            foreach (int value in new[] { 3, 5, 10 })
            {
                int choice = value;
                var radio = new RadioButton { Content = value + " 分钟", GroupName = "休息时长", IsChecked = value == minutes,
                    Margin = new Thickness(0, 0, 6, 0) };
                Ui.Choice(radio);
                radio.Checked += delegate { minutes = choice; };
                lengths.Children.Add(radio);
            }
            var rule = Ui.Surface(Ui.Stack(Ui.Text("20-20-20 短休", 13, Ui.ClockInk, true),
                Ui.Text("每 20 分钟，看向约 6 米外 20 秒。", 13, Ui.ClockInk)),
                11, Ui.Brush("#F4EEFB"), new Thickness(11));
            var left = Ui.Stack(Ui.Text("休息提醒", 16, Ui.Ink, true), rule,
                Ui.Text("长休时长", 14, Ui.Ink, true, 14), lengths,
                Ui.Text("每累计用屏 50 分钟提醒一次", 13, Ui.Muted, false, 10), sound, startup);
            rule.Margin = new Thickness(0, 8, 0, 0);
            var image = Art.Portrait(character, 151);
            var name = Ui.Text(CharacterPreviewName(character), 12, Ui.ClockInk, true);
            var nameTag = Ui.Surface(name, 6, Brushes.White, new Thickness(7, 3, 7, 3));
            nameTag.HorizontalAlignment = HorizontalAlignment.Left;
            nameTag.VerticalAlignment = VerticalAlignment.Bottom;
            var sample = new Grid();
            sample.Children.Add(image);
            sample.Children.Add(nameTag);
            var sampleFrame = Ui.Surface(sample, 12, Art.Tint(character), new Thickness(6));
            sampleFrame.Margin = new Thickness(0, 8, 0, 0);
            var roles = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 8, 0, 0) };
            for (int i = 0; i <= Art.Names.Length; i++)
            {
                bool random = i == Art.Names.Length;
                int selected = random ? Preferences.RandomCharacter : i;
                string label = random ? "随机" : Art.Names[i];
                UIElement thumbnail = Art.Portrait(selected, 40);
                var radio = new RadioButton
                {
                    Content = Ui.Stack(thumbnail, Ui.Text(label, 11, Ui.Muted)),
                    GroupName = "短休角色", IsChecked = selected == character,
                    Margin = new Thickness(1, 0, 1, 0), VerticalContentAlignment = VerticalAlignment.Center
                };
                Ui.Choice(radio);
                AutomationProperties.SetName(radio, label);
                radio.Checked += delegate
                {
                    character = selected;
                    image.Source = Art.Portrait(selected, 151).Source;
                    name.Text = CharacterPreviewName(selected);
                    sampleFrame.Background = Art.Tint(selected);
                };
                roles.Children.Add(radio);
            }
            var right = Ui.Stack(Ui.Text("短休角色", 16, Ui.Ink, true), sampleFrame, roles);
            var sections = Ui.Columns(SettingCard(left), SettingCard(right), new GridLength(1, GridUnitType.Star),
                new GridLength(1, GridUnitType.Star), 16);
            sections.Margin = new Thickness(0, 11, 0, 0);
            var status = Ui.Text("设置保存在这台电脑", 13, Ui.Muted, false, 8);
            var actions = Ui.Row(0,
                Ui.Button("预览短休", delegate { status.Text = app.Preview(BreakKind.Short, minutes, character); }, ButtonLook.Secondary),
                Ui.Button("预览长休", delegate { status.Text = app.Preview(BreakKind.Long, minutes, character); }, ButtonLook.Quiet),
                Ui.Button("应用设置", delegate
                {
                    status.Text = app.Save(new Preferences { Minutes = minutes, Character = character,
                        Sound = sound.IsChecked == true, Startup = startup.IsChecked == true });
                }));
            var footer = Ui.Columns(status, actions, new GridLength(1, GridUnitType.Star), GridLength.Auto, 10);
            footer.Margin = new Thickness(0, 14, 0, 0);
            var content = Ui.Stack(Ui.Text("设置", 28, Ui.Ink, true), sections, footer);
            content.Margin = new Thickness(24, 18, 24, 22);
            return new View(Frame(content, "返回主面板", app.ShowHome));
        }

        private static string CharacterPreviewName(int selection)
        {
            return selection == Preferences.RandomCharacter ? "每次短休随机" : Art.Names[selection];
        }

        private static Border SettingCard(UIElement content)
        {
            return Ui.Surface(content, 15, Brushes.White, new Thickness(14), Ui.Line);
        }

        private static UIElement Frame(UIElement content, string link, Action action)
        {
            var header = Ui.Columns(Ui.Brand(), Ui.Button(link, action, ButtonLook.Quiet, 36),
                new GridLength(1, GridUnitType.Star), GridLength.Auto, 0);
            header.Margin = new Thickness(22, 10, 22, 10);
            var dock = new DockPanel();
            var top = Ui.Stack(header, new Border { Height = 1, Background = Ui.Line });
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);
            dock.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return dock;
        }

        private static Grid PortraitColumns(StackPanel copy, int character, double width, double height)
        {
            copy.VerticalAlignment = VerticalAlignment.Center;
            return Ui.Columns(copy, Art.Portrait(character, height), new GridLength(1, GridUnitType.Star), new GridLength(width), 8);
        }

        private static UIElement Card(UIElement content, int radius, Thickness? padding = null)
        {
            var card = Ui.Surface(content, radius, Brushes.White, padding ?? new Thickness(0), Ui.Line);
            card.Margin = new Thickness(8, 6, 8, 11);
            card.Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = .18,
                Color = Color.FromRgb(60, 43, 104), RenderingBias = RenderingBias.Performance };
            return card;
        }

        private static Border Stat(string title, TextBlock value, UIElement body)
        {
            var heading = Ui.Columns(Ui.Text(title, 13, Ui.Muted), value,
                new GridLength(1, GridUnitType.Star), GridLength.Auto, 6);
            heading.Margin = new Thickness(0, 0, 0, 10);
            return Ui.Surface(Ui.Stack(heading, body), 15, Brushes.White, new Thickness(14), Ui.Line);
        }

        private static UIElement Timeline()
        {
            var ticks = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < 10; i++) ticks.ColumnDefinitions.Add(new ColumnDefinition());
            var first = Ui.Text("0", 11, Ui.Muted);
            var end = Ui.Text("50 分钟", 11, Ui.Muted);
            var twenty = Ui.Text("20", 11, Ui.Muted);
            var forty = Ui.Text("40", 11, Ui.Muted);
            twenty.HorizontalAlignment = forty.HorizontalAlignment = HorizontalAlignment.Center;
            end.HorizontalAlignment = HorizontalAlignment.Right;
            foreach (var tick in new[] { first, twenty, forty, end }) ticks.Children.Add(tick);
            Grid.SetColumn(twenty, 3);
            Grid.SetColumnSpan(twenty, 2);
            Grid.SetColumn(forty, 7);
            Grid.SetColumnSpan(forty, 2);
            Grid.SetColumn(end, 8);
            Grid.SetColumnSpan(end, 2);
            return ticks;
        }
    }
}
