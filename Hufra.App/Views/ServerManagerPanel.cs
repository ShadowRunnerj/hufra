using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Hufra.Core.Discord;

namespace Hufra.App.Views
{
    /// <summary>لوحة إدارة سيرفر واحد: رومات، رتب، إشراف، إعلانات. كل زر ينفّذ عبر Discord API الحقيقي.</summary>
    public class ServerManagerPanel : UserControl
    {
        private readonly DiscordApi _api;
        private readonly string _gid;
        private readonly TextBlock _status = Ui.Label("", 12);

        private List<ChannelInfo> _channels = new();
        private List<RoleInfo> _roles = new();
        private List<MemberInfo> _members = new();

        private readonly ListBox _chList = new ListBox { MinHeight = 220, MaxHeight = 360 };
        private readonly ListBox _roleList = new ListBox { MinHeight = 220, MaxHeight = 360 };
        private readonly ListBox _memList = new ListBox { MinHeight = 200, MaxHeight = 320 };
        private readonly TextBox _search = new TextBox { Width = 220, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(6, 4, 6, 4) };
        private readonly ComboBox _roleCombo = new ComboBox { Width = 200, Margin = new Thickness(0, 0, 8, 8) };

        private readonly ComboBox _annChannel = new ComboBox { Margin = new Thickness(0, 0, 0, 8) };
        private readonly TextBox _annTitle = new TextBox { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6, 4, 6, 4) };
        private readonly TextBox _annText = new TextBox { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6, 4, 6, 4), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90 };
        private readonly TextBox _annImage = new TextBox { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6, 4, 6, 4) };
        private readonly TextBox _annColor = new TextBox { Text = "#8A4E28", Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(6, 4, 6, 4) };
        private readonly CheckBox _annEveryone = new CheckBox { Content = "منشن @everyone", Margin = new Thickness(0, 0, 0, 8) };

        public ServerManagerPanel(DiscordApi api, string guildId, string guildName)
        {
            _api = api; _gid = guildId;
            FlowDirection = FlowDirection.RightToLeft;

            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = "الرومات", Content = Wrap(BuildChannels()) });
            tabs.Items.Add(new TabItem { Header = "الرتب", Content = Wrap(BuildRoles()) });
            tabs.Items.Add(new TabItem { Header = "الإشراف والأعضاء", Content = Wrap(BuildModeration()) });
            tabs.Items.Add(new TabItem { Header = "الإعلانات", Content = Wrap(BuildAnnouncements()) });

            var root = new StackPanel();
            root.Children.Add(Ui.Label("إدارة: " + guildName, 18, true));
            root.Children.Add(_status);
            root.Children.Add(tabs);
            Content = root;
            Loaded += async (s, e) => await ReloadAsync();
        }

        private static UIElement Wrap(UIElement e) => new Border { Padding = new Thickness(12), Child = e };

        private async System.Threading.Tasks.Task Run(string busy, Func<System.Threading.Tasks.Task> work, string done)
        {
            _status.Text = "⏳ " + busy;
            try { await work(); _status.Text = "✅ " + done; }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
            catch (Exception ex) { _status.Text = "❌ " + ex.Message; }
        }

        private async System.Threading.Tasks.Task ReloadAsync()
        {
            try
            {
                _channels = (await _api.GetChannelsAsync(_gid)).OrderBy(c => c.Position).ToList();
                _roles = (await _api.GetRolesAsync(_gid)).OrderByDescending(r => r.Position).ToList();
                RefreshLists();
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
            catch (Exception ex) { _status.Text = "❌ " + ex.Message; }
        }

        private static string Icon(int t) => t switch { 0 => "💬", 2 => "🔊", 4 => "📁", 5 => "📢", 13 => "🎙", 15 => "🗂", _ => "•" };

        private void RefreshLists()
        {
            _chList.Items.Clear();
            foreach (var c in _channels) _chList.Items.Add($"{Icon(c.Type)} {c.Name}" + (c.Type == 4 ? "  (فئة)" : ""));
            _roleList.Items.Clear();
            foreach (var r in _roles) _roleList.Items.Add(r.Name + (r.Managed ? "  (رتبة بوت/تكامل)" : ""));
            _roleCombo.Items.Clear();
            foreach (var r in _roles.Where(r => r.Id != _gid && !r.Managed)) _roleCombo.Items.Add(r.Name);
            if (_roleCombo.Items.Count > 0) _roleCombo.SelectedIndex = 0;
            _annChannel.Items.Clear();
            foreach (var c in _channels.Where(c => c.Type == 0 || c.Type == 5)) _annChannel.Items.Add(c.Name);
            if (_annChannel.Items.Count > 0) _annChannel.SelectedIndex = 0;
        }

        // ---------- الرومات ----------
        private UIElement BuildChannels()
        {
            var p = new StackPanel();
            var bar = new WrapPanel();
            bar.Children.Add(Ui.Btn("➕ روم كتابي", async (s, e) => await CreateChannel(0)));
            bar.Children.Add(Ui.Btn("➕ روم صوتي", async (s, e) => await CreateChannel(2)));
            bar.Children.Add(Ui.Btn("➕ فئة", async (s, e) => await CreateChannel(4)));
            bar.Children.Add(Ui.Btn("✏ تغيير الاسم", async (s, e) => await RenameChannel(), true));
            bar.Children.Add(Ui.Btn("📁 نقل لفئة", async (s, e) => await MoveChannel(), true));
            bar.Children.Add(Ui.Btn("🗑 حذف", async (s, e) => await DeleteChannel(), true));
            bar.Children.Add(Ui.Btn("🔄 تحديث", async (s, e) => await ReloadAsync(), true));
            p.Children.Add(bar);
            p.Children.Add(_chList);
            p.Children.Add(Ui.Label("لتعديل الصلاحيات أو بناء هيكل كامل استخدم الشات («بوت الديسكورد»): يعرض لك الخطة قبل التنفيذ.", 11));
            return p;
        }

        private ChannelInfo SelCh() => _chList.SelectedIndex >= 0 && _chList.SelectedIndex < _channels.Count ? _channels[_chList.SelectedIndex] : null;

        private async System.Threading.Tasks.Task CreateChannel(int type)
        {
            string name = Ui.Ask(Window.GetWindow(this), "اسم جديد", type == 4 ? "اسم الفئة:" : type == 2 ? "اسم الروم الصوتي:" : "اسم الروم الكتابي (بدون مسافات):");
            if (string.IsNullOrWhiteSpace(name)) return;
            string parent = null;
            var sel = SelCh();
            if (type != 4 && sel != null && sel.Type == 4) parent = sel.Id; // لو محدد فئة، ينشأ داخلها
            await Run("جاري الإنشاء...", () => _api.CreateChannelAsync(_gid, name.Trim(), type, parent, null, null, 0), "تم إنشاء «" + name.Trim() + "»");
            await ReloadAsync();
        }

        private async System.Threading.Tasks.Task RenameChannel()
        {
            var c = SelCh(); if (c == null) { _status.Text = "اختر روم أو فئة أولاً."; return; }
            string name = Ui.Ask(Window.GetWindow(this), "تغيير الاسم", "الاسم الجديد:", c.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            await Run("جاري التعديل...", () => _api.RenameChannelAsync(c.Id, name.Trim()), "تم تغيير الاسم");
            await ReloadAsync();
        }

        private async System.Threading.Tasks.Task MoveChannel()
        {
            var c = SelCh(); if (c == null || c.Type == 4) { _status.Text = "اختر روم (مو فئة) أولاً."; return; }
            var cats = _channels.Where(x => x.Type == 4).ToList();
            if (cats.Count == 0) { _status.Text = "ما فيه فئات."; return; }
            string pick = Ui.Ask(Window.GetWindow(this), "نقل لفئة", "اكتب رقم الفئة:\n" + string.Join("\n", cats.Select((x, i) => $"{i + 1}) {x.Name}")), "1");
            if (!int.TryParse(pick, out int n) || n < 1 || n > cats.Count) return;
            await Run("جاري النقل...", () => _api.MoveChannelAsync(c.Id, cats[n - 1].Id), "تم النقل");
            await ReloadAsync();
        }

        private async System.Threading.Tasks.Task DeleteChannel()
        {
            var c = SelCh(); if (c == null) { _status.Text = "اختر روم أو فئة أولاً."; return; }
            if (!Ui.Confirm($"حذف «{c.Name}» نهائياً؟ لا يمكن التراجع.")) return;
            await Run("جاري الحذف...", () => _api.DeleteChannelAsync(c.Id), "تم الحذف");
            await ReloadAsync();
        }

        // ---------- الرتب ----------
        private UIElement BuildRoles()
        {
            var p = new StackPanel();
            var bar = new WrapPanel();
            bar.Children.Add(Ui.Btn("➕ رتبة جديدة", async (s, e) => await CreateRole()));
            bar.Children.Add(Ui.Btn("✏ الاسم", async (s, e) => await EditRole(true), true));
            bar.Children.Add(Ui.Btn("🎨 اللون", async (s, e) => await EditRole(false), true));
            bar.Children.Add(Ui.Btn("🗑 حذف", async (s, e) => await DeleteRole(), true));
            bar.Children.Add(Ui.Btn("🔄 تحديث", async (s, e) => await ReloadAsync(), true));
            p.Children.Add(bar);
            p.Children.Add(_roleList);
            p.Children.Add(Ui.Label("منح صلاحية Administrator مرفوض دائماً. الرتبة التلقائية للأعضاء الجدد تحتاج البوت المستضاف (قريباً).", 11));
            return p;
        }

        private RoleInfo SelRole() => _roleList.SelectedIndex >= 0 && _roleList.SelectedIndex < _roles.Count ? _roles[_roleList.SelectedIndex] : null;

        private async System.Threading.Tasks.Task CreateRole()
        {
            string name = Ui.Ask(Window.GetWindow(this), "رتبة جديدة", "اسم الرتبة:");
            if (string.IsNullOrWhiteSpace(name)) return;
            string color = Ui.Ask(Window.GetWindow(this), "لون الرتبة", "اللون بصيغة hex (مثال #8A4E28)، أو اتركه فارغاً:", "#8A4E28");
            await Run("جاري الإنشاء...", () => _api.CreateRoleAsync(_gid, name.Trim(), Ui.ParseColor(color), 0UL, false, false), "تم إنشاء الرتبة «" + name.Trim() + "»");
            await ReloadAsync();
        }

        private async System.Threading.Tasks.Task EditRole(bool nameOnly)
        {
            var r = SelRole(); if (r == null || r.Id == _gid || r.Managed) { _status.Text = "اختر رتبة عادية أولاً."; return; }
            if (nameOnly)
            {
                string name = Ui.Ask(Window.GetWindow(this), "تغيير اسم الرتبة", "الاسم الجديد:", r.Name);
                if (string.IsNullOrWhiteSpace(name)) return;
                await Run("جاري التعديل...", () => _api.UpdateRoleAsync(_gid, r.Id, name.Trim(), null, null), "تم تغيير الاسم");
            }
            else
            {
                string color = Ui.Ask(Window.GetWindow(this), "لون الرتبة", "اللون بصيغة hex (مثال #8A4E28):", "#8A4E28");
                if (string.IsNullOrWhiteSpace(color)) return;
                await Run("جاري التعديل...", () => _api.UpdateRoleAsync(_gid, r.Id, null, Ui.ParseColor(color), null), "تم تغيير اللون");
            }
            await ReloadAsync();
        }

        private async System.Threading.Tasks.Task DeleteRole()
        {
            var r = SelRole(); if (r == null || r.Id == _gid || r.Managed) { _status.Text = "اختر رتبة عادية أولاً."; return; }
            if (!Ui.Confirm($"حذف الرتبة «{r.Name}» نهائياً؟")) return;
            await Run("جاري الحذف...", () => _api.DeleteRoleAsync(_gid, r.Id), "تم حذف الرتبة");
            await ReloadAsync();
        }

        // ---------- الإشراف ----------
        private UIElement BuildModeration()
        {
            var p = new StackPanel();
            var s1 = new WrapPanel();
            s1.Children.Add(_search);
            s1.Children.Add(Ui.Btn("🔍 بحث / عرض الأعضاء", async (s, e) => await LoadMembers()));
            p.Children.Add(s1);
            p.Children.Add(_memList);

            var s2 = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            s2.Children.Add(Ui.Btn("⛔ حظر", async (s, e) => await MemberAction("ban"), true));
            s2.Children.Add(Ui.Btn("👢 طرد", async (s, e) => await MemberAction("kick"), true));
            s2.Children.Add(Ui.Btn("🔇 كتم", async (s, e) => await MemberAction("mute"), true));
            s2.Children.Add(Ui.Btn("🔊 فك الكتم", async (s, e) => await MemberAction("unmute"), true));
            p.Children.Add(s2);

            var s3 = new WrapPanel();
            s3.Children.Add(_roleCombo);
            s3.Children.Add(Ui.Btn("➕ إعطاء الرتبة", async (s, e) => await MemberAction("addrole"), true));
            s3.Children.Add(Ui.Btn("➖ سحب الرتبة", async (s, e) => await MemberAction("rmrole"), true));
            p.Children.Add(s3);

            var s4 = new WrapPanel();
            s4.Children.Add(Ui.Btn("📜 عرض المحظورين / فك حظر", async (s, e) => await Bans(), true));
            p.Children.Add(s4);
            p.Children.Add(Ui.Label("ملاحظة: البحث يعرض أول 100 عضو أو نتائج الاسم. التحذيرات وسجل العقوبات الدائم يحتاجان البوت المستضاف (قريباً).", 11));
            return p;
        }

        private async System.Threading.Tasks.Task LoadMembers()
        {
            await Run("جاري جلب الأعضاء...", async () =>
            {
                _members = await _api.SearchMembersAsync(_gid, _search.Text);
                _memList.Items.Clear();
                foreach (var m in _members) _memList.Items.Add((m.IsBot ? "🤖 " : "👤 ") + m.Display + "  (@" + m.Username + ")");
            }, "تم");
            if (_members.Count == 0) _status.Text = "ما لقيت أعضاء. (إن كان العدد صفر دائماً فعّل Server Members Intent لتطبيق البوت من بوابة مطوري Discord.)";
        }

        private async System.Threading.Tasks.Task MemberAction(string act)
        {
            int i = _memList.SelectedIndex;
            if (i < 0 || i >= _members.Count) { _status.Text = "اختر عضواً أولاً."; return; }
            var m = _members[i];
            switch (act)
            {
                case "ban":
                    if (!Ui.Confirm($"حظر «{m.Display}»؟")) return;
                    await Run("جاري الحظر...", () => _api.BanMemberAsync(_gid, m.Id, null), "تم حظر " + m.Display); break;
                case "kick":
                    if (!Ui.Confirm($"طرد «{m.Display}»؟")) return;
                    await Run("جاري الطرد...", () => _api.KickMemberAsync(_gid, m.Id, null), "تم طرد " + m.Display); break;
                case "mute":
                {
                    string mins = Ui.Ask(Window.GetWindow(this), "كتم", "مدة الكتم بالدقائق (أقصى 40320):", "10");
                    if (!int.TryParse(mins, out int n) || n <= 0) return;
                    await Run("جاري الكتم...", () => _api.TimeoutMemberAsync(_gid, m.Id, n, null), $"تم كتم {m.Display} لمدة {n} دقيقة"); break;
                }
                case "unmute":
                    await Run("جاري فك الكتم...", () => _api.TimeoutMemberAsync(_gid, m.Id, 0, null), "تم فك الكتم"); break;
                case "addrole":
                case "rmrole":
                {
                    string rn = _roleCombo.SelectedItem as string;
                    var role = _roles.FirstOrDefault(r => r.Name == rn);
                    if (role == null) { _status.Text = "اختر رتبة."; return; }
                    if (act == "addrole") await Run("جاري الإعطاء...", () => _api.AddRoleToMemberAsync(_gid, m.Id, role.Id), $"أُعطيت «{role.Name}» لـ {m.Display}");
                    else await Run("جاري السحب...", () => _api.RemoveRoleFromMemberAsync(_gid, m.Id, role.Id), $"سُحبت «{role.Name}» من {m.Display}");
                    break;
                }
            }
        }

        private async System.Threading.Tasks.Task Bans()
        {
            try
            {
                var bans = await _api.GetBansAsync(_gid);
                if (bans.Count == 0) { _status.Text = "ما فيه محظورين."; return; }
                string pick = Ui.Ask(Window.GetWindow(this), "المحظورون", "اكتب رقم العضو لفك حظره:\n" + string.Join("\n", bans.Select((b, i) => $"{i + 1}) {b.Name}")), "1");
                if (!int.TryParse(pick, out int n) || n < 1 || n > bans.Count) return;
                await Run("جاري فك الحظر...", () => _api.UnbanMemberAsync(_gid, bans[n - 1].Id), "تم فك حظر " + bans[n - 1].Name);
            }
            catch (DiscordApiException ex) { _status.Text = "❌ " + ex.Message; }
        }

        // ---------- الإعلانات ----------
        private UIElement BuildAnnouncements()
        {
            var p = new StackPanel();
            p.Children.Add(Ui.Label("الروم"));
            p.Children.Add(_annChannel);
            p.Children.Add(Ui.Label("العنوان"));
            p.Children.Add(_annTitle);
            p.Children.Add(Ui.Label("الوصف"));
            p.Children.Add(_annText);
            p.Children.Add(Ui.Label("رابط صورة (اختياري)"));
            p.Children.Add(_annImage);
            p.Children.Add(Ui.Label("لون الإطار (hex)"));
            p.Children.Add(_annColor);
            p.Children.Add(_annEveryone);
            p.Children.Add(Ui.Btn("📢 إرسال الإعلان الآن", async (s, e) => await SendAnnouncement()));
            p.Children.Add(Ui.Label("جدولة الإعلانات تحتاج البوت المستضاف (قريباً).", 11));
            return p;
        }

        private async System.Threading.Tasks.Task SendAnnouncement()
        {
            string chName = _annChannel.SelectedItem as string;
            var ch = _channels.FirstOrDefault(c => c.Name == chName && (c.Type == 0 || c.Type == 5));
            if (ch == null) { _status.Text = "اختر الروم."; return; }
            if (string.IsNullOrWhiteSpace(_annTitle.Text) && string.IsNullOrWhiteSpace(_annText.Text)) { _status.Text = "اكتب عنواناً أو وصفاً."; return; }
            if (_annEveryone.IsChecked == true && !Ui.Confirm("سيُنبَّه كل أعضاء السيرفر (@everyone). متأكد؟")) return;
            await Run("جاري الإرسال...", () => _api.SendEmbedAsync(ch.Id, _annTitle.Text, _annText.Text, _annImage.Text,
                Ui.ParseColor(_annColor.Text), _annEveryone.IsChecked == true), "أُرسل الإعلان في «" + ch.Name + "»");
        }
    }
}
