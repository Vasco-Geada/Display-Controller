using System.Runtime.InteropServices;
using DisplayControl.Core;
using DisplayControl.Windows.Interop;
using static DisplayControl.Windows.Interop.Dxva2Native;

namespace DisplayControl.Windows;

internal sealed class DdcCiMonitor : IMonitor
{
    private readonly PhysicalHandle _handle;
    private readonly Dictionary<Feature, Channel> _channels = [];
    private readonly record struct Channel(Scale Scale, byte? Vcp);
    public MonitorInfo Info { get; }
    public IReadOnlyList<Setting> Settings { get; }

    internal DdcCiMonitor(PhysicalHandle handle, MonitorInfo info)
    {
        _handle = handle;
        var settings = new List<Setting>();
        bool capsOk = GetMonitorCapabilities(handle, out uint caps, out uint temperatures);
        Probe(Feature.Brightness, 0x10, settings);
        Probe(Feature.Contrast, 0x12, settings);
        Probe(Feature.Volume, 0x62, settings);
        if (capsOk && (caps & 8) != 0 && GetMonitorColorTemperature(handle, out uint code))
        {
            var options = Temperature.Available(temperatures);
            int current = Temperature.FromCode(code);
            if (options.Length > 1 && options.Contains(current))
                settings.Add(new(Feature.Temperature, current, options));
        }

        string? note = settings.Count == 0 ? "Sem resposta útil. Ativa DDC/CI no menu do monitor e volta a procurar."
            : (!_channels.ContainsKey(Feature.Brightness), !_channels.ContainsKey(Feature.Contrast)) switch
            {
                (true, true) => "Brilho e contraste indisponíveis neste modo.",
                (true, false) => "Brilho indisponível neste modo.",
                (false, true) => "Contraste indisponível neste modo.",
                _ => null
            };
        Info = info with { Note = note };
        Settings = settings;
    }

    private void Probe(Feature feature, byte code, List<Setting> settings)
    {
        // Some displays omit the capability flags but answer a direct read.
        byte? vcp = feature == Feature.Volume ? code : null;
        if (!Read(feature, vcp, out var scale, out var value))
        {
            if (vcp.HasValue || !Read(feature, code, out scale, out value)) return;
            vcp = code;
        }
        _channels.Add(feature, new(scale, vcp));
        settings.Add(new(feature, scale.ToPercent(value)));
    }

    private bool Read(Feature feature, byte? vcp, out Scale scale, out uint current)
    {
        uint min = 0, max;
        bool ok;
        if (vcp is byte code)
        {
            ok = GetVCPFeatureAndVCPFeatureReply(_handle, code, out uint type, out current, out max)
                && type == 1; // MC_SET_PARAMETER
            // 0xFE and 0xFF may have special audio semantics in MCCS.
            if (feature == Feature.Volume && max >= 254) ok = false;
        }
        else if (feature == Feature.Brightness)
            ok = GetMonitorBrightness(_handle, out min, out current, out max);
        else
            ok = GetMonitorContrast(_handle, out min, out current, out max);

        scale = new(min, max);
        return ok && scale.Includes(current);
    }

    public WriteResult Restore(Feature feature, int value)
    {
        // A hardware button may have changed the value since the panel was opened.
        // Query just this setting and avoid a write when the hardware already agrees.
        if (feature == Feature.Temperature)
        {
            if (GetMonitorColorTemperature(_handle, out var current) && Temperature.FromCode(current) == value)
                return new(value);
        }
        else if (_channels.TryGetValue(feature, out var channel)
                 && Read(feature, channel.Vcp, out var scale, out var raw))
        {
            _channels[feature] = channel with { Scale = scale };
            if (scale.ToPercent(raw) == value) return new(value);
        }
        return Apply(feature, value);
    }

    public WriteResult Apply(Feature feature, int value)
    {
        if (!Settings.Any(s => s.Feature == feature && s.Accepts(value)))
            return new(null, "Valor indisponível neste monitor.");
        if (feature == Feature.Temperature)
        {
            if (!SetMonitorColorTemperature(_handle, Temperature.ToCode(value))) return Failure();
            Thread.Sleep(120);
            if (GetMonitorColorTemperature(_handle, out var code))
            {
                var actual = Temperature.FromCode(code);
                if (Settings.Any(s => s.Feature == feature && s.Accepts(actual)))
                    return new(actual, actual == value ? null : "O monitor selecionou outra temperatura.");
            }
            return Unverified();
        }

        var channel = _channels[feature];
        uint raw = channel.Scale.FromPercent(value);
        bool applied = channel.Vcp is byte codeVcp ? SetVCPFeature(_handle, codeVcp, raw)
            : feature == Feature.Brightness ? SetMonitorBrightness(_handle, raw) : SetMonitorContrast(_handle, raw);
        if (!applied) return Failure();

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Thread.Sleep(attempt == 0 ? 50 : 130);
            if (!Read(feature, channel.Vcp, out var scale, out uint actual)) continue;
            if (actual != raw && attempt == 0) continue;
            _channels[feature] = channel with { Scale = scale };
            return new(scale.ToPercent(actual), actual == raw ? null : "O monitor devolveu um valor diferente.");
        }
        return Unverified();
    }

    private static WriteResult Failure() =>
        new(null, $"Comando recusado pelo monitor (erro {Marshal.GetLastWin32Error()}). Atualiza a lista.");
    private static WriteResult Unverified() =>
        new(null, "Sem confirmação. É apresentado o último valor confirmado. Atualiza a lista.");
    public void Dispose() => _handle.Dispose();
}
