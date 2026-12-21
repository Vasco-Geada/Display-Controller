using System;
using System.IO;
using System.Linq;
using DisplayControl.Core;

namespace DisplayControl.App;

internal sealed class ProfileCatalog
{
    private readonly ProfileStore _store;
    public ProfileSession Session { get; }
    public Profile[] Items { get; private set; } = [];
    public string? Error { get; }
    public event Action? Changed;

    public ProfileCatalog(bool demo)
    {
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DisplayControl");
        _store = new ProfileStore(Path.Combine(directory, demo ? "profiles.demo.json" : "profiles.json"));
        try { Items = _store.Load(); }
        catch (Exception ex)
        {
            Error = $"Não foi possível ler os perfis. O ficheiro foi preservado. {ex.Message}";
        }
        Session = new ProfileSession(directory, demo, Items);
    }

    public void Commit(Profile? previous, Profile? replacement)
    {
        if (Error != null) throw new InvalidOperationException(Error);
        var next = Items.ToList();
        if (previous == null && replacement != null) next.Add(replacement);
        else if (previous != null && replacement != null) next[next.IndexOf(previous)] = replacement;
        else if (previous != null) next.Remove(previous);
        var result = next.ToArray();
        _store.Save(result);
        Items = result;
        Changed?.Invoke();
    }
}
