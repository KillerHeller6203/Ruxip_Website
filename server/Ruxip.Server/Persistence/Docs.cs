using System.Text.Json;

namespace Ruxip.Server.Persistence;

/// <summary>
/// Where a store keeps its records. The stores (users, orders, tickets) hold everything in
/// memory and call Save after each change, so swapping the file for a database is just a
/// different implementation of this — the rest of the server never knows.
/// </summary>
public interface IDocStore<T>
{
    /// <summary>Everything saved so far, or an empty list when nothing is (or the data is damaged).</summary>
    List<T> Load();

    /// <summary>Replaces what is saved with exactly these records.</summary>
    void Save(List<T> items);
}

/// <summary>One JSON file, written to a temp file first so a crash never leaves half a file.</summary>
public sealed class JsonFileDocs<T>(string path) : IDocStore<T>
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public List<T> Load()
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path)) ?? [] : []; }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            // A damaged file must not stop the server booting; it starts empty instead.
            return [];
        }
    }

    public void Save(List<T> items)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(items, Json));
        File.Move(temp, path, overwrite: true);
    }
}
