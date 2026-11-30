using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hufra.Core.Discord;

namespace Hufra.Core.Admin
{
    public record AdminStats(bool Kv, int BotGuilds, int? Clients, int? Banned, int? Subscriptions);
    public record AdminClient(string Id, string Name, long First, long Last, int Logins, int Guilds, bool Banned);

    /// <summary>واجهة لوحة الأدمن. التحقق من الرمز يتم في الخادم فقط؛ التطبيق لا يحتفظ بأي رمز.</summary>
    public sealed class AdminApi
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
        private readonly string _backend;
        private string _token;

        public AdminApi(string backend) { _backend = backend.TrimEnd('/'); }
        public bool LoggedIn => _token != null;

        private async Task<JsonElement> SendAsync(HttpMethod m, string path, object body = null, CancellationToken ct = default)
        {
            using var req = new HttpRequestMessage(m, _backend + "/" + path);
            if (_token != null) req.Headers.TryAddWithoutValidation("Authorization", "Session " + _token);
            if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            HttpResponseMessage resp;
            try { resp = await Http.SendAsync(req, ct); }
            catch (HttpRequestException) { throw new DiscordApiException(0, "تعذّر الوصول إلى خادم حُفرة."); }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new DiscordApiException(0, "انتهت مهلة الاتصال بخادم حُفرة."); }
            string text = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                string detail = "";
                try { detail = JsonDocument.Parse(text).RootElement.GetProperty("message").GetString(); } catch { }
                if (string.IsNullOrEmpty(detail)) detail = resp.StatusCode == System.Net.HttpStatusCode.Forbidden ? "انتهت جلسة الأدمن، أدخل الرمز مرة ثانية." : $"خطأ ({(int)resp.StatusCode}).";
                throw new DiscordApiException((int)resp.StatusCode, detail);
            }
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
            return doc.RootElement.Clone();
        }

        public async Task LoginAsync(string code, CancellationToken ct = default)
        {
            var e = await SendAsync(HttpMethod.Post, "admin/login", new { code }, ct);
            _token = e.GetProperty("token").GetString();
        }

        public async Task<AdminStats> GetStatsAsync(CancellationToken ct = default)
        {
            var e = await SendAsync(HttpMethod.Get, "admin/stats", null, ct);
            int? N(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : (int?)null;
            return new AdminStats(e.GetProperty("kv").GetBoolean(), N("botGuilds") ?? 0, N("clients"), N("banned"), N("subscriptions"));
        }

        public async Task<List<AdminClient>> GetClientsAsync(CancellationToken ct = default)
        {
            var e = await SendAsync(HttpMethod.Get, "admin/clients", null, ct);
            var list = new List<AdminClient>();
            foreach (var c in e.GetProperty("clients").EnumerateArray())
            {
                long L(string k) => c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
                list.Add(new AdminClient(c.GetProperty("id").GetString(), c.TryGetProperty("name", out var n) ? n.GetString() : "?",
                    L("first"), L("last"), (int)L("logins"), (int)L("guilds"),
                    c.TryGetProperty("banned", out var b) && b.ValueKind == JsonValueKind.True));
            }
            return list.OrderByDescending(x => x.Last).ToList();
        }

        public Task SetBanAsync(string userId, bool ban, CancellationToken ct = default) =>
            SendAsync(HttpMethod.Post, $"admin/clients/{userId}/{(ban ? "ban" : "unban")}", new { }, ct);

        public Task SendNoticeAsync(string title, string text, CancellationToken ct = default) =>
            SendAsync(HttpMethod.Post, "admin/notice", new { title, text }, ct);

        /// <summary>إشعار عام للعملاء (يقرأه التطبيق بدون جلسة)</summary>
        public static async Task<(long Id, string Title, string Text)?> GetNoticeAsync(string backend, CancellationToken ct = default)
        {
            try
            {
                using var r = await Http.GetAsync(backend.TrimEnd('/') + "/notice", ct);
                if (!r.IsSuccessStatusCode) return null;
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("notice", out var n) || n.ValueKind != JsonValueKind.Object) return null;
                return (n.GetProperty("id").GetInt64(), n.GetProperty("title").GetString(), n.GetProperty("text").GetString());
            }
            catch { return null; }
        }
    }
}
