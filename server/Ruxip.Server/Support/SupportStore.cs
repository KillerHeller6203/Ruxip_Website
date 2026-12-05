using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Ruxip.Server.Persistence;

namespace Ruxip.Server.Support;

public sealed class SupportMessage
{
    /// <summary>"user" or "support".</summary>
    public string From { get; set; } = "user";
    public string Text { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

public sealed class SupportTicket
{
    /// <summary>Short and readable, for emails and the user ("RX-7K3Q9P").</summary>
    public string Id { get; set; } = "";

    /// <summary>
    /// SHA-256 of the app's support key. The key itself never touches the disk here, so a
    /// leaked data file does not let anyone read or answer other people's tickets.
    /// </summary>
    public string OwnerKeyHash { get; set; } = "";

    /// <summary>Set when the person was signed in; their tickets then follow them to a new PC.</summary>
    public string? UserId { get; set; }

    /// <summary>Where replies are emailed. From the account, or typed in the app.</summary>
    public string? Email { get; set; }

    public string Subject { get; set; } = "";

    /// <summary>"open" (waiting for support), "answered" (waiting for the user) or "closed".</summary>
    public string Status { get; set; } = "open";

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>A support reply the user has not opened yet.</summary>
    public bool UnreadByUser { get; set; }

    /// <summary>App version, Windows version and language, sent with the first message.</summary>
    public string? AppInfo { get; set; }

    public List<SupportMessage> Messages { get; set; } = [];
}

/// <summary>
/// Support tickets, kept in a JSON file like the user list (see UserStore for why).
/// A ticket belongs to whoever holds the app's support key, and also to the signed-in
/// account if there was one.
/// </summary>
public sealed class SupportStore(IDocStore<SupportTicket> docs)
{
    public SupportStore(string path) : this(new JsonFileDocs<SupportTicket>(path)) { }

    public const int MaxSubject = 120;
    public const int MaxText = 5000;
    public const int MaxOpenPerOwner = 20;
    public const int MaxMessagesPerTicket = 100;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _lock = new();
    private List<SupportTicket>? _tickets;

    public sealed class SupportException(string message) : Exception(message);

    public static string HashKey(string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>A support key must be long and random enough that nobody can guess another one.</summary>
    public static bool IsValidKey(string? key) =>
        key is { Length: >= 32 and <= 200 } && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public SupportTicket Create(string ownerKey, string? userId, string? email, string subject, string text, string? appInfo)
    {
        // One line: a subject goes into email headers, which can't hold line breaks.
        subject = Clean(subject, MaxSubject).Replace('\n', ' ').Replace('\t', ' ').Trim();
        text = Clean(text, MaxText);
        if (text.Length == 0) throw new SupportException("Write a message first.");
        if (subject.Length == 0) subject = FirstLine(text);

        lock (_lock)
        {
            var hash = HashKey(ownerKey);
            if (Load().Count(t => t.OwnerKeyHash == hash && t.Status != "closed") >= MaxOpenPerOwner)
                throw new SupportException("You have many open messages already. Wait for a reply, or add to one of them.");

            var now = DateTimeOffset.UtcNow;
            var ticket = new SupportTicket
            {
                Id = NewId(),
                OwnerKeyHash = hash,
                UserId = userId,
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
                Subject = subject,
                CreatedAt = now,
                UpdatedAt = now,
                AppInfo = appInfo is null ? null : Clean(appInfo, 300),
                Messages = [new SupportMessage { From = "user", Text = text, At = now }],
            };
            Load().Add(ticket);
            Save();
            return ticket;
        }
    }

    /// <summary>The tickets this key (or this signed-in account) may see, newest first.</summary>
    /// <summary>
    /// Account deleted: their tickets go too (messages, email address and the link to the account),
    /// so nothing personal is left and an old sign-in token can't read them.
    /// </summary>
    public int ForgetUser(string userId)
    {
        lock (_lock)
        {
            var removed = Load().RemoveAll(t => t.UserId == userId);
            if (removed > 0) Save();
            return removed;
        }
    }

    public List<SupportTicket> ForOwner(string ownerKey, string? userId)
    {
        lock (_lock)
        {
            var hash = HashKey(ownerKey);
            return Load().Where(t => Owns(t, hash, userId)).OrderByDescending(t => t.UpdatedAt).ToList();
        }
    }

    /// <summary>Adds the user's reply. Null when the ticket is not theirs (same answer as "no such ticket").</summary>
    public SupportTicket? AddUserMessage(string id, string ownerKey, string? userId, string text)
    {
        text = Clean(text, MaxText);
        if (text.Length == 0) throw new SupportException("Write a message first.");

        lock (_lock)
        {
            var ticket = Load().FirstOrDefault(t => t.Id == id);
            if (ticket is null || !Owns(ticket, HashKey(ownerKey), userId)) return null;
            if (ticket.Messages.Count >= MaxMessagesPerTicket)
                throw new SupportException("This conversation is very long. Start a new message instead.");

            var now = DateTimeOffset.UtcNow;
            ticket.Messages.Add(new SupportMessage { From = "user", Text = text, At = now });
            ticket.Status = "open";
            ticket.UpdatedAt = now;
            Save();
            return ticket;
        }
    }

    public bool MarkRead(string id, string ownerKey, string? userId)
    {
        lock (_lock)
        {
            var ticket = Load().FirstOrDefault(t => t.Id == id);
            if (ticket is null || !Owns(ticket, HashKey(ownerKey), userId)) return false;
            if (ticket.UnreadByUser)
            {
                ticket.UnreadByUser = false;
                Save();
            }
            return true;
        }
    }

    // ----- support side (the admin page) -----

    public List<SupportTicket> All()
    {
        lock (_lock) return Load().OrderBy(t => t.Status == "closed").ThenByDescending(t => t.UpdatedAt).ToList();
    }

    public SupportTicket? Find(string id)
    {
        lock (_lock) return Load().FirstOrDefault(t => t.Id == id);
    }

    public SupportTicket? Reply(string id, string text, bool close)
    {
        text = Clean(text, MaxText);
        lock (_lock)
        {
            var ticket = Load().FirstOrDefault(t => t.Id == id);
            if (ticket is null) return null;
            var now = DateTimeOffset.UtcNow;
            if (text.Length > 0)
            {
                ticket.Messages.Add(new SupportMessage { From = "support", Text = text, At = now });
                ticket.UnreadByUser = true;
            }
            ticket.Status = close ? "closed" : text.Length > 0 ? "answered" : ticket.Status;
            ticket.UpdatedAt = now;
            Save();
            return ticket;
        }
    }

    // ----- helpers -----

    private static bool Owns(SupportTicket ticket, string keyHash, string? userId) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(ticket.OwnerKeyHash), Encoding.ASCII.GetBytes(keyHash))
        || (userId is not null && ticket.UserId == userId);

    /// <summary>Trims, removes control characters (keeps line breaks) and cuts to a length.</summary>
    internal static string Clean(string? text, int max)
    {
        var chars = (text ?? "").Replace("\r\n", "\n").Where(c => c == '\n' || c == '\t' || !char.IsControl(c)).ToArray();
        var clean = new string(chars).Trim();
        return clean.Length <= max ? clean : clean[..max];
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n')[0].Trim();
        return line.Length <= 60 ? line : line[..60].TrimEnd() + "…";
    }

    private string NewId()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no 0/O or 1/I
        while (true)
        {
            var id = "RX-" + new string(Enumerable.Range(0, 6).Select(_ => letters[RandomNumberGenerator.GetInt32(letters.Length)]).ToArray());
            if (Load().All(t => t.Id != id)) return id;
        }
    }

    private List<SupportTicket> Load() => _tickets ??= docs.Load();

    private void Save() => docs.Save(Load());
}
