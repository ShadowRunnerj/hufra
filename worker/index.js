// حُفرة — الوسيط الآمن (Cloudflare Worker)
// يحتفظ بتوكن البوت سراً، ويسمح لمالك السيرفر فقط (بعد تسجيل دخوله بديسكورد) بتنفيذ عمليات محدودة على سيرفره.
// المتغيرات السرية: BOT_TOKEN, CLIENT_SECRET, SESSION_SECRET   |  عادي: CLIENT_ID

const API = "https://discord.com/api/v10";
const SESSION_HOURS = 8;
const enc = new TextEncoder();

const json = (obj, status = 200) =>
  new Response(JSON.stringify(obj), { status, headers: { "content-type": "application/json; charset=utf-8" } });

// ---------- جلسة موقّعة (HMAC) ----------
const b64u = (buf) => btoa(String.fromCharCode(...new Uint8Array(buf))).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
const unb64u = (s) => Uint8Array.from(atob(s.replace(/-/g, "+").replace(/_/g, "/")), (c) => c.charCodeAt(0));
const hmacKey = (secret, usage) => crypto.subtle.importKey("raw", enc.encode(secret), { name: "HMAC", hash: "SHA-256" }, false, [usage]);

export async function signSession(payload, secret) {
  const body = b64u(enc.encode(JSON.stringify(payload)));
  const sig = await crypto.subtle.sign("HMAC", await hmacKey(secret, "sign"), enc.encode(body));
  return body + "." + b64u(sig);
}

export async function verifySession(token, secret) {
  try {
    const [body, sig] = (token || "").split(".");
    if (!body || !sig) return null;
    const ok = await crypto.subtle.verify("HMAC", await hmacKey(secret, "verify"), unb64u(sig), enc.encode(body));
    if (!ok) return null;
    const p = JSON.parse(new TextDecoder().decode(unb64u(body)));
    return p.exp > Math.floor(Date.now() / 1000) ? p : null;
  } catch { return null; }
}

// ---------- تحقق المسارات المسموحة ----------
// يرجّع { ok, guild?, channel? } — channel يعني لازم نتأكد أن القناة تابعة لسيرفر يملكه المستخدم
export function checkRoute(method, path, owned, botId) {
  const own = (g) => owned.includes(g);
  let m;
  if (method === "GET" && path === "users/@me") return { ok: true };
  if ((m = path.match(/^guilds\/(\d+)$/)) && method === "GET") return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/(roles|channels)$/))) {
    if (!own(m[1])) return { ok: false };
    if (method === "GET" || method === "POST") return { ok: true, adminCheck: m[2] === "roles" };
    if (method === "PATCH" && m[2] === "roles") return { ok: true };
    return { ok: false };
  }
  if ((m = path.match(/^guilds\/(\d+)\/roles\/(\d+)$/)) && method === "DELETE") return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/members\/(\d+)$/)) && method === "GET") return { ok: own(m[1]) && m[2] === botId };
  if ((m = path.match(/^channels\/(\d+)$/)) && (method === "DELETE" || method === "PATCH" || method === "GET")) return { ok: true, channel: m[1] };
  if ((m = path.match(/^channels\/(\d+)\/permissions\/(\d+)$/)) && method === "PUT") return { ok: true, channel: m[1] };
  // رسائل (إعلانات Embed) وحذف جماعي للرسائل
  if ((m = path.match(/^channels\/(\d+)\/messages$/)) && method === "POST") return { ok: true, channel: m[1] };
  if ((m = path.match(/^channels\/(\d+)\/messages\/bulk-delete$/)) && method === "POST") return { ok: true, channel: m[1] };
  // رتبة واحدة: تعديل الاسم/اللون/الصلاحيات (مع منع Administrator)
  if ((m = path.match(/^guilds\/(\d+)\/roles\/(\d+)$/)) && method === "PATCH") return { ok: own(m[1]), adminCheck: true };
  // الأعضاء والإشراف
  if ((m = path.match(/^guilds\/(\d+)\/members$/)) && method === "GET") return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/members\/search$/)) && method === "GET") return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/members\/(\d+)$/)) && (method === "DELETE" || method === "PATCH")) return { ok: own(m[1]), memberPatch: method === "PATCH" };
  if ((m = path.match(/^guilds\/(\d+)\/members\/(\d+)\/roles\/(\d+)$/)) && (method === "PUT" || method === "DELETE")) return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/bans$/)) && method === "GET") return { ok: own(m[1]) };
  if ((m = path.match(/^guilds\/(\d+)\/bans\/(\d+)$/)) && (method === "PUT" || method === "DELETE")) return { ok: own(m[1]) };
  return { ok: false };
}

const hasAdmin = (v) => { try { return (BigInt(v ?? "0") & 8n) !== 0n; } catch { return true; } };

const botFetch = (env, path, init = {}) =>
  fetch(API + "/" + path, { ...init, headers: { Authorization: "Bot " + env.BOT_TOKEN, "content-type": "application/json", ...(init.headers || {}) } });

async function botGuildIds(env) {
  const r = await botFetch(env, "users/@me/guilds?limit=200");
  return r.ok ? (await r.json()).map((g) => g.id) : [];
}

async function listOwned(session, env) {
  const inBot = new Set(await botGuildIds(env));
  return session.owned.map(([id, name]) => ({ id, name, botIn: inBot.has(id) }));
}

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    const path = url.pathname.replace(/^\/+/, "");

    // فحص الإعداد: يوضح أي متغير ناقص (بدون كشف قيمه)
    const need = ["CLIENT_ID", "BOT_TOKEN", "CLIENT_SECRET", "SESSION_SECRET"];
    const missing = need.filter((k) => !env[k] || String(env[k]).trim() === "");
    if (path === "" || path === "health") return json({ ok: missing.length === 0, name: "hufra-backend", missing });
    if (missing.length) return json({ error: "missing_config", message: "متغيرات ناقصة في Cloudflare: " + missing.join(", "), missing }, 500);

    try {
      return await handle(req, env, url, path);
    } catch (e) {
      return json({ error: "server_error", message: String((e && e.message) || e) }, 500);
    }
  },
};

async function handle(req, env, url, path) {
  {
    {
    // 1) تسجيل الدخول: يستبدل code بهوية المستخدم ويرجّع جلسة + سيرفراته
    if (path === "auth" && req.method === "POST") {
      const { code, redirect_uri } = await req.json().catch(() => ({}));
      if (!code || !redirect_uri) return json({ error: "bad_request" }, 400);
      const tok = await fetch(API + "/oauth2/token", {
        method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" },
        body: new URLSearchParams({ client_id: env.CLIENT_ID, client_secret: env.CLIENT_SECRET, grant_type: "authorization_code", code, redirect_uri }),
      });
      if (!tok.ok) return json({ error: "oauth_failed" }, 401);
      const { access_token } = await tok.json();
      const h = { Authorization: "Bearer " + access_token };
      const [me, gs] = await Promise.all([fetch(API + "/users/@me", { headers: h }), fetch(API + "/users/@me/guilds", { headers: h })]);
      if (!me.ok || !gs.ok) return json({ error: "discord_failed" }, 502);
      const user = await me.json();
      const owned = (await gs.json()).filter((g) => g.owner).map((g) => [g.id, g.name]);
      if (env.HUFRA_KV) {
        const rec = (await env.HUFRA_KV.get("u:" + user.id, "json")) || { id: user.id, first: Date.now(), logins: 0 };
        if (rec.banned) return json({ error: "banned", message: "هذا الحساب محظور من استخدام حُفرة." }, 403);
        rec.name = user.global_name || user.username; rec.last = Date.now(); rec.logins++; rec.guilds = owned.length;
        await env.HUFRA_KV.put("u:" + user.id, JSON.stringify(rec));
      }
      const session = await signSession({ uid: user.id, owned, exp: Math.floor(Date.now() / 1000) + SESSION_HOURS * 3600 }, env.SESSION_SECRET);
      return json({ session, user: { id: user.id, name: user.global_name || user.username }, clientId: env.CLIENT_ID, guilds: await listOwned({ owned }, env) });
    }

    // ---------- الأدمن (يتحقق منه الخادم فقط) ----------
    if (path === "admin/login" && req.method === "POST") return adminLogin(req, env);
    if (path.startsWith("admin/")) return adminRoute(req, env, path);

    // إشعار عام من الأدمن (بدون جلسة، للقراءة فقط)
    if (path === "notice" && req.method === "GET") {
      const n = env.HUFRA_KV ? await env.HUFRA_KV.get("notice", "json") : null;
      return json({ notice: n });
    }

    // باقي المسارات تحتاج جلسة صالحة
    const auth = req.headers.get("authorization") || "";
    const session = await verifySession(auth.replace(/^Session\s+/i, ""), env.SESSION_SECRET);
    if (!session || !Array.isArray(session.owned)) return json({ error: "session_expired" }, 401);
    const owned = session.owned.map((x) => x[0]);

    // 2) تحديث حالة السيرفرات (هل البوت داخلها؟)
    if (path === "guilds" && req.method === "GET") return json({ clientId: env.CLIENT_ID, guilds: await listOwned(session, env) });

    // 3) وسيط Discord المحدود
    if (path.startsWith("discord/")) {
      const dpath = path.slice("discord/".length) + (url.search || "");
      const cleanPath = path.slice("discord/".length);
      const rule = checkRoute(req.method, cleanPath, owned, env.CLIENT_ID);
      if (!rule.ok) return json({ message: "غير مسموح لهذا الحساب أو لهذا الإجراء." }, 403);

      if (rule.channel) {
        const ch = await botFetch(env, "channels/" + rule.channel);
        if (!ch.ok) return new Response(await ch.text(), { status: ch.status, headers: ch.headers });
        const c = await ch.json();
        if (!owned.includes(c.guild_id)) return json({ message: "هذه القناة ليست في سيرفر تملكه." }, 403);
      }

      let body;
      if (req.method !== "GET" && req.method !== "DELETE") {
        body = await req.text();
        if (rule.memberPatch) {
          // من الإشراف نسمح فقط بالكتم/فك الكتم وتغيير اللقب
          try {
            const b = JSON.parse(body || "{}");
            if (Object.keys(b).some((k) => !["communication_disabled_until", "nick"].includes(k))) return json({ message: "تعديل غير مسموح للعضو." }, 403);
          } catch { return json({ message: "طلب غير صالح." }, 400); }
        }
        if (rule.adminCheck) {
          try {
            const b = JSON.parse(body || "{}");
            const perms = Array.isArray(b) ? [] : [b.permissions];
            if (perms.some(hasAdmin)) return json({ message: "منح صلاحية Administrator مرفوض." }, 403);
          } catch { return json({ message: "طلب غير صالح." }, 400); }
        }
      }
      const headers = {};
      const reason = req.headers.get("x-audit-log-reason");
      if (reason) headers["X-Audit-Log-Reason"] = reason;
      const r = await botFetch(env, dpath, { method: req.method, headers, body });
      return new Response(r.body, { status: r.status, headers: { "content-type": r.headers.get("content-type") || "application/json" } });
    }

    return json({ error: "not_found" }, 404);
    }
  }
}

// ---------- لوحة الأدمن ----------
const ADMIN_HOURS = 2;

async function safeEqual(a, b, env) {
  const k = await hmacKey(env.SESSION_SECRET, "sign");
  const [x, y] = await Promise.all([crypto.subtle.sign("HMAC", k, enc.encode(String(a))), crypto.subtle.sign("HMAC", k, enc.encode(String(b)))]);
  const ax = new Uint8Array(x), by = new Uint8Array(y);
  let d = 0; for (let i = 0; i < ax.length; i++) d |= ax[i] ^ by[i];
  return d === 0;
}

async function adminLogin(req, env) {
  if (!env.ADMIN_CODE) return json({ error: "admin_not_configured", message: "رمز الأدمن غير مضبوط في الخادم (ADMIN_CODE)." }, 503);
  const ip = req.headers.get("cf-connecting-ip") || "x";
  if (env.HUFRA_KV) {
    const tries = Number((await env.HUFRA_KV.get("adm:" + ip)) || 0);
    if (tries >= 5) return json({ error: "locked", message: "محاولات كثيرة. حاول بعد 15 دقيقة." }, 429);
  }
  const { code } = await req.json().catch(() => ({}));
  if (!code || !(await safeEqual(code, env.ADMIN_CODE, env))) {
    if (env.HUFRA_KV) {
      const tries = Number((await env.HUFRA_KV.get("adm:" + ip)) || 0) + 1;
      await env.HUFRA_KV.put("adm:" + ip, String(tries), { expirationTtl: 900 });
    }
    return json({ error: "bad_code", message: "رمز الأدمن غير صحيح." }, 401);
  }
  const token = await signSession({ admin: true, exp: Math.floor(Date.now() / 1000) + ADMIN_HOURS * 3600 }, env.SESSION_SECRET);
  return json({ token, kv: !!env.HUFRA_KV });
}

async function adminRoute(req, env, path) {
  const auth = req.headers.get("authorization") || "";
  const p = await verifySession(auth.replace(/^Session\s+/i, ""), env.SESSION_SECRET);
  if (!p || p.admin !== true) return json({ error: "forbidden" }, 403);
  const kv = env.HUFRA_KV;
  const listUsers = async () => {
    if (!kv) return [];
    const out = []; let cursor;
    do {
      const l = await kv.list({ prefix: "u:", cursor });
      for (const k of l.keys) { const v = await kv.get(k.name, "json"); if (v) out.push(v); }
      cursor = l.list_complete ? undefined : l.cursor;
    } while (cursor);
    return out;
  };

  if (path === "admin/stats" && req.method === "GET") {
    const guilds = await botGuildIds(env);
    const users = await listUsers();
    return json({
      kv: !!kv, botGuilds: guilds.length, botOnline: guilds.length >= 0,
      clients: kv ? users.length : null, banned: kv ? users.filter((u) => u.banned).length : null,
      subscriptions: null, // يُفعَّل مع نظام الاشتراكات
    });
  }
  if (path === "admin/clients" && req.method === "GET") return json({ kv: !!kv, clients: await listUsers() });
  let m;
  if ((m = path.match(/^admin\/clients\/(\d+)\/(ban|unban)$/)) && req.method === "POST") {
    if (!kv) return json({ error: "no_kv", message: "قاعدة البيانات غير مربوطة (HUFRA_KV)." }, 503);
    const rec = await kv.get("u:" + m[1], "json");
    if (!rec) return json({ error: "not_found" }, 404);
    rec.banned = m[2] === "ban";
    await kv.put("u:" + m[1], JSON.stringify(rec));
    return json({ ok: true, client: rec });
  }
  if (path === "admin/notice" && req.method === "POST") {
    if (!kv) return json({ error: "no_kv", message: "قاعدة البيانات غير مربوطة (HUFRA_KV)." }, 503);
    const { title, text } = await req.json().catch(() => ({}));
    if (!text) { await kv.delete("notice"); return json({ ok: true, cleared: true }); }
    await kv.put("notice", JSON.stringify({ id: Date.now(), title: String(title || "إشعار من حُفرة").slice(0, 80), text: String(text).slice(0, 500) }));
    return json({ ok: true });
  }
  return json({ error: "not_found" }, 404);
}
