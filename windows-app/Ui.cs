using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WangYuan
{
    internal enum ButtonLook { Primary, Secondary, Quiet, Dark, DarkQuiet }

    internal static class Ui
    {
        internal static readonly Brush Ink = Brush("#27243B");
        internal static readonly Brush Muted = Brush("#605B76");
        internal static readonly Brush Purple = Brush("#5943A3");
        internal static readonly Brush ClockInk = Brush("#3F306E");
        internal static readonly Brush Line = Brush("#E5E0EF");
        internal static readonly Brush Green = Brush("#3B6B53");
        internal static readonly Brush Gold = Brush("#8A5726");
        internal static readonly FontFamily Chinese = new FontFamily("Microsoft YaHei UI, Segoe UI");
        internal static readonly FontFamily Segoe = new FontFamily("Segoe UI");

        internal static SolidColorBrush Brush(string hex)
        {
            var value = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            value.Freeze();
            return value;
        }

        internal static TextBlock Text(string text, double size, Brush color = null, bool bold = false, double top = 0)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = color ?? Ink,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Margin = new Thickness(0, top, 0, 0), TextWrapping = TextWrapping.Wrap
            };
        }

        internal static TextBlock Clock(double size, double top = 0, Brush color = null, bool light = false)
        {
            var clock = Text("00:00", size, color ?? ClockInk, !light, top);
            clock.FontFamily = Segoe;
            clock.FontWeight = light ? FontWeights.Light : FontWeights.SemiBold;
            clock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
            return clock;
        }

        internal static StackPanel Stack(params UIElement[] items)
        {
            var stack = new StackPanel();
            foreach (var item in items) stack.Children.Add(item);
            return stack;
        }

        internal static StackPanel Row(double top, params UIElement[] items)
        {
            var row = Stack(items);
            row.Orientation = Orientation.Horizontal;
            row.Margin = new Thickness(0, top, 0, 0);
            for (int i = 1; i < items.Length; i++) ((FrameworkElement)items[i]).Margin = new Thickness(8, 0, 0, 0);
            return row;
        }

        internal static Border Surface(UIElement child, double radius, Brush background, Thickness padding, Brush line = null)
        {
            return new Border
            {
                Child = child, CornerRadius = new CornerRadius(radius), Background = background,
                BorderBrush = line, BorderThickness = line == null ? new Thickness(0) : new Thickness(1),
                Padding = padding
            };
        }

        internal static Grid Columns(UIElement left, UIElement right, GridLength first, GridLength second, double gap)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = first });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = second });
            grid.Children.Add(left);
            grid.Children.Add(right);
            Grid.SetColumn(right, 2);
            return grid;
        }

        internal static FrameworkElement Kicker(string text, Brush color)
        {
            var label = Text(text, 13, color, true);
            var dot = new Ellipse
            {
                Width = 8, Height = 8, Fill = color, VerticalAlignment = VerticalAlignment.Center
            };
            return Row(0, dot, label);
        }

        internal static FrameworkElement Brand()
        {
            var eye = new Grid { Width = 20, Height = 16 };
            eye.Children.Add(new Ellipse { Width = 17, Height = 10, Stroke = Purple, StrokeThickness = 1.5,
                RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(-12) });
            eye.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = Purple });
            var icon = Surface(eye, 9, Brush("#EBE4FA"), new Thickness(5, 7, 5, 7));
            var name = Text("望远", 15, Ink, true);
            name.VerticalAlignment = VerticalAlignment.Center;
            return Row(0, icon, name);
        }

        internal static Button Button(string label, Action click, ButtonLook look = ButtonLook.Primary, double height = 42)
        {
            bool dark = look == ButtonLook.Dark || look == ButtonLook.DarkQuiet;
            Brush background = Brushes.Transparent;
            Brush border = Brushes.Transparent;
            Brush foreground = Muted;
            Brush hover = Brush("#F0EBFA");
            if (dark)
            {
                foreground = Brush("#FAF4F1");
                hover = Brush("#483848");
                if (look == ButtonLook.Dark)
                {
                    background = Brush("#E82D2434");
                    border = Brush("#8F7A8D");
                }
            }
            else if (look == ButtonLook.Primary)
            {
                background = Purple;
                foreground = Brushes.White;
                hover = Brush("#483584");
            }
            else if (look == ButtonLook.Secondary)
            {
                background = Brushes.White;
                border = Brush("#DED7ED");
                foreground = Brush("#483584");
            }
            var button = new Button
            {
                Content = label, Foreground = foreground, FontWeight = FontWeights.Bold,
                FontSize = 13, MinHeight = height, Padding = new Thickness(13, 5, 13, 5),
                Cursor = Cursors.Hand, Background = background, HorizontalContentAlignment = HorizontalAlignment.Center
            };
            var frame = new FrameworkElementFactory(typeof(Border), "frame");
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            frame.SetValue(Border.BorderBrushProperty, border);
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.BackgroundProperty, background);
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            frame.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
            var over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(Border.BackgroundProperty, hover, "frame"));
            template.Triggers.Add(over);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, dark ? Brush("#F1CFEB") : Brush("#7155CE"), "frame"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "frame"));
            template.Triggers.Add(focus);
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .45, "frame"));
            template.Triggers.Add(disabled);
            button.Template = template;
            button.Click += delegate { click(); };
            return button;
        }

        internal static Button MenuButton(string symbol, string label, Action action)
        {
            var button = Button(label, action, ButtonLook.Quiet, 40);
            var mark = Text(symbol, 16, Purple, true);
            mark.Width = 20;
            button.Content = Row(0, mark, Text(label, 13, Ink));
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            Label(button, label);
            return button;
        }

        internal static void Choice(RadioButton choice)
        {
            choice.Padding = new Thickness(8, 5, 8, 5);
            choice.MinHeight = 34;
            choice.FontSize = 12;
            choice.Foreground = Muted;
            choice.Cursor = Cursors.Hand;
            var border = new FrameworkElementFactory(typeof(Border), "frame");
            border.SetValue(Border.BackgroundProperty, Brushes.White);
            border.SetValue(Border.BorderBrushProperty, Line);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(content);
            var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = border };
            var selected = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, Brush("#F2ECFB"), "frame"));
            selected.Setters.Add(new Setter(Border.BorderBrushProperty, Brush("#9B84CC"), "frame"));
            template.Triggers.Add(selected);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Brush("#7155CE"), "frame"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "frame"));
            template.Triggers.Add(focus);
            choice.Template = template;
        }

        internal static CheckBox Switch(string label, bool value)
        {
            var box = new CheckBox
            {
                Content = label, IsChecked = value, Cursor = Cursors.Hand, MinHeight = 31,
                Margin = new Thickness(0, 8, 0, 0), FontSize = 13, Foreground = Ink
            };
            var layout = new FrameworkElementFactory(typeof(DockPanel));
            var pill = new FrameworkElementFactory(typeof(Border), "pill");
            pill.SetValue(DockPanel.DockProperty, Dock.Right);
            pill.SetValue(FrameworkElement.WidthProperty, 41.0);
            pill.SetValue(FrameworkElement.HeightProperty, 24.0);
            pill.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            pill.SetValue(Border.BackgroundProperty, Brush("#777283"));
            var lever = new FrameworkElementFactory(typeof(Ellipse), "lever");
            lever.SetValue(FrameworkElement.WidthProperty, 18.0);
            lever.SetValue(FrameworkElement.HeightProperty, 18.0);
            lever.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            lever.SetValue(FrameworkElement.MarginProperty, new Thickness(3));
            lever.SetValue(Shape.FillProperty, Brushes.White);
            pill.AppendChild(lever);
            layout.AppendChild(pill);
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            layout.AppendChild(content);
            var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = layout };
            var selected = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true };
            selected.Setters.Add(new Setter(Border.BackgroundProperty, Purple, "pill"));
            selected.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "lever"));
            template.Triggers.Add(selected);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Brush("#7155CE"), "pill"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "pill"));
            template.Triggers.Add(focus);
            box.Template = template;
            return box;
        }

        internal static void Label(FrameworkElement item, string name) { AutomationProperties.SetName(item, name); }
    }

    internal sealed class Track : Grid
    {
        private readonly Border fill;
        private double fraction;

        internal Track(double height, bool green = false)
        {
            Height = height;
            Children.Add(Ui.Surface(null, 8, Ui.Brush(green ? "#EAF0EC" : "#ECE6F5"), new Thickness(0)));
            fill = Ui.Surface(null, 8, Ui.Brush(green ? "#58846C" : "#765AC5"), new Thickness(0));
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            Children.Add(fill);
            SizeChanged += delegate { Set(fraction); };
        }

        internal void Set(double value)
        {
            fraction = Math.Max(0, Math.Min(1, value));
            fill.Width = ActualWidth * fraction;
        }
    }
}
