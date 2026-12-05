#if SQLITE
using System.Data.Common;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Ruxip.Server.Persistence;

/// <summary>
/// One SQLite file for the whole server. Each store gets a table of (key, json): the record
/// is kept as JSON so the record types do not have to be mirrored in SQL, and the key makes
/// every row addressable. SQLite handles crashes and concurrent readers; the file is a
/// single thing to back up.
/// </summary>
public sealed class SqliteDb(string path)
{
    public string Path { get; } = path;

    public DbConnection Open()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        var conn = SqliteFactory.Instance.CreateConnection();
        conn.ConnectionString = $"Data Source={Path}";
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
        pragma.ExecuteNonQuery();
        return conn;
    }
}

public sealed class SqliteDocs<T> : IDocStore<T>
{
    private static readonly JsonSerializerOptions Json = new();

    private readonly SqliteDb _db;
    private readonly string _table;
    private readonly Func<T, string> _key;

    /// <param name="table">A fixed name chosen in code, never user input (it is part of the SQL).</param>
    public SqliteDocs(SqliteDb db, string table, Func<T, string> key)
    {
        if (!table.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) throw new ArgumentException("Bad table name.", nameof(table));
        (_db, _table, _key) = (db, table, key);

        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"CREATE TABLE IF NOT EXISTS {_table} (key TEXT PRIMARY KEY NOT NULL, json TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
    }

    public List<T> Load()
    {
        var list = new List<T>();
        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT json FROM {_table}";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            try { if (JsonSerializer.Deserialize<T>(reader.GetString(0), Json) is { } item) list.Add(item); }
            catch (JsonException) { /* one bad row must not hide the rest */ }
        }
        return list;
    }

    public void Save(List<T> items)
    {
        using var conn = _db.Open();
        using var tx = conn.BeginTransaction();

        using (var clear = conn.CreateCommand())
        {
            clear.Transaction = tx;
            clear.CommandText = $"DELETE FROM {_table}";
            clear.ExecuteNonQuery();
        }

        foreach (var item in items)
        {
            using var insert = conn.CreateCommand();
            insert.Transaction = tx;
            insert.CommandText = $"INSERT OR REPLACE INTO {_table} (key, json) VALUES ($k, $j)";
            Add(insert, "$k", _key(item));
            Add(insert, "$j", JsonSerializer.Serialize(item, Json));
            insert.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static void Add(DbCommand cmd, string name, string value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
#endif
