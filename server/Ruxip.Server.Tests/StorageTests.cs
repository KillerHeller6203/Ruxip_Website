using Ruxip.Server.Auth;
using Ruxip.Server.Billing;
using Ruxip.Server.Persistence;

namespace Ruxip.Server.Tests;

public class StorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-storage-" + Guid.NewGuid().ToString("N"));
    public StorageTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    /// <summary>A stand-in database: proves the stores save through the seam, not to a file of their own.</summary>
    private sealed class MemoryDocs<T> : IDocStore<T>
    {
        public List<T> Saved = [];
        public int Saves;
        public List<T> Load() => [.. Saved];
        public void Save(List<T> items) { Saved = [.. items]; Saves++; }
    }

    [Fact]
    public void UserStore_saves_and_reloads_through_whatever_backs_it()
    {
        var docs = new MemoryDocs<UserRecord>();
        var id = new UserStore(docs).GetOrCreate("a@example.com").Id;

        Assert.True(docs.Saves > 0);
        Assert.Equal(id, new UserStore(docs).FindByEmail("A@EXAMPLE.COM")!.Id);   // a fresh store sees it, any letter case
    }

    [Fact]
    public void OrderStore_saves_through_the_seam()
    {
        var docs = new MemoryDocs<OrderRecord>();
        new OrderStore(docs).Add(new OrderRecord { OrderId = "o1", UserId = "u1", Period = "monthly", AmountPaise = 100 });
        Assert.Equal("o1", new OrderStore(docs).Find("o1")!.OrderId);
    }

    [Fact]
    public void JsonFileDocs_round_trips_and_survives_a_damaged_file()
    {
        var path = Path.Combine(_dir, "x.json");
        var docs = new JsonFileDocs<UserRecord>(path);
        Assert.Empty(docs.Load());

        docs.Save([new UserRecord { Id = "1", Email = "a@example.com" }]);
        Assert.Single(docs.Load());

        File.WriteAllText(path, "{ not json");
        Assert.Empty(docs.Load());
    }

    [Fact]
    public void Storage_defaults_to_json_and_rejects_unknown_names()
    {
        Assert.False(new Storage(new ServerOptions { DataDirectory = _dir }).UsesSqlite);
        Assert.Throws<InvalidOperationException>(() => new Storage(new ServerOptions { DataDirectory = _dir, Database = "mongo" }));
    }

#if SQLITE
    [Fact]
    public void Sqlite_round_trips_replaces_and_imports_the_old_json_once()
    {
        // An existing users.json from before the switch.
        new JsonFileDocs<UserRecord>(Path.Combine(_dir, "users.json")).Save([new UserRecord { Id = "old", Email = "old@example.com" }]);

        var storage = new Storage(new ServerOptions { DataDirectory = _dir, Database = "sqlite" });
        var docs = storage.For<UserRecord>("users", u => u.Id);
        Assert.Equal("old", Assert.Single(docs.Load()).Id);          // imported

        docs.Save([new UserRecord { Id = "n1", Email = "n1@example.com" }, new UserRecord { Id = "n2", Email = "n2@example.com" }]);
        var again = new Storage(new ServerOptions { DataDirectory = _dir, Database = "sqlite" }).For<UserRecord>("users", u => u.Id);
        Assert.Equal(["n1", "n2"], again.Load().Select(u => u.Id).OrderBy(x => x));   // replaced, and not re-imported
    }
#endif
}
