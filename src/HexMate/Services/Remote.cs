using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Net.Security;
using System.Security.Cryptography;

namespace HexMate.Services;

public sealed record LiveFrame(string Mode, int Map, double Seconds, int Hero, int? Gold, int? Level, int[] Items, bool Complete, bool Dead, int[]? Augments);

// Narrow read-only client for the documented local endpoint. The CA is scoped to this
// client only. Nothing is installed in the OS trust store. No user names are persisted.
public sealed class LiveClient : IDisposable
{
    private readonly HttpClient http;
    private readonly X509Certificate2 authority;
    public LiveClient()
    {
        using var pem = new StreamReader(Catalog.Resource("riotgames.pem"));
        authority = X509Certificate2.CreateFromPem(pem.ReadToEnd());
        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false };
        handler.ServerCertificateCustomValidationCallback = (_, cert, _, errors) =>
        {
            if (cert == null || (errors & (SslPolicyErrors.RemoteCertificateNotAvailable | SslPolicyErrors.RemoteCertificateNameMismatch)) != 0) return false;
            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(authority);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.DisableCertificateDownloads = true;
            chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
            return chain.Build(cert);
        };
        http = new HttpClient(handler)
        {
            BaseAddress = new("https://127.0.0.1:2999/liveclientdata/"),
            Timeout = TimeSpan.FromSeconds(1.6),
            MaxResponseContentBufferSize = 3_000_000
        };
    }
    public void Dispose() { http.Dispose(); authority.Dispose(); }
    public async Task<LiveFrame?> Read(Catalog c, CancellationToken ct)
    {
        var bytes = await http.GetByteArrayAsync("allgamedata", ct);
        return Parse(bytes, c);
    }
    private static string Value(JsonElement el, string name) => el.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    private static double? Number(JsonElement el, string name) => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var x) ? x : null;
    public static LiveFrame? Parse(byte[] data, Catalog c)
    {
        using var doc = JsonDocument.Parse(data);
        var r = doc.RootElement;
        if (!r.TryGetProperty("activePlayer", out var me) || !r.TryGetProperty("allPlayers", out var players) || !r.TryGetProperty("gameData", out var game)) return null;
        var mode = Value(game, "gameMode").ToUpperInvariant();
        // KIWI_JADE uses a different pool. Never assume generic ARAM has these cards.
        if (mode != "KIWI") return null;
        string[] identity = ["riotId", "summonerName", "riotIdGameName"];
        JsonElement self = default;
        foreach (var key in identity)
        {
            string text = Value(me, key);
            if (text.Length == 0) continue;
            var matches = players.EnumerateArray().Where(p => Value(p, key) == text).ToArray();
            if (matches.Length == 1) { self = matches[0]; break; }
        }
        if (self.ValueKind != JsonValueKind.Object) return null;
        string raw = Value(self, "rawChampionName").Split('_').Last();
        string name = Value(self, "championName");
        var hero = c.Heroes.FirstOrDefault(h => h.Code.Equals(raw, StringComparison.OrdinalIgnoreCase) || h.Name == name || h.Title == name || h.Code == name);
        if (hero == null) return null;
        var items = new List<int>();
        bool complete = self.TryGetProperty("items", out var bag) && bag.ValueKind == JsonValueKind.Array;
        if (complete) foreach (var row in bag.EnumerateArray())
        {
            int id = (int)(Number(row, "itemID") ?? 0);
            if (Number(row, "slot") is >= 6 || id == 0) continue;
            if (id == 223084) id = 3084;
            if (!c.I.ContainsKey(id)) { complete = false; break; }
            items.Add(id);
        }
        int[]? owned = null;
        if (self.TryGetProperty("augments", out var a) && a.ValueKind == JsonValueKind.Array)
        {
            var values = a.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Number ? v.GetInt32() :
                v.ValueKind == JsonValueKind.Object ? (int)(Number(v, "id") ?? 0) : 0).ToArray();
            if (values.Length > 0 && values.All(c.A.ContainsKey) && values.Distinct().Count() == values.Length) owned = values;
        }
        return new(mode, (int)(Number(game, "mapNumber") ?? 0), Number(game, "gameTime") ?? 0, hero.Id, (int?)Number(me, "currentGold"),
            (int?)Number(me, "level"), items.ToArray(), complete && items.Count <= 6, self.TryGetProperty("isDead", out var dead) && dead.ValueKind == JsonValueKind.True, owned);
    }
}

public static class Remote
{
    public static Uri Endpoint(string input)
    {
        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo + url.Query + url.Fragment)) throw new ArgumentException("请填写不含密钥的 HTTPS 接口地址。");
        string path = url.AbsoluteUri.TrimEnd('/');
        return new Uri(path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) ? path : path + "/chat/completions");
    }
    public static string Context(Match m, Augment a, Catalog c)
    {
        return JsonSerializer.Serialize(new
        {
            模式 = "海克斯大乱斗",
            资料版本 = c.Patch,
            英雄 = c.H.GetValueOrDefault(m.Hero)?.Name,
            已选 = m.Owned.Select(i => c.A[i].Name),
            背包 = m.Bag.Select(i => c.I[i].Name),
            金币 = m.Gold,
            关注项 = a.Name,
            效果 = a.Desc,
            装备条件 = a.Requirements.Select(g => g.Select(i => c.I[i].Name))
        }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
    public static async Task<string> Explain(Options o, string context, CancellationToken ct)
    {
        var endpoint = Endpoint(o.Api);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(35), MaxResponseContentBufferSize = 1_000_000 };
        string token = o.GetKey();
        if (token.Length > 0) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var body = new
        {
            model = o.Model.Trim(),
            max_tokens = 850,
            messages = new[]{
            new{role="system",content="你是大乱斗构筑资料助手。仅用给定信息解释本地资料的机制条件、两种可选思路和取舍。不编造概率、胜率、已验证结果或游戏隐藏信息。无把握时明确说明。用简短中文纯文本回答，不做刷新建议。"},
            new{role="user",content=context}
        }
        };
        using var response = await http.PostAsJsonAsync(endpoint, body, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"模型服务返回 HTTP {(int)response.StatusCode}");
        using var parsed = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        string content = parsed.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        return content.Length > 0 ? content.Replace(token.Length > 0 ? token : "\0", "[已隐藏]") : "模型没有返回文字。";
    }
}
