using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Hufra.Core.Discord;
using Hufra.Core.Settings;

namespace Hufra.App.Views
{
    /// <summary>«سيرفراتي»: كل سيرفر تملكه، حالة البوت فيه، وإدارته. يستخدم نفس جلسة صفحة بوت الديسكورد.</summary>
    public class MyServersView : UserControl
    {
        private static string _session, _clientId;
        private readonly TextBlock _status = Ui.Label("", 12);
        private readonly StackPanel _list = new StackPanel();
        private readonly ContentControl _panel = new ContentControl();
        private readonly Button _login;

        public MyServersView()
        {
            FlowDirection = FlowDirection.RightToLeft;
            var root = new StackPanel();
            root.Children.Add(Ui.Label("🏠 سيرفراتي", 20, true));
            root.Children.Add(Ui.Label("السيرفرات اللي تملكها في Discord. اختر سيرفر لإدارته، أو أضف البوت له.", 12));

            var bar = new WrapPanel();
            _login = Ui.Btn("🔑 تسجيل الدخول بديسكورد", async (s, e) => await ConnectAsync(true));
            bar.Children.Add(_login);
            bar.Children.Add(Ui.Btn("🔄 تحديث القائمة", async (s, e) => await ConnectAsync(false), true));
            bar.Children.Add(Ui.Btn("➕ إنشاء سيرفر جديد في Discord", (s, e) => Open("https://discord.com/channels/@me"), true));
            root.Children.Add(bar);
            root.Children.Add(_status);
            root.Children.Add(_list);
            root.Children.Add(_panel);

            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
            Loaded += async (s, e) =>
            {
                if (_session == null) _session = AppSettingsStore.GetDiscordBotToken();
                if (!string.IsNullOrEmpty(_session)) await ConnectAsync(false);
                else _status.Text = "سجّل دخولك بديسكورد لعرض سيرفراتك.";
            };
        }

        private static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        private async System.Threading.Tasks.Task ConnectAsync(bool fresh)
        {
            string backend = DiscordLogin.BackendUrl();
            if (backend == null) { _status.Text = "⚠️ خادم حُفرة غير مضبوط (backend.txt)."; return; }
            _login.IsEnabled = false;
            try
            {
                LoginResult res = null;
                if (!fresh && !string.IsNullOrEmpty(_session))
                {
                    _status.Text = "⏳ جاري جلب سيرفراتك...";
                    try { res = await DiscordLogin.RefreshAsync(backend, _session); } catch (DiscordApiException) { res = null; }
                }
                if (res == null)
                {
                    _status.Text = "⏳ افتح المتصفح ووافق على تسجيل الدخول بديسكورد...";
                    res = await DiscordLogin.LoginAsync(backend, DiscordLogin.ClientIdFallback);
                }
                _session = res.Session; _clientId = res.ClientId;
                AppSettingsStore.SetDiscordBotToken(_session); // جلسة المستخدم (مشفّرة)، وليست توكن بوت
                Render(res);
                _status.Text = res.Guilds.Count == 0 ? $"أهلاً {res.UserName}، ما لقيت سيرفر تملكه." : $"أهلاً {res.UserName} — لقيت {res.Guilds.Count} سيرفر.";
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
            catch (Exception ex) { _status.Text = "❌ تعذّر الاتصال: " + ex.Message; }
            finally { _login.IsEnabled = true; }
        }

        private void Render(LoginResult res)
        {
            _list.Children.Clear();
            string current = AppSettingsStore.GetDiscordGuildId();
            foreach (var g in res.Guilds)
            {
                var row = new StackPanel();
                row.Children.Add(Ui.Label((g.Id == current ? "⭐ " : "") + g.Name, 15, true));
                row.Children.Add(Ui.Label(g.BotIn ? "🟢 بوت حُفرة داخل السيرفر" : "⚪ البوت غير مضاف", 12));
                var btns = new WrapPanel();
                var gg = g;
                if (g.BotIn)
                {
                    btns.Children.Add(Ui.Btn("⚙ إدارة", async (s, e) => await OpenManager(gg)));
                    btns.Children.Add(Ui.Btn("اعتماده في الشات", (s, e) =>
                    {
                        AppSettingsStore.SetDiscordGuildId(gg.Id);
                        _status.Text = $"✅ «{gg.Name}» هو السيرفر الحالي في شات «بوت الديسكورد».";
                        Render(res);
                    }, true));
                }
                else
                {
                    btns.Children.Add(Ui.Btn("➕ إضافة البوت", async (s, e) => await AddBot(res, gg)));
                }
                btns.Children.Add(Ui.Btn("فصل السيرفر", (s, e) =>
                {
                    if (AppSettingsStore.GetDiscordGuildId() == gg.Id) AppSettingsStore.SetDiscordGuildId(null);
                    _panel.Content = null;
                    _status.Text = $"تم فصل «{gg.Name}» من التطبيق (ما انحذف شيء من السيرفر).";
                    Render(res);
                }, true));
                row.Children.Add(btns);
                _list.Children.Add(Ui.Card(row));
            }
        }

        private async System.Threading.Tasks.Task AddBot(LoginResult res, OwnedGuild g)
        {
            string backend = DiscordLogin.BackendUrl();
            Open(DiscordLogin.InviteUrl(res.ClientId ?? _clientId, g.Id));
            _status.Text = $"➕ أضف البوت لسيرفر «{g.Name}» من الصفحة اللي انفتحت… أنتظرك.";
            for (int i = 0; i < 60; i++)
            {
                await System.Threading.Tasks.Task.Delay(3000);
                try
                {
                    var r = await DiscordLogin.RefreshAsync(backend, _session);
                    if (r.Guilds.Any(x => x.Id == g.Id && x.BotIn)) { Render(r); _status.Text = "✅ انضاف البوت."; return; }
                }
                catch (DiscordApiException) { }
            }
            _status.Text = "⚠️ ما انضاف البوت. جرّب مرة ثانية.";
        }

        private async System.Threading.Tasks.Task OpenManager(OwnedGuild g)
        {
            string backend = DiscordLogin.BackendUrl();
            try
            {
                var api = new DiscordApi(backend, _session);
                await api.GetGuildNameAsync(g.Id); // يتأكد أن البوت يشوف السيرفر
                _panel.Content = new ServerManagerPanel(api, g.Id, g.Name);
                _status.Text = "";
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
        }
    }
}
