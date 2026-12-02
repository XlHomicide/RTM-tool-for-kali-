using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AriseOutfitRtm.Gui
{
    /// <summary>Tiny modal dialogs (Avalonia has no built-in MessageBox/InputBox).</summary>
    internal static class Dialogs
    {
        public static Task<bool> ConfirmAsync(Window owner, string title, string message)
        {
            TextBlock text = new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Avalonia.Thickness(16) };

            Button yes = new Button { Content = "Yes", Width = 80, IsDefault = true };
            Button no = new Button { Content = "No", Width = 80, IsCancel = true };

            Window window = new Window
            {
                Title = title,
                Width = 420,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };

            yes.Click += (_, _) => window.Close(true);
            no.Click += (_, _) => window.Close(false);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                Margin = new Avalonia.Thickness(16, 0, 16, 16),
            };
            buttons.Children.Add(yes);
            buttons.Children.Add(no);

            DockPanel root = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            root.Children.Add(text);
            window.Content = root;

            return window.ShowDialog<bool>(owner);
        }

        public static Task<string?> PromptAsync(Window owner, string title, string label, string initialValue = "")
        {
            TextBox box = new TextBox { Text = initialValue, Width = 280 };
            Button ok = new Button { Content = "OK", Width = 80, IsDefault = true };
            Button cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true };

            Window window = new Window
            {
                Title = title,
                Width = 360,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };

            ok.Click += (_, _) => window.Close(box.Text);
            cancel.Click += (_, _) => window.Close(null);

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            StackPanel stack = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 10 };
            stack.Children.Add(new TextBlock { Text = label });
            stack.Children.Add(box);
            stack.Children.Add(buttons);
            window.Content = stack;

            return window.ShowDialog<string?>(owner);
        }
    }
}
