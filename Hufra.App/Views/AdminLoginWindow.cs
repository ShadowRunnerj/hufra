using System.Windows;
using System.Windows.Controls;
using Hufra.Core.Admin;
using Hufra.Core.Discord;

namespace Hufra.App.Views
{
    /// <summary>نافذة رمز الأدمن. الرمز يُرسل للخادم فقط، ولا يُخزَّن في التطبيق.</summary>
    public class AdminLoginWindow : Window
    {
        private readonly PasswordBox _code = new PasswordBox { Margin = new Thickness(14, 0, 14, 8), Padding = new Thickness(6, 5, 6, 5) };
        private readonly TextBlock _status = new TextBlock { Margin = new Thickness(14, 0, 14, 8), TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.Firebrick };
        private readonly Button _ok = new Button { Content = "دخول", IsDefault = true, Margin = new Thickness(14, 0, 0, 14), Padding = new Thickness(20, 6, 20, 6), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly AdminApi _api;
        public AdminApi Api => _api;

        public AdminLoginWindow(AdminApi api)
        {
            _api = api;
            Title = "الإدارة — رمز الأدمن"; Width = 360; SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; FlowDirection = FlowDirection.RightToLeft;
            ResizeMode = ResizeMode.NoResize;
            var p = new StackPanel();
            p.Children.Add(new TextBlock { Text = "أدخل رمز دخول الأدمن:", Margin = new Thickness(14, 14, 14, 6) });
            p.Children.Add(_code); p.Children.Add(_status); p.Children.Add(_ok);
            Content = p;
            _ok.Click += async (s, e) =>
            {
                _ok.IsEnabled = false; _status.Text = "⏳ جاري التحقق...";
                try { await _api.LoginAsync(_code.Password); DialogResult = true; }
                catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
                catch (System.Exception ex) { _status.Text = "❌ " + ex.Message; }
                finally { _ok.IsEnabled = true; }
            };
            Loaded += (s, e) => _code.Focus();
        }
    }
}
