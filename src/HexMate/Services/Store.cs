using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace HexMate.Services;

public sealed class Options
{
    public bool SaveMatches { get; set; } = true;
    public bool Remember { get; set; } = true;
    public int Zoom { get; set; } = 100;
    public int Opacity { get; set; } = 95;
    public bool Compact { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public string Hotkey { get; set; } = "F8";
    public bool EnableShortcut { get; set; } = true;
    public bool EnableLive { get; set; }
    public bool ShowOnDeath { get; set; }
    public bool AlwaysRoute { get; set; }
    public bool ShowOnShop { get; set; }
    public bool WatchCards { get; set; }
    public int Display { get; set; }
    public string Api { get; set; } = "";
    public string Model { get; set; } = "";
    public string ProtectedKey { get; set; } = "";
    public double CardRow { get; set; } = .33;
    public double WidthRatio { get; set; } = .2;
    public string LastVersion { get; set; } = "";

    public void SaveKey(string secret) => ProtectedKey = secret.Length == 0 ? "" :
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.CurrentUser));
    public string GetKey() => ProtectedKey.Length == 0 ? "" : Encoding.UTF8.GetString(
        ProtectedData.Unprotect(Convert.FromBase64String(ProtectedKey), null, DataProtectionScope.CurrentUser));
}

public sealed record History(long Id, string Created, Match Value);
public sealed record Fix(string Time, string Patch, string Was, string Now, string Fingerprint = "");
public sealed record LinkSnapshot(string Patch, string Mode, Link[] Links);

public sealed class Store : IDisposable
{
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HexMate");
    private readonly SqliteConnection db;
    public string Folder { get; }
    public bool Volatile { get; private set; }
    public Store(string folder)
    {
        Folder = folder;
        try
        {
            Directory.CreateDirectory(folder);
            db = Open(Path.Combine(folder, "player.sqlite"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            Volatile = true;
            db = Open(":memory:");
        }
    }
    private static SqliteConnection Open(string file)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false, DefaultTimeout = 2 }.ToString());
        try
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY,value TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY AUTOINCREMENT,created TEXT NOT NULL,data TEXT NOT NULL);
                """;
            cmd.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }
    public void Dispose() => db.Dispose();
    public T Get<T>(string key, T fallback)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key=$k";
        cmd.Parameters.AddWithValue("$k", key);
        if (cmd.ExecuteScalar() is not string data) return fallback;
        try { return JsonSerializer.Deserialize<T>(data, Catalog.Json) ?? fallback; }
        catch (JsonException) { return fallback; }
    }
    public void Put<T>(string key, T value, SqliteTransaction? transaction = null)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "INSERT INTO settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=excluded.value";
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", JsonSerializer.Serialize(value, Catalog.Json));
        cmd.ExecuteNonQuery();
    }
    public void Publish(Catalog c, Link[] next)
    {
        var original = c.Links;
        using var trx = db.BeginTransaction();
        try
        {
            c.SetLinks(next);
            Put("previous." + c.Patch, original, trx);
            Put("links." + c.Patch, next, trx);
            trx.Commit();
        }
        catch
        {
            c.SetLinks(original);
            throw;
        }
    }
    public void Archive(Match m)
    {
        if (m.Demo || m.Hero == 0) return;
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO history(created,data) VALUES ($time,$info);
            DELETE FROM history WHERE id NOT IN(SELECT id FROM history ORDER BY id DESC LIMIT 100);
            """;
        cmd.Parameters.AddWithValue("$time", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        cmd.Parameters.AddWithValue("$info", JsonSerializer.Serialize(m, Catalog.Json));
        cmd.ExecuteNonQuery();
    }
    public List<History> History()
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,created,data FROM history ORDER BY id DESC LIMIT 100";
        using var reader = cmd.ExecuteReader();
        var rows = new List<History>();
        while (reader.Read())
        {
            try { rows.Add(new(reader.GetInt64(0), reader.GetString(1), JsonSerializer.Deserialize<Match>(reader.GetString(2), Catalog.Json)!)); }
            catch (JsonException) { }
        }
        return rows;
    }
    public void Delete(long id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM history WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id); cmd.ExecuteNonQuery();
    }
}
