using AiWindowsHelper.Server.Support;

namespace AiWindowsHelper.Server.Tests;

/// <summary>
/// Support tickets: who may read and answer them, and what is stored. A mistake here leaks
/// one person's messages to another, so ownership is tested as carefully as sign-in.
/// </summary>
public class SupportStoreTests : IDisposable
{
    private const string KeyA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string KeyB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"support-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }

    [Fact]
    public void A_ticket_is_only_visible_to_the_key_that_made_it()
    {
        var store = new SupportStore(_path);
        var ticket = store.Create(KeyA, null, "a@example.com", "Bluetooth", "It will not turn on", "Ruxip 1.0");

        Assert.StartsWith("RX-", ticket.Id);
        Assert.Single(store.ForOwner(KeyA, null));
        Assert.Empty(store.ForOwner(KeyB, null));
        Assert.Null(store.AddUserMessage(ticket.Id, KeyB, null, "let me in"));   // same answer as "not found"
        Assert.False(store.MarkRead(ticket.Id, KeyB, null));
    }

    [Fact]
    public void A_signed_in_account_sees_its_tickets_from_another_PC()
    {
        var store = new SupportStore(_path);
        store.Create(KeyA, "user-1", "a@example.com", "", "Hello from my laptop", null);

        Assert.Single(store.ForOwner(KeyB, "user-1"));
        Assert.Empty(store.ForOwner(KeyB, "user-2"));
        Assert.Empty(store.ForOwner(KeyB, null));
    }

    [Fact]
    public void The_key_itself_is_never_written_to_disk()
    {
        var store = new SupportStore(_path);
        store.Create(KeyA, null, "a@example.com", "Hi", "Text", null);

        var file = File.ReadAllText(_path);
        Assert.DoesNotContain(KeyA, file);
        Assert.Contains(SupportStore.HashKey(KeyA), file);
    }

    [Fact]
    public void Replies_change_the_status_and_mark_it_unread_for_the_user()
    {
        var store = new SupportStore(_path);
        var ticket = store.Create(KeyA, null, "a@example.com", "Wi-Fi", "Help", null);

        var answered = store.Reply(ticket.Id, "Try Quick Settings", close: false)!;
        Assert.Equal("answered", answered.Status);
        Assert.True(answered.UnreadByUser);
        Assert.Equal("support", answered.Messages[^1].From);

        Assert.True(store.MarkRead(ticket.Id, KeyA, null));
        Assert.False(store.Find(ticket.Id)!.UnreadByUser);

        var reopened = store.AddUserMessage(ticket.Id, KeyA, null, "Still broken")!;
        Assert.Equal("open", reopened.Status);

        Assert.Equal("closed", store.Reply(ticket.Id, "", close: true)!.Status);
    }

    [Fact]
    public void Tickets_survive_a_restart()
    {
        var ticket = new SupportStore(_path).Create(KeyA, null, "a@example.com", "Saved", "Body", "info");
        var again = new SupportStore(_path).ForOwner(KeyA, null);
        Assert.Equal(ticket.Id, Assert.Single(again).Id);
        Assert.Equal("Body", again[0].Messages[0].Text);
    }

    [Fact]
    public void Text_is_cleaned_and_limited()
    {
        var store = new SupportStore(_path);
        var ticket = store.Create(KeyA, null, "a@example.com", "", "  First line\u0007 here\r\nsecond  " + new string('x', 6000), null);

        Assert.Equal("First line here", ticket.Subject);          // no subject: the first line
        Assert.DoesNotContain('\u0007', ticket.Messages[0].Text);
        Assert.DoesNotContain('\r', ticket.Messages[0].Text);
        Assert.True(ticket.Messages[0].Text.Length <= SupportStore.MaxText);
        Assert.Throws<SupportStore.SupportException>(() => store.Create(KeyA, null, "a@example.com", "x", "   ", null));
    }

    [Fact]
    public void One_PC_cannot_open_endless_tickets()
    {
        var store = new SupportStore(_path);
        for (var i = 0; i < SupportStore.MaxOpenPerOwner; i++) store.Create(KeyA, null, "a@example.com", $"t{i}", "x", null);
        Assert.Throws<SupportStore.SupportException>(() => store.Create(KeyA, null, "a@example.com", "one more", "x", null));
        store.Create(KeyB, null, "b@example.com", "other PC", "x", null);   // others are not affected
    }

    [Theory]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456789ABCD", true)]
    [InlineData("short", false)]
    [InlineData("has spaces in it that make it long enough to pass", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Support_keys_must_be_long_and_plain(string? key, bool valid) =>
        Assert.Equal(valid, SupportStore.IsValidKey(key));
}
