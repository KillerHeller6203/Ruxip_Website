namespace Ruxip.Server.Persistence;

/// <summary>Picks where records live: JSON files (default), one SQLite database, or Postgres.</summary>
public sealed class Storage
{
    private readonly string _dir;
    private readonly bool _sqlite;
    private readonly PostgresDb? _postgres;
#if SQLITE
    private readonly SqliteDb? _db;
#endif

    public Storage(ServerOptions options)
    {
        _dir = options.DataDirectory;
        _sqlite = options.Database.Equals("sqlite", StringComparison.OrdinalIgnoreCase);
        var postgres = options.Database.Equals("postgres", StringComparison.OrdinalIgnoreCase);
        if (!_sqlite && !postgres && !options.Database.Equals("json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Server:Database must be \"json\", \"sqlite\" or \"postgres\", not \"{options.Database}\".");
        if (postgres)
        {
            if (string.IsNullOrWhiteSpace(options.PostgresUrl))
                throw new InvalidOperationException("Server:Database is \"postgres\": set Server:PostgresUrl (Server__PostgresUrl) to the database's URL.");
            _postgres = new PostgresDb(options.PostgresUrl);
        }

#if SQLITE
        if (_sqlite) _db = new SqliteDb(Path.Combine(_dir, "ruxip.db"));
#else
        if (_sqlite) throw new InvalidOperationException("This build has no SQLite. Build without -p:UseSqlite=false.");
#endif
    }

    public bool UsesSqlite => _sqlite;
    public bool UsesPostgres => _postgres is not null;

    /// <summary>For tests: Postgres (or any SQL database the docs speak) through the given connection.</summary>
    public Storage(string dataDirectory, PostgresDb postgres) => (_dir, _postgres) = (dataDirectory, postgres);

    /// <summary>
    /// The records for one store. With SQLite, the old JSON file of the same name is copied in on
    /// the first start and then renamed to "*.json.imported", so it can never be copied in again
    /// (otherwise an emptied table, say after every account was deleted, would bring them all back).
    /// </summary>
    public IDocStore<T> For<T>(string name, Func<T, string> key)
    {
        var legacyPath = Path.Combine(_dir, name + ".json");
        var legacy = new JsonFileDocs<T>(legacyPath);
        if (_postgres is not null)
        {
            // Same one-time import as SQLite: a server moving off JSON files keeps its accounts.
            var docs = new PostgresDocs<T>(_postgres, name, key);
            if (File.Exists(legacyPath))
            {
                if (docs.Load().Count == 0 && legacy.Load() is { Count: > 0 } old) docs.Save(old);
                File.Move(legacyPath, legacyPath + ".imported", overwrite: true);
            }
            return docs;
        }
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
