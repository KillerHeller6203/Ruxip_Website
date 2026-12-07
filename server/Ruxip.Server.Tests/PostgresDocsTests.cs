using System.Collections;
using System.Data;
using System.Data.Common;
using Ruxip.Server.Auth;
using Ruxip.Server.Persistence;

namespace Ruxip.Server.Tests;

/// <summary>
/// The Postgres store against a small in-memory stand-in for a database (the real driver isn't
/// needed to check what gets written): only changed rows go over the network, and nothing read
/// is ever lost.
/// </summary>
public class PostgresDocsTests
{
    [Fact]
    public void Urls_from_hosts_become_connection_strings()
    {
        var cs = PostgresDb.ToConnectionString("postgres://asha:p%40ss;word@ep-cool.neon.tech/ruxip?sslmode=require");
        Assert.Contains("Host=ep-cool.neon.tech", cs);
        Assert.Contains("Port=5432", cs);
        Assert.Contains("Database=ruxip", cs);
        Assert.Contains("Username=asha", cs);
        Assert.Contains("Password=\"p@ss;word\"", cs);
        Assert.Contains("SSL Mode=Require", cs);
        Assert.Contains("SSL Mode=Require", PostgresDb.ToConnectionString("postgresql://a:b@db.example.com:6543/x"));
        Assert.Contains("Port=6543", PostgresDb.ToConnectionString("postgresql://a:b@db.example.com:6543/x"));
        Assert.Equal("Host=localhost;Username=me", PostgresDb.ToConnectionString("Host=localhost;Username=me"));
    }

    [Fact]
    public void Supabase_pooler_urls_get_a_small_pool()
    {
        var cs = PostgresDb.ToConnectionString("postgresql://postgres.abcdefgh:secret@aws-0-ap-south-1.pooler.supabase.com:5432/postgres");
        Assert.Contains("Username=postgres.abcdefgh", cs);
        Assert.Contains("Port=5432", cs);
        Assert.Contains("Maximum Pool Size=10", cs);
        Assert.DoesNotContain("Maximum Pool Size", PostgresDb.ToConnectionString("postgres://a:b@ep-cool.neon.tech/x"));
    }

    [Fact]
    public void Every_table_is_locked_down_to_the_server()
    {
        var db = new FakeDb();
        _ = new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users", u => u.Id);
        Assert.Contains("ruxip_users", db.Locked);
        Assert.Contains("ruxip_users", db.Revoked);
    }

    [Fact]
    public void Recording_one_users_usage_writes_one_row()
    {
        var db = new FakeDb();
        var users = new UserStore(new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users", u => u.Id));
        for (var i = 0; i < 50; i++) users.GetOrCreate($"u{i}@example.com");
        var id = users.GetOrCreate("u7@example.com").Id;

        db.Writes = 0;
        users.RecordUsage(id, 1_000);
        Assert.Equal(1, db.Writes);
        Assert.Equal(50, db.Tables["ruxip_users"].Count);
    }

    [Fact]
    public void Records_survive_a_restart_and_deletes_reach_the_database()
    {
        var db = new FakeDb();
        var first = new UserStore(new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users", u => u.Id));
        var keep = first.GetOrCreate("keep@example.com").Id;
        var drop = first.GetOrCreate("drop@example.com").Id;
        first.Delete(drop);

        var restarted = new UserStore(new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users", u => u.Id));
        Assert.NotNull(restarted.FindById(keep));
        Assert.Null(restarted.FindById(drop));
    }

    [Fact]
    public void A_row_that_cannot_be_read_is_never_deleted()
    {
        var db = new FakeDb();
        var docs = new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users", u => u.Id);
        db.Tables["ruxip_users"]["broken"] = "{not json";
        var users = new UserStore(docs);
        users.GetOrCreate("a@example.com");
        Assert.True(db.Tables["ruxip_users"].ContainsKey("broken"));
    }

    [Fact]
    public void Old_json_files_are_imported_once()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rx-pg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            new UserStore(Path.Combine(dir, "users.json")).GetOrCreate("old@example.com");
            var db = new FakeDb();
            var storage = new Storage(dir, new PostgresDb(db.Connect));
            var users = new UserStore(storage.For<UserRecord>("users", u => u.Id));
            Assert.NotNull(users.FindByEmail("old@example.com"));
            Assert.True(File.Exists(Path.Combine(dir, "users.json.imported")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Table_names_cannot_carry_sql()
    {
        var db = new FakeDb();
        Assert.Throws<ArgumentException>(() => new PostgresDocs<UserRecord>(new PostgresDb(db.Connect), "users; DROP TABLE x", u => u.Id));
    }

    // ---------- a tiny stand-in for Postgres: just the statements PostgresDocs sends ----------

    private sealed class FakeDb
    {
        public HashSet<string> Locked { get; } = [];
        public HashSet<string> Revoked { get; } = [];
        public readonly Dictionary<string, Dictionary<string, string>> Tables = [];
        public int Writes;
        public DbConnection Connect() => new FakeConnection(this);

        public object Run(string sql, IReadOnlyDictionary<string, string> p)
        {
            var words = sql.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (sql.StartsWith("CREATE TABLE IF NOT EXISTS ")) { Tables.TryAdd(words[5], []); return 0; }
            if (sql.StartsWith("ALTER TABLE ") && sql.EndsWith(" ENABLE ROW LEVEL SECURITY")) { Locked.Add(words[2]); return 0; }
            if (sql.StartsWith("DO $$") && sql.Contains("REVOKE ALL ON TABLE ")) { Revoked.Add(sql.Split("REVOKE ALL ON TABLE ")[1].Split(' ')[0]); return 0; }
            if (sql.StartsWith("SELECT key, json FROM ")) return Tables[words[4]].ToList();
            if (sql.StartsWith("DELETE FROM ")) { Writes++; Tables[words[2]].Remove(p["k"]); return 1; }
            if (sql.StartsWith("INSERT INTO ") && sql.Contains("ON CONFLICT (key) DO UPDATE")) { Writes++; Tables[words[2]][p["k"]] = p["j"]; return 1; }
            throw new NotSupportedException(sql);
        }
    }

    private sealed class FakeConnection(FakeDb db) : DbConnection
    {
        private ConnectionState _state;
        [System.Diagnostics.CodeAnalysis.AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "fake";
        public override string DataSource => "fake";
        public override string ServerVersion => "16";
        public override ConnectionState State => _state;
        public override void Open() => _state = ConnectionState.Open;
        public override void Close() => _state = ConnectionState.Closed;
        public override void ChangeDatabase(string databaseName) { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new FakeTransaction(this);
        protected override DbCommand CreateDbCommand() => new FakeCommand(db);
    }

    private sealed class FakeTransaction(DbConnection conn) : DbTransaction
    {
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection DbConnection => conn;
        public override void Commit() { }
        public override void Rollback() { }
    }

    private sealed class FakeCommand(FakeDb db) : DbCommand
    {
        private readonly FakeParameters _parameters = new();
        [System.Diagnostics.CodeAnalysis.AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }
        public override void Cancel() { }
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new FakeParameter();
        private Dictionary<string, string> Values() => _parameters.Items.ToDictionary(p => p.ParameterName, p => (string)p.Value!);
        public override int ExecuteNonQuery() => (int)db.Run(CommandText, Values());
        public override object? ExecuteScalar() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            new FakeReader((List<KeyValuePair<string, string>>)db.Run(CommandText, Values()));
    }

    private sealed class FakeParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; }
        public override bool IsNullable { get; set; }
        [System.Diagnostics.CodeAnalysis.AllowNull] public override string ParameterName { get; set; } = "";
        [System.Diagnostics.CodeAnalysis.AllowNull] public override string SourceColumn { get; set; } = "";
        public override object? Value { get; set; }
        public override bool SourceColumnNullMapping { get; set; }
        public override int Size { get; set; }
        public override void ResetDbType() { }
    }

    private sealed class FakeParameters : DbParameterCollection
    {
        public readonly List<DbParameter> Items = [];
        public override int Count => Items.Count;
        public override object SyncRoot => Items;
        public override int Add(object value) { Items.Add((DbParameter)value); return Items.Count - 1; }
        public override void AddRange(Array values) { foreach (var v in values) Add(v!); }
        public override void Clear() => Items.Clear();
        public override bool Contains(object value) => Items.Contains((DbParameter)value);
        public override bool Contains(string value) => Items.Any(p => p.ParameterName == value);
        public override void CopyTo(Array array, int index) => ((ICollection)Items).CopyTo(array, index);
        public override IEnumerator GetEnumerator() => Items.GetEnumerator();
        public override int IndexOf(object value) => Items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => Items.FindIndex(p => p.ParameterName == parameterName);
        public override void Insert(int index, object value) => Items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => Items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => Items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => Items.RemoveAt(IndexOf(parameterName));
        protected override DbParameter GetParameter(int index) => Items[index];
        protected override DbParameter GetParameter(string parameterName) => Items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => Items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value) => Items[IndexOf(parameterName)] = value;
    }

    private sealed class FakeReader(List<KeyValuePair<string, string>> rows) : DbDataReader
    {
        private int _at = -1;
        public override bool Read() => ++_at < rows.Count;
        public override string GetString(int ordinal) => ordinal == 0 ? rows[_at].Key : rows[_at].Value;
        public override int FieldCount => 2;
        public override bool HasRows => rows.Count > 0;
        public override bool IsClosed => false;
        public override int RecordsAffected => 0;
        public override int Depth => 0;
        public override object this[int ordinal] => GetString(ordinal);
        public override object this[string name] => GetString(name == "key" ? 0 : 1);
        public override bool NextResult() => false;
        public override bool GetBoolean(int ordinal) => throw new NotSupportedException();
        public override byte GetByte(int ordinal) => throw new NotSupportedException();
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override char GetChar(int ordinal) => throw new NotSupportedException();
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override string GetDataTypeName(int ordinal) => "text";
        public override DateTime GetDateTime(int ordinal) => throw new NotSupportedException();
        public override decimal GetDecimal(int ordinal) => throw new NotSupportedException();
        public override double GetDouble(int ordinal) => throw new NotSupportedException();
        public override Type GetFieldType(int ordinal) => typeof(string);
        public override float GetFloat(int ordinal) => throw new NotSupportedException();
        public override Guid GetGuid(int ordinal) => throw new NotSupportedException();
        public override short GetInt16(int ordinal) => throw new NotSupportedException();
        public override int GetInt32(int ordinal) => throw new NotSupportedException();
        public override long GetInt64(int ordinal) => throw new NotSupportedException();
        public override string GetName(int ordinal) => ordinal == 0 ? "key" : "json";
        public override int GetOrdinal(string name) => name == "key" ? 0 : 1;
        public override object GetValue(int ordinal) => GetString(ordinal);
        public override int GetValues(object[] values) { values[0] = GetString(0); values[1] = GetString(1); return 2; }
        public override bool IsDBNull(int ordinal) => false;
        public override IEnumerator GetEnumerator() => throw new NotSupportedException();
    }
}
