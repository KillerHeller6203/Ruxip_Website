namespace Ruxip.Server.Persistence;

/// <summary>Picks where records live: JSON files (default) or one SQLite database.</summary>
public sealed class Storage
{
    private readonly string _dir;
    private readonly bool _sqlite;
#if SQLITE
    private readonly SqliteDb? _db;
#endif

    public Storage(ServerOptions options)
    {
        _dir = options.DataDirectory;
        _sqlite = options.Database.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        if (!_sqlite && !options.Database.Equals("json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Server:Database must be \"json\" or \"sqlite\", not \"{options.Database}\".");

#if SQLITE
        if (_sqlite) _db = new SqliteDb(Path.Combine(_dir, "ruxip.db"));
#else
        if (_sqlite) throw new InvalidOperationException("This build has no SQLite. Build without -p:UseSqlite=false.");
#endif
    }

    public bool UsesSqlite => _sqlite;

    /// <summary>
    /// The records for one store. With SQLite, the old JSON file of the same name is copied in on
    /// the first start and then renamed to "*.json.imported", so it can never be copied in again
    /// (otherwise an emptied table, say after every account was deleted, would bring them all back).
    /// </summary>
    public IDocStore<T> For<T>(string name, Func<T, string> key)
    {
        var legacyPath = Path.Combine(_dir, name + ".json");
        var legacy = new JsonFileDocs<T>(legacyPath);
#if SQLITE
        if (_sqlite)
        {
            var docs = new SqliteDocs<T>(_db!, name, key);
            if (File.Exists(legacyPath))
            {
                if (docs.Load().Count == 0 && legacy.Load() is { Count: > 0 } old) docs.Save(old);
                File.Move(legacyPath, legacyPath + ".imported", overwrite: true);
            }
            return docs;
        }
#endif
        return legacy;
    }
}
