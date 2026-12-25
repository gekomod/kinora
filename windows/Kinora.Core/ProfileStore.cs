using System.Security.Cryptography;
using System.Text;

namespace Kinora.Core;

/// <summary>Profile na tym komputerze. Tokeny szyfruje Windows (DPAPI), haseł nie zapisujemy.</summary>
public class ProfileStore
{
    class Data { public string InstallId { get; set; } = Guid.NewGuid().ToString("N"); public List<Profile> Profiles { get; set; } = []; }

    readonly string path;
    readonly Data data;
    public static string Version { get; set; } = "0.1.0";

    public ProfileStore(string dir)
    {
        path = Path.Combine(dir, "profiles.json");
        var fresh = !File.Exists(path);
        data = JsonFile.Load(path, () => { fresh = true; return new Data(); });
        if (fresh) JsonFile.Save(path, data);
    }

    static string Protect(string token) => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    static string Unprotect(string token)
    {
        // Plik przeniesiony z innego komputera: pusty token kończy się zwykłym ponownym logowaniem.
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(token), null, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return ""; }
    }

    public List<Profile> All() => [.. data.Profiles.Select(p => p with { Token = Unprotect(p.Token) })];

    /// <summary>Dodaje profil albo odświeża istniejący; PIN zostaje.</summary>
    public Profile Save(Profile profile)
    {
        var i = data.Profiles.FindIndex(p => p.Key == profile.Key);
        if (i >= 0) profile = profile with { Pin = profile.Pin ?? data.Profiles[i].Pin };
        Put(i, profile);
        return profile;
    }

    /// <summary>Zmienia zapisany profil, także usuwa PIN.</summary>
    public void Update(Profile profile)
    {
        var i = data.Profiles.FindIndex(p => p.Key == profile.Key);
        if (i >= 0) Put(i, profile);
    }

    void Put(int index, Profile profile)
    {
        var stored = profile with { Token = Protect(profile.Token) };
        if (index >= 0) data.Profiles[index] = stored; else data.Profiles.Add(stored);
        JsonFile.Save(path, data);
    }

    public void Remove(Profile profile)
    {
        data.Profiles.RemoveAll(p => p.Key == profile.Key);
        JsonFile.Save(path, data);
    }

    /// <summary>Osobne id na użytkownika, żeby logowanie jednego profilu nie unieważniało innego.</summary>
    public Device Device(string userName)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userName.ToLowerInvariant()));
        return new Device(Environment.MachineName, data.InstallId + "-" + Convert.ToHexStringLower(hash)[..8], Version);
    }

    public JellyfinClient Client(Profile p) => new(p.Server, Device(p.UserName), p.Token, p.UserId);
}
