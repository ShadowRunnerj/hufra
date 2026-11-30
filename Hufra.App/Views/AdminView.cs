using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Hufra.Core.Admin;
using Hufra.Core.Discord;

namespace Hufra.App.Views
{
    /// <summary>لوحة الأدمن: كل البيانات تأتي من الخادم، ولا توجد بيانات تجريبية.</summary>
    public class AdminView : UserControl
    {
        private readonly AdminApi _api;
        private readonly TextBlock _status = Ui.Label("", 12);
        private readonly StackPanel _stats = new StackPanel();
        private readonly StackPanel _clients = new StackPanel();
        private readonly TextBox _noticeTitle = new TextBox { Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(6, 4, 6, 4) };
        private readonly TextBox _noticeText = new TextBox { Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(6, 4, 6, 4), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };

        public AdminView(AdminApi api)
        {
            _api = api;
            FlowDirection = FlowDirection.RightToLeft;
            var root = new StackPanel();
            root.Children.Add(Ui.Label("🛡 لوحة الإدارة", 20, true));
            root.Children.Add(_status);

            root.Children.Add(Ui.Label("الإحصائيات", 15, true));
            root.Children.Add(Ui.Card(_stats));

            root.Children.Add(Ui.Label("إشعار لجميع العملاء", 15, true));
            var noticeBox = new StackPanel();
            noticeBox.Children.Add(Ui.Label("العنوان"));
            noticeBox.Children.Add(_noticeTitle);
            noticeBox.Children.Add(Ui.Label("النص (اتركه فارغاً ثم أرسل لإلغاء الإشعار الحالي)"));
            noticeBox.Children.Add(_noticeText);
            noticeBox.Children.Add(Ui.Btn("📣 إرسال الإشعار", Notice_Click));
            root.Children.Add(Ui.Card(noticeBox));

            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Ui.Label("العملاء", 15, true));
            head.Children.Add(new TextBlock { Width = 12 });
            head.Children.Add(Ui.Btn("🔄 تحديث", async (s, e) => await LoadAsync(), true));
            root.Children.Add(head);
            root.Children.Add(Ui.Card(_clients));

            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
            Loaded += async (s, e) => await LoadAsync();
        }

        private static string Date(long ms) => ms <= 0 ? "-" : DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("yyyy/MM/dd HH:mm");

        private async System.Threading.Tasks.Task LoadAsync()
        {
            _status.Text = "⏳ جاري التحميل...";
            try
            {
                var st = await _api.GetStatsAsync();
                _stats.Children.Clear();
                _stats.Children.Add(Ui.Label($"🏠 سيرفرات Discord المرتبطة (اللي فيها البوت): {st.BotGuilds}"));
                _stats.Children.Add(Ui.Label("🤖 البوت: متصل بـ Discord عبر الخادم"));
                _stats.Children.Add(Ui.Label("👥 إجمالي العملاء: " + (st.Clients?.ToString() ?? "غير متاح (اربط قاعدة HUFRA_KV)")));
                _stats.Children.Add(Ui.Label("⛔ المحظورون: " + (st.Banned?.ToString() ?? "غير متاح")));
                _stats.Children.Add(Ui.Label("🧾 الاشتراكات: " + (st.Subscriptions?.ToString() ?? "غير مفعّلة بعد (قريباً)")));
                _stats.Children.Add(Ui.Label("🔑 إنشاء أكواد الاشتراك: قريباً", 12, false, "BrownPrimaryBrush"));

                _clients.Children.Clear();
                if (!st.Kv)
                {
                    _clients.Children.Add(Ui.Label("قاعدة بيانات العملاء غير مربوطة. أنشئ KV Namespace في Cloudflare واربطه باسم HUFRA_KV ليبدأ تسجيل العملاء."));
                }
                else
                {
                    var list = await _api.GetClientsAsync();
                    if (list.Count == 0) _clients.Children.Add(Ui.Label("لا يوجد عملاء مسجّلون بعد."));
                    foreach (var c in list)
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal };
                        row.Children.Add(new TextBlock
                        {
                            Width = 520, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 8),
                            Text = $"{c.Name} ({c.Id})\nأول دخول: {Date(c.First)} — آخر دخول: {Date(c.Last)} — مرات الدخول: {c.Logins} — سيرفراته: {c.Guilds}" + (c.Banned ? "\n⛔ محظور" : ""),
                        });
                        var cc = c;
                        row.Children.Add(Ui.Btn(c.Banned ? "فك الحظر" : "حظر", async (s, e) =>
                        {
                            if (!cc.Banned && !Ui.Confirm($"حظر العميل «{cc.Name}» من استخدام حُفرة؟")) return;
                            try { await _api.SetBanAsync(cc.Id, !cc.Banned); await LoadAsync(); }
                            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
                        }, true));
                        _clients.Children.Add(row);
                    }
                }
                _status.Text = "✅ تم التحديث";
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
            catch (Exception ex) { _status.Text = "❌ " + ex.Message; }
        }

        private async void Notice_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await _api.SendNoticeAsync(_noticeTitle.Text, _noticeText.Text.Trim());
                _status.Text = string.IsNullOrWhiteSpace(_noticeText.Text) ? "✅ أُلغي الإشعار" : "✅ أُرسل الإشعار، يظهر للعملاء عند فتح التطبيق";
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
        }
    }
}
