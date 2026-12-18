using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TatCalendar
{
    internal sealed class CalendarDialog
    {
        internal readonly Window Window;
        internal readonly StackPanel Content = new StackPanel();
        internal readonly StackPanel Footer = new StackPanel();
        readonly StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

        internal CalendarDialog(Window owner, string name, string title, string description, double width)
        {
            Window = new Window
            {
                Owner = owner, Name = name, Title = title, ShowInTaskbar = false,
                Width = Math.Min(width, SystemParameters.WorkArea.Width - 24),
                MaxHeight = SystemParameters.WorkArea.Height - 18,
                SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = owner.FontFamily, FontSize = owner.FontSize, Foreground = owner.Foreground,
                Background = Brushes.White, Resources = owner.Resources
            };
            NameScope.SetNameScope(Window, new NameScope());
            var shell = new DockPanel { Margin = new Thickness(24) };
            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            header.Children.Add(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            header.Children.Add(new TextBlock { Text = description, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
            DockPanel.SetDock(header, Dock.Top);
            shell.Children.Add(header);
            actions.Margin = new Thickness(0, 16, 0, 0);
            DockPanel.SetDock(actions, Dock.Bottom);
            shell.Children.Add(actions);
            DockPanel.SetDock(Footer, Dock.Bottom);
            shell.Children.Add(Footer);
            shell.Children.Add(new ScrollViewer { Content = Content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            Window.Content = shell;
            Button("Cancel", "Cancel", null, false).IsCancel = true;
        }

        internal void Register(FrameworkElement element, string name)
        {
            element.Name = name;
            Window.RegisterName(name, element);
        }

        internal Button Button(string name, string label, Action accept, bool primary)
        {
            var button = new Button { Content = label, Margin = new Thickness(6, 0, 0, 0), MinHeight = 35 };
            Register(button, name);
            if (primary) button.Style = (Style)Window.Resources["Primary"];
            if (accept != null) button.Click += delegate { accept(); Window.DialogResult = true; };
            actions.Children.Add(button);
            return button;
        }

        internal void Line(string message)
        {
            Content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        }

        internal void PathLine(string path)
        {
            Content.Children.Add(new TextBlock { Text = path, ToolTip = path, TextWrapping = TextWrapping.Wrap,
                FontSize = 12, Margin = new Thickness(0, 0, 0, 10) });
        }

        internal void Notice(string message)
        {
            Content.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 246, 224)), CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(10, 7, 10, 7),
                Child = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13 }
            });
        }
    }
}
