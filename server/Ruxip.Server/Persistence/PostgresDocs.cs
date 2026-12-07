using System.Data.Common;
using System.Reflection;
using System.Text.Json;

namespace Ruxip.Server.Persistence;

/// <summary>
/// A Postgres database for the whole server (Neon, Supabase, Render Postgres or any other).
/// Use it where the server's disk doesn't last, as on Render's free plan, where every deploy and
/// sleep wipes /data. Each store gets a table of (key, json), like SQLite.
///
/// The driver (Npgsql) is loaded when the server starts, not when it is built, so the server
/// still builds on a machine without NuGet access. The NuGet package only has to be there at
/// run time (the .csproj adds it unless built with -p:UsePostgres=false).
/// </summary>
public sealed class PostgresDb
{
    private readonly Func<DbConnection> _connect;

    public PostgresDb(string urlOrConnectionString)
    {
        var factory = LoadDriver();
        var connectionString = ToConnectionString(urlOrConnectionString);
        _connect = () =>
        {
            var conn = factory.CreateConnection() ?? throw new InvalidOperationException("The Postgres driver made no connection.");
            conn.ConnectionString = connectionString;
            return conn;
        };
    }

    /// <summary>For tests: any ADO.NET connection.</summary>
    public PostgresDb(Func<DbConnection> connect) => _connect = connect;

    /// <summary>A new open connection. The driver pools them, so opening one per call is cheap.</summary>
    public DbConnection Open()
    {
        var conn = _connect();
        conn.Open();
        return conn;
    }

    private static DbProviderFactory LoadDriver()
    {
        var type = Type.GetType("Npgsql.NpgsqlFactory, Npgsql")
            ?? throw new InvalidOperationException(
                "Server:Database is \"postgres\" but this build has no Postgres driver. Build without -p:UsePostgres=false.");
        return (DbProviderFactory)(type.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? throw new InvalidOperationException("The Postgres driver could not be loaded."));
    }

    /// <summary>
    /// Hosts hand out URLs (postgres://user:password@host:5432/db?sslmode=require); the driver
    /// wants "Host=…;Username=…". Anything that isn't a URL is taken as a connection string already.
    /// </summary>
    public static string ToConnectionString(string value)
    {
        var text = value.Trim();
        if (!text.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !text.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return text;

        var uri = new Uri(text);
        var userInfo = uri.UserInfo.Split(':', 2);
        var parts = new List<string>
        {
            $"Host={uri.Host}",
            $"Port={(uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port)}",
            $"Database={Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))}",
            $"Username={Uri.UnescapeDataString(userInfo[0])}",
        };
        if (userInfo.Length > 1) parts.Add($"Password={Quote(Uri.UnescapeDataString(userInfo[1]))}");

        // Hosted databases need TLS. Keep what the URL asks for; otherwise require it.
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var sslMode = query["sslmode"];
        parts.Add($"SSL Mode={(string.IsNullOrEmpty(sslMode) ? "Require" : ToSslMode(sslMode))}");

        // Supabase's shared pooler (Supavisor) allows only a few connections per project on the
        // smaller plans; the driver's default of 100 could use them all up. One server needs few.
        if (uri.Host.EndsWith(".pooler.supabase.com", StringComparison.OrdinalIgnoreCase))
            parts.Add("Maximum Pool Size=10");
        return string.Join(";", parts);
    }

    private static string ToSslMode(string mode) => mode.ToLowerInvariant() switch
    {
        "disable" => "Disable",
        "allow" => "Allow",
        "prefer" => "Prefer",
        "verify-ca" => "VerifyCA",
        "verify-full" => "VerifyFull",
        _ => "Require",
    };

    /// <summary>A password with ; or " in it, quoted the way connection strings expect.</summary>
    private static string Quote(string s) => s.IndexOfAny([';', '"', '\'', '=']) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
}

/// <summary>
/// One store's table. The whole list is still handed over on every Save (as with the other
/// stores), but only rows whose JSON changed since they were last read or written are sent:
/// recording one user's usage writes one row, not every account, which matters when each
/// write is a trip over the network.
/// </summary>
public sealed class PostgresDocs<T> : IDocStore<T>
{
    private static readonly JsonSerializerOptions Json = new();

    private readonly PostgresDb _db;
    private readonly string _table;
    private readonly Func<T, string> _key;
    private readonly object _gate = new();

    /// <summary>What each row holds in the database as far as this server knows (key → JSON).</summary>
    private readonly Dictionary<string, string> _saved = new(StringComparer.Ordinal);

    /// <summary>Rows that could not be read on the last load. Saving leaves them alone instead of deleting them.</summary>
    private readonly HashSet<string> _unreadable = new(StringComparer.Ordinal);

    /// <param name="name">A fixed name chosen in code, never user input (it is part of the SQL).</param>
    public PostgresDocs(PostgresDb db, string name, Func<T, string> key)
    {
        if (name.Length == 0 || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) throw new ArgumentException("Bad table name.", nameof(name));
        (_db, _table, _key) = (db, "ruxip_" + name.ToLowerInvariant(), key);

        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"CREATE TABLE IF NOT EXISTS {_table} (key TEXT PRIMARY KEY NOT NULL, json TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
        LockDown(conn);
    }

    /// <summary>
    /// Only the server may read these tables. On Supabase, tables in the public schema can be
    /// reached over its Data API with the project's public key, and on many projects the
    /// "anon" and "authenticated" roles get read and write grants on every new table. So: turn on
    /// row level security with no policies (nobody but the table's owner, the server, sees a
    /// row) and take back those roles' grants. Elsewhere the roles don't exist and this only
    /// turns on row level security, which changes nothing for the owner.
    /// </summary>
    private void LockDown(DbConnection conn)
    {
        try
        {
            using var rls = conn.CreateCommand();
            rls.CommandText = $"ALTER TABLE {_table} ENABLE ROW LEVEL SECURITY";
            rls.ExecuteNonQuery();

            using var revoke = conn.CreateCommand();
            revoke.CommandText =
                "DO $$ DECLARE r text; BEGIN " +
                "FOREACH r IN ARRAY ARRAY['anon', 'authenticated', 'service_role'] LOOP " +
                $"IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = r) THEN EXECUTE format('REVOKE ALL ON TABLE {_table} FROM %I', r); END IF; " +
                "END LOOP; END $$";
            revoke.ExecuteNonQuery();
        }
        catch (DbException ex)
        {
            // Not the table's owner, say. The server still works; say loudly that the table may be open.
            Console.Error.WriteLine($"warn: could not lock {_table} down to this server ({ex.Message}). " +
                "On Supabase, turn on row level security for it or switch the Data API off (Settings → Data API).");
        }
    }

    public string Table => _table;

    public List<T> Load()
    {
        lock (_gate)
        {
            var list = new List<T>();
            _saved.Clear();
            _unreadable.Clear();
            using var conn = _db.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT key, json FROM {_table}";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var rowKey = reader.GetString(0);
                var json = reader.GetString(1);
                try
                {
                    if (JsonSerializer.Deserialize<T>(json, Json) is { } item)
                    {
                        list.Add(item);
                        _saved[rowKey] = json;
                    }
                    else _unreadable.Add(rowKey);
                }
                catch (JsonException ex)
                {
                    _unreadable.Add(rowKey);
                    Console.Error.WriteLine($"warn: {_table} row \"{rowKey}\" could not be read and is left as it is: {ex.Message}");
                }
            }
            return list;
        }
    }

    /// <summary>Makes the table hold exactly these records, sending only what changed, in one transaction.</summary>
    public void Save(List<T> items)
    {
        lock (_gate)
        {
            var now = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in items) now[_key(item)] = JsonSerializer.Serialize(item, Json);

            var gone = _saved.Keys.Where(k => !now.ContainsKey(k) && !_unreadable.Contains(k)).ToList();
            var changed = now.Where(kv => !_saved.TryGetValue(kv.Key, out var old) || old != kv.Value).ToList();
            if (gone.Count == 0 && changed.Count == 0) return;

            using var conn = _db.Open();
            using var tx = conn.BeginTransaction();
            foreach (var key in gone)
            {
                using var delete = conn.CreateCommand();
                delete.Transaction = tx;
                delete.CommandText = $"DELETE FROM {_table} WHERE key = @k";
                Add(delete, "k", key);
                delete.ExecuteNonQuery();
            }
            foreach (var (key, json) in changed)
            {
                using var upsert = conn.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = $"INSERT INTO {_table} (key, json) VALUES (@k, @j) ON CONFLICT (key) DO UPDATE SET json = EXCLUDED.json";
                Add(upsert, "k", key);
                Add(upsert, "j", json);
                upsert.ExecuteNonQuery();
            }
            tx.Commit();

            // Only once the database has it: a failed save is sent again in full next time.
            foreach (var key in gone) _saved.Remove(key);
            foreach (var (key, json) in changed) _saved[key] = json;
        }
    }

    private static void Add(DbCommand cmd, string name, string value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
