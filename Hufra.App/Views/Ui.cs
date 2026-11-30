using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Hufra.App.Views
{
    /// <summary>أدوات بناء واجهات بالكود (أزرار/نوافذ إدخال) بنمط حُفرة.</summary>
    public static class Ui
    {
        public static Button Btn(string text, RoutedEventHandler click, bool secondary = false, Brush bg = null)
        {
            var b = new Button
            {
                Content = text, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 6, 12, 6), FontSize = 12,
                Style = (Style)Application.Current.FindResource(secondary ? "SecondaryButtonStyle" : "PrimaryButtonStyle"),
            };
            if (bg != null) b.Background = bg;
            b.Click += click;
            return b;
        }

        public static TextBlock Label(string text, double size = 13, bool bold = false, string brushKey = "BrownDarkestBrush")
        {
            return new TextBlock
            {
                Text = text, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
                Foreground = (Brush)Application.Current.FindResource(brushKey),
            };
        }

        public static Border Card(UIElement child, double pad = 14)
        {
            return new Border
            {
                Style = (Style)Application.Current.FindResource("CardStyle"),
                Padding = new Thickness(pad), Margin = new Thickness(0, 0, 0, 10), Child = child,
            };
        }

        /// <summary>نافذة إدخال نص. ترجع null عند الإلغاء.</summary>
        public static string Ask(Window owner, string title, string label, string def = "")
        {
            var box = new TextBox { Text = def ?? "", Margin = new Thickness(12, 0, 12, 8), Padding = new Thickness(6, 4, 6, 4) };
            var win = new Window
            {
                Title = title, Width = 380, SizeToContent = SizeToContent.Height, Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft,
                ResizeMode = ResizeMode.NoResize,
            };
            string result = null;
            var ok = new Button { Content = "موافق", IsDefault = true, Margin = new Thickness(12, 0, 0, 12), Padding = new Thickness(18, 6, 18, 6), HorizontalAlignment = HorizontalAlignment.Left };
            ok.Click += (s, e) => { result = box.Text; win.DialogResult = true; };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(12, 12, 12, 6), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(box); panel.Children.Add(ok);
            win.Content = panel;
            win.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
            return win.ShowDialog() == true ? result : null;
        }

        public static bool Confirm(string text) =>
            MessageBox.Show(text, "حُفرة", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

        public static int ParseColor(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return 0;
            hex = hex.Trim().TrimStart('#');
            return int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v & 0xFFFFFF : 0;
        }
    }
}
