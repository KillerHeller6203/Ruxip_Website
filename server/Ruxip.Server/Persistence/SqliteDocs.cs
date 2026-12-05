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

    /// <summary>Rows that could not be read on the last load. Saving leaves them alone instead of deleting them.</summary>
    private readonly HashSet<string> _unreadable = [];

    public List<T> Load()
    {
        var list = new List<T>();
        _unreadable.Clear();
        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT key, json FROM {_table}";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var rowKey = reader.GetString(0);
            try
            {
                if (JsonSerializer.Deserialize<T>(reader.GetString(1), Json) is { } item) list.Add(item);
                else _unreadable.Add(rowKey);
            }
            catch (JsonException ex)
            {
                // Kept in the table (see Save) and reported, never silently dropped.
                _unreadable.Add(rowKey);
                Console.Error.WriteLine($"warn: {_table} row \"{rowKey}\" could not be read and is left as it is: {ex.Message}");
            }
        }
        return list;
    }

    /// <summary>
    /// Makes the table hold exactly these records: deletes the rows that are gone, writes the rest.
    /// Rows that could not be read are kept, so a format problem never turns into lost data.
    /// </summary>
    public void Save(List<T> items)
    {
        var keep = items.Select(_key).ToHashSet();
        using var conn = _db.Open();
        using var tx = conn.BeginTransaction();

        var existing = new List<string>();
        using (var list = conn.CreateCommand())
        {
            list.Transaction = tx;
            list.CommandText = $"SELECT key FROM {_table}";
            using var reader = list.ExecuteReader();
            while (reader.Read()) existing.Add(reader.GetString(0));
        }

        foreach (var gone in existing.Where(k => !keep.Contains(k) && !_unreadable.Contains(k)))
        {
            using var delete = conn.CreateCommand();
            delete.Transaction = tx;
            delete.CommandText = $"DELETE FROM {_table} WHERE key = $k";
            Add(delete, "$k", gone);
            delete.ExecuteNonQuery();
        }

        foreach (var item in items)
        {
            using var upsert = conn.CreateCommand();
            upsert.Transaction = tx;
            upsert.CommandText = $"INSERT OR REPLACE INTO {_table} (key, json) VALUES ($k, $j)";
            Add(upsert, "$k", _key(item));
            Add(upsert, "$j", JsonSerializer.Serialize(item, Json));
            upsert.ExecuteNonQuery();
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
