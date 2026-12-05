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
    /// The records for one store. With SQLite, a table that is still empty is filled once from
    /// the old JSON file of the same name, so switching over loses nobody.
    /// </summary>
    public IDocStore<T> For<T>(string name, Func<T, string> key)
    {
        var legacy = new JsonFileDocs<T>(Path.Combine(_dir, name + ".json"));
#if SQLITE
        if (_sqlite)
        {
            var docs = new SqliteDocs<T>(_db!, name, key);
            if (docs.Load().Count == 0 && legacy.Load() is { Count: > 0 } old) docs.Save(old);
            return docs;
        }
#endif
        return legacy;
    }
}
