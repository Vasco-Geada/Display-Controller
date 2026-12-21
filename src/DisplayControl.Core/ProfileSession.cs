using System.Text.Json;

namespace DisplayControl.Core;

/// <summary>Stores only the selected name. Switching profiles never rewrites the user's presets.</summary>
public sealed class ProfileSession
{
    private readonly string _path;
    private string? _savedName;
    public Profile? Last { get; private set; }
    public event Action<string>? SaveFailed;

    public ProfileSession(string directory, bool demo, IEnumerable<Profile> profiles)
    {
        _path = Path.Combine(directory, demo ? "last-profile.demo.json" : "last-profile.json");
        if (!File.Exists(_path)) return;
        try
        {
            var name = JsonSerializer.Deserialize<string>(File.ReadAllBytes(_path));
            Last = profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            _savedName = Last?.Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A damaged preference must not prevent use of the separate profile catalogue.
        }
    }

    public void Remember(Profile? profile)
    {
        Last = profile;
        if (profile?.Name == _savedName) return;
        try
        {
            if (profile == null) File.Delete(_path);
            else
            {
                var directory = Path.GetDirectoryName(_path)!;
                Directory.CreateDirectory(directory);
                var temp = Path.Combine(directory, Path.GetRandomFileName());
                try
                {
                    File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(profile.Name));
                    File.Move(temp, _path, overwrite: true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            _savedName = profile?.Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveFailed?.Invoke($"Não foi possível memorizar o último perfil. {ex.Message}");
        }
    }
}
