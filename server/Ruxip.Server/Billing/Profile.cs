namespace Ruxip.Server;

/// <summary>Checks for the name and picture a user sets (see PUT /v1/me/profile).</summary>
public static class Profile
{
    public const int MaxNameLength = 60;
    public const int MaxPictureBytes = 96 * 1024;

    /// <summary>The base64 picture plus the JSON around it.</summary>
    public const int MaxRequestBytes = MaxPictureBytes * 4 / 3 + 4096;

    /// <summary>Trims the name; empty means "use the email" (null). False when too long.</summary>
    public static bool TryName(string? input, out string? name)
    {
        name = string.IsNullOrWhiteSpace(input) ? null : string.Join(' ', input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name is null || name.Length <= MaxNameLength;
    }

    /// <summary>Empty or null removes the picture. Otherwise it must be base64 PNG or JPEG, small.</summary>
    public static bool TryPicture(string? base64, out string? picture)
    {
        picture = null;
        if (string.IsNullOrEmpty(base64)) return true;
        byte[] bytes;
        try { bytes = Convert.FromBase64String(base64); }
        catch (FormatException) { return false; }
        if (bytes.Length is 0 or > MaxPictureBytes || !(IsPng(bytes) || IsJpeg(bytes))) return false;
        picture = Convert.ToBase64String(bytes);
        return true;
    }

    public static bool IsPng(byte[] b) => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
    public static bool IsJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
}
