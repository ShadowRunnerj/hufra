using System.Windows;
using System.Windows.Controls;

namespace Hufra.App.Views
{
    /// <summary>صفحة «بوت الديسكورد»: الشات + سيرفراتي والإدارة + أوامر البوت في مكان واحد.</summary>
    public class DiscordHubView : UserControl
    {
        public DiscordHubView()
        {
            FlowDirection = FlowDirection.RightToLeft;
            var tabs = new TabControl { Padding = new Thickness(0) };
            tabs.Items.Add(new TabItem { Header = "💬 الشات", Content = new DiscordBotView() });
            tabs.Items.Add(new TabItem { Header = "🏠 سيرفراتي والإدارة", Content = new MyServersView() });
            tabs.Items.Add(new TabItem { Header = "⚙ أوامر البوت", Content = new BotCommandsView() });
            Content = tabs;
        }
    }
}
