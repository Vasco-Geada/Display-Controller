using System.Text.Json;
using System.Text.Json.Serialization;

namespace DisplayControl.Core;

public sealed record ScreenPreset(string DeviceKey, string Label, Dictionary<Feature, int> Values);
public sealed record Profile(string Name, ScreenPreset[] Screens)
{
    public override string ToString() => Name;
    [JsonIgnore]
    public string Summary => string.Join(Environment.NewLine, Screens.Select(s =>
        $"{s.Label} · {string.Join(" · ", s.Values.Select(v => $"{new Setting(v.Key, v.Value).Label} {v.Value}{(v.Key == Feature.Temperature ? " K" : "%")}"))}"));
}

public sealed class ProfileStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter<Feature>(allowIntegerValues: false) }
    };

    public static string CleanName(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length is 0 or > 32 || trimmed.Any(char.IsControl))
            throw new InvalidDataException("Escolhe um nome entre 1 e 32 caracteres.");
        return trimmed;
    }

    private static void Validate(Profile[] profiles)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            if (profile?.Name == null || profile.Name != CleanName(profile.Name) || !names.Add(profile.Name))
                throw new InvalidDataException("O nome do perfil é inválido ou já existe.");
            if (profile.Screens is not { Length: > 0 }) throw new InvalidDataException("Perfil sem monitores.");
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in profile.Screens)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.DeviceKey) || !keys.Add(item.DeviceKey)
                    || item.Values is not { Count: > 0 })
                    throw new InvalidDataException("Identificação de monitor em falta ou repetida.");
                foreach (var (feature, value) in item.Values)
                {
                    if (!Enum.IsDefined(feature) || (feature == Feature.Temperature
                        ? Temperature.ToCode(value) == 0 : value is < 0 or > 100))
                        throw new InvalidDataException("O perfil contém um valor inválido.");
                }
            }
        }
    }

    public Profile[] Load()
    {
        if (!File.Exists(path)) return [];
        var items = JsonSerializer.Deserialize<Profile[]>(File.ReadAllBytes(path), Options)
            ?? throw new InvalidDataException("Ficheiro de perfis vazio.");
        Validate(items);
        return items;
    }

    public void Save(Profile[] items)
    {
        Validate(items);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(items, Options));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public sealed partial class PanelViewModel
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    private Task _application = Task.CompletedTask;
    private bool _restoring;
    private bool _writing;
    public bool CanUseProfiles => Ready && !_writing;
    public string? Feedback { get; private set; }

    public void Report(string? message)
    {
        Feedback = message;
        Notify(nameof(Feedback));
    }

    public Profile? SelectedProfile { get; private set; }
    public bool MatchesSelection { get; private set; }

    // Displaying an existing selection (e.g. after reopening the window) must never write to hardware.
    public void SetSelection(Profile? profile)
    {
        _startupProfile = null;
        session?.Remember(profile);
        SelectedProfile = profile;
        MatchesSelection = profile != null && profile.Screens.All(screen =>
        {
            var matches = Monitors.Where(m => Keys.Equals(m.Info.DeviceKey, screen.DeviceKey)).ToArray();
            return matches.Length == 1 && screen.Values.All(pair =>
                matches[0].Controls.Any(c => c.Setting.Feature == pair.Key
                    && c.Value == pair.Value && c.Warning == null && !c.Pending));
        });
        Notify(nameof(SelectedProfile));
        Notify(nameof(MatchesSelection));
    }

    public Profile Capture(string name, Profile? previous = null)
    {
        if (!CanUseProfiles) throw new InvalidOperationException("Aguarda pela conclusão das alterações.");
        // Preserve disconnected monitors and temporarily unavailable features on edits.
        var screens = previous?.Screens.ToList() ?? new List<ScreenPreset>();
        foreach (var m in Monitors)
        {
            if (m.Controls.Count == 0) continue;
            var id = m.Info.DeviceKey;
            if (string.IsNullOrWhiteSpace(id) || Monitors.Count(x => Keys.Equals(x.Info.DeviceKey, id)) != 1)
                throw new InvalidOperationException("Não foi possível distinguir os monitores. Verifica o modo de duplicação e atualiza com F5.");
            if (m.Controls.Any(c => c.Warning != null))
                throw new InvalidOperationException("Há valores por confirmar. Atualiza com F5 antes de guardar.");
            int index = screens.FindIndex(s => Keys.Equals(s.DeviceKey, id));
            Dictionary<Feature, int> values = index < 0 ? new() : new(screens[index].Values);
            foreach (var c in m.Controls) values[c.Setting.Feature] = c.Value;
            var preset = new ScreenPreset(id, m.Info.Name, values);
            if (index >= 0) screens[index] = preset;
            else screens.Add(preset);
        }
        if (screens.Count == 0) throw new InvalidOperationException("Não há monitores com controlos disponíveis.");
        return new(ProfileStore.CleanName(name), screens.ToArray());
    }

    public Task ApplyProfileAsync(Profile profile)
    {
        if (!CanUseProfiles) return Task.CompletedTask;
        return _application = RestoreAsync(profile);
    }

    private async Task RestoreAsync(Profile profile)
    {
        _restoring = true;
        NotifyState();
        Report($"A aplicar «{profile.Name}»…");
        int skipped = 0, failed = 0, applied = 0;
        try
        {
            foreach (var screen in profile.Screens)
            {
                var matches = Monitors.Where(m => !string.IsNullOrWhiteSpace(m.Info.DeviceKey)
                    && Keys.Equals(m.Info.DeviceKey, screen.DeviceKey)).ToArray();
                if (matches.Length != 1)
                {
                    skipped += screen.Values.Count;
                    continue;
                }
                // A colour preset can change brightness or contrast on some monitors.
                foreach (var (feature, value) in screen.Values.OrderByDescending(x => x.Key == Feature.Temperature))
                {
                    var c = matches[0].Controls.FirstOrDefault(x => x.Setting.Feature == feature);
                    if (c == null || !c.Setting.Accepts(value)) { skipped++; continue; }
                    c.Stage(value);
                    WriteResult result;
                    try { result = await Task.Run(() => c.Device.Restore(feature, value)); }
                    catch (Exception ex) { result = new(null, ex.Message); }
                    c.Complete(result, false);
                    if (result.Warning != null || result.Actual != value) failed++;
                    else applied++;
                }
            }
            SetSelection(profile);
            Report(skipped + failed == 0
                ? $"Perfil «{profile.Name}» aplicado."
                : $"«{profile.Name}» · {applied} ajustes confirmados, {skipped} indisponíveis e {failed} por confirmar.");
        }
        finally
        {
            _restoring = false;
            NotifyState();
        }
    }
}
