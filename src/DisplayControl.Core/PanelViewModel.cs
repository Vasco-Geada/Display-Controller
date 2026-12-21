using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DisplayControl.Core;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Notify([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

public sealed class ControlViewModel(Setting setting, IMonitor device, PanelViewModel owner) : Observable
{
    private int _confirmed = setting.Value;
    private int _value = setting.Value;
    internal IMonitor Device => device;
    internal Setting Setting => setting;
    public string Label => setting.Label;
    public bool IsTemperature => setting.Feature == Feature.Temperature;
    public IReadOnlyList<int>? Options => setting.Options;
    public string Glyph => setting.Feature switch
    {
        Feature.Brightness => "\uE706",
        Feature.Contrast => "\uE793",
        Feature.Volume => "\uE767",
        _ => "\uE790"
    };
    public string? Warning { get; private set; }
    public bool Pending { get; private set; }

    public int Value
    {
        get => _value;
        set
        {
            if (_value != value && setting.Accepts(value)) owner.Change(this, value);
        }
    }

    internal void Stage(int value)
    {
        _value = value;
        Pending = true;
        Warning = null;
        Notify(nameof(Value));
        Notify(nameof(Pending));
        Notify(nameof(Warning));
    }

    internal void Complete(WriteResult result, bool superseded)
    {
        if (result.Actual is int actual && setting.Accepts(actual)) _confirmed = actual;
        if (superseded) return;
        _value = _confirmed;
        Pending = false;
        Warning = result.Warning;
        Notify(nameof(Value));
        Notify(nameof(Pending));
        Notify(nameof(Warning));
    }
}

public sealed class MonitorViewModel(IMonitor monitor, PanelViewModel owner, int index)
{
    public MonitorInfo Info => monitor.Info;
    public string Number => index.ToString("00");
    public IReadOnlyList<ControlViewModel> Controls { get; } =
        monitor.Settings.Select(s => new ControlViewModel(s, monitor, owner)).ToArray();
}

// Called from the UI context. A single worker owns access to the DDC/CI bus.
// A replacement scan first drains the queue so no handle is closed during a write.
public sealed partial class PanelViewModel(IMonitorSource source, ProfileSession? session = null) : Observable
{
    private Profile? _startupProfile = session?.Last;
    public bool HasPendingProfile => _startupProfile != null;
    private IReadOnlyList<IMonitor> _devices = [];
    private readonly Dictionary<ControlViewModel, int> _queue = [];
    private ControlViewModel[] _controls = [];
    private bool _canShare;
    private bool _sync;
    private bool _closing;
    private Task _worker = Task.CompletedTask;
    private Task _scan = Task.CompletedTask;
    public IReadOnlyList<MonitorViewModel> Monitors { get; private set; } = [];
    public bool Scanning { get; private set; }
    public bool Ready => !Scanning && !_closing && !_restoring;
    public bool CanSync => Ready && _canShare;
    public bool Sync
    {
        get => _sync;
        set { _sync = value && CanSync; Notify(); }
    }
    public string? Message { get; private set; }
    public string Status => Scanning ? "A procurar monitores…" : Monitors.Count switch
    {
        0 => "Sem monitores",
        1 => "1 monitor detetado",
        var count => $"{count} monitores detetados"
    };
    public Task WhenIdle => _restoring ? _application : _worker;
    private static bool CanShare(Feature feature) => feature is Feature.Brightness or Feature.Contrast;

    public Task RefreshAsync()
    {
        if (_closing || Scanning) return _scan;
        if (_restoring) return _application;
        return _scan = ScanAsync();
    }

    private async Task ScanAsync()
    {
        Scanning = true;
        Message = null;
        Report(null);
        NotifyState();
        await _worker;
        var previous = _devices;
        _devices = [];
        Monitors = [];
        _controls = [];
        _canShare = false;
        Notify(nameof(Monitors));
        try
        {
            _devices = await Task.Run(() =>
            {
                foreach (var m in previous) m.Dispose();
                return source.Discover().OrderByDescending(m => m.Info.Primary).ToArray();
            });
            Monitors = _devices.Select((device, i) => new MonitorViewModel(device, this, i + 1)).ToArray();
            _controls = Monitors.SelectMany(m => m.Controls).ToArray();
            _canShare = _controls.Where(c => CanShare(c.Setting.Feature))
                .GroupBy(c => c.Setting.Feature).Any(group => group.Count() > 1);
            if (Monitors.Count == 0) Message = "Confirma as ligações dos ecrãs e volta a procurar.";
        }
        catch (Exception ex)
        {
            Message = $"Falha na deteção. {ex.Message}";
        }
        finally
        {
            Scanning = false;
            if (!CanSync) Sync = false;
            if (SelectedProfile != null) SetSelection(SelectedProfile);
            Notify(nameof(Monitors));
            NotifyState();
        }

        // Consume once, after discovery. F5 and reopening the panel must respect manual changes.
        if (!_closing && _startupProfile is Profile saved && Monitors.Count > 0)
        {
            _startupProfile = null;
            await ApplyProfileAsync(saved);
        }
    }

    private void NotifyState()
    {
        Notify(nameof(Scanning));
        Notify(nameof(Ready));
        Notify(nameof(Status));
        Notify(nameof(Message));
        Notify(nameof(CanSync));
        Notify(nameof(CanUseProfiles));
    }

    internal void Change(ControlViewModel origin, int value)
    {
        if (!Ready) return;
        if (Array.IndexOf(_controls, origin) < 0) return;
        if (Feedback != null) Report(null);
        foreach (var c in _controls)
        {
            if (c != origin && !(Sync && CanShare(origin.Setting.Feature)
                && c.Setting.Feature == origin.Setting.Feature)) continue;
            if (c.Value == value && c.Warning == null) continue;
            c.Stage(value);
            _queue[c] = value;
        }
        if (_worker.IsCompleted) _worker = DrainAsync();
    }

    private async Task DrainAsync()
    {
        // Merge consecutive slider movements while keeping the latest requested value.
        _writing = true;
        Notify(nameof(CanUseProfiles));
        await Task.Delay(90);
        while (_queue.Count > 0)
        {
            var batch = _queue.Keys.ToArray();
            foreach (var control in batch)
            {
                var value = _queue[control];
                _queue.Remove(control);
                WriteResult result;
                try
                {
                    result = await Task.Run(() => control.Device.Apply(control.Setting.Feature, value));
                }
                catch (Exception ex)
                {
                    result = new(null, $"Não foi possível aplicar a alteração. {ex.Message}");
                }
                control.Complete(result, _queue.ContainsKey(control));
            }
        }
        _writing = false;
        if (SelectedProfile != null) SetSelection(SelectedProfile);
        Notify(nameof(CanUseProfiles));
    }

    public async Task CloseAsync()
    {
        if (_closing) return;
        _closing = true;
        NotifyState();
        await _scan;
        await _application;
        await _worker;
        foreach (var device in _devices) device.Dispose();
        _devices = [];
    }
}
