using Ruxip.Server.Auth;

namespace Ruxip.Server.Tests;

public sealed class ProfileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rx-profile-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    [Fact]
    public void Names_are_trimmed_capped_and_empty_means_none()
    {
        Assert.True(Profile.TryName("  Sounak   Dutta ", out var name));
        Assert.Equal("Sounak Dutta", name);
        Assert.True(Profile.TryName("   ", out var none));
        Assert.Null(none);
        Assert.False(Profile.TryName(new string('a', 61), out _));
    }

    [Fact]
    public void Pictures_must_be_small_png_or_jpeg()
    {
        Assert.True(Profile.TryPicture(Convert.ToBase64String(Png), out var pic));
        Assert.NotNull(pic);
        Assert.True(Profile.TryPicture("", out var removed));
        Assert.Null(removed);
        Assert.False(Profile.TryPicture("not base64!", out _));
        Assert.False(Profile.TryPicture(Convert.ToBase64String("GIF89a..."u8.ToArray()), out _));
        var big = new byte[Profile.MaxPictureBytes + 1];
        Png.CopyTo(big, 0);
        Assert.False(Profile.TryPicture(Convert.ToBase64String(big), out _));
    }

    [Fact]
    public void Profile_is_kept_and_survives_a_reload_and_goes_with_the_account()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "users.json");
        var users = new UserStore(path);
        var user = users.GetOrCreate("a@example.com");
        var now = DateTimeOffset.UtcNow;

        var updated = users.UpdateProfile(user.Id, u => { u.DisplayName = "Rick"; u.Avatar = Convert.ToBase64String(Png); }, now);
        Assert.Equal("Rick", updated!.DisplayName);
        Assert.Equal(now, updated.ProfileUpdatedAt);

        var again = new UserStore(path).FindById(user.Id)!;
        Assert.Equal("Rick", again.DisplayName);
        Assert.NotNull(again.Avatar);

        Assert.Null(users.UpdateProfile("nobody", _ => { }, now));
        Assert.True(users.Delete(user.Id));
        Assert.Null(new UserStore(path).FindByEmail("a@example.com"));
    }
}
