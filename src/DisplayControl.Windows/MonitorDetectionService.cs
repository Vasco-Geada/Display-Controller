using System.ComponentModel;
using System.Runtime.InteropServices;
using DisplayControl.Core;
using static DisplayControl.Windows.Interop.User32Native;
using static DisplayControl.Windows.Interop.Dxva2Native;
using DisplayControl.Windows.Interop;

namespace DisplayControl.Windows;

public sealed class MonitorDetectionService : IMonitorSource
{
    public IReadOnlyList<IMonitor> Discover()
    {
        var logical = new List<nint>();
        if (!EnumDisplayMonitors(0, 0, (h, _, _, _) => { logical.Add(h); return true; }, 0))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        var names = GetNames();
        var devices = new List<IMonitor>();
        try
        {
            foreach (var h in logical)
            {
                var info = new Info { Size = Marshal.SizeOf<Info>() };
                bool known = GetMonitorInfo(h, ref info);
                string device = known ? info.Device : "";
                names.TryGetValue(device, out var identity);
                var screen = known ? device.Replace(@"\\.\DISPLAY", "Ecrã ") : "Ecrã";
                var primary = (info.Flags & 1) != 0;
                var physical = Open(h);
                // Do not assume a one-to-one mapping between cloned outputs and EDID names.
                if (physical.Length > 1) identity = default;
                string details = string.IsNullOrEmpty(identity.Pnp) ? screen : $"{screen}  ·  {identity.Pnp}";
                if (physical.Length == 0)
                {
                    devices.Add(new Unavailable(new(identity.Name ?? "Monitor", details, primary,
                        "O Windows não disponibilizou um identificador físico para este ecrã.")));
                    continue;
                }

                for (int i = 0; i < physical.Length; i++)
                {
                    var (handle, description) = physical[i];
                    string name = identity.Name ?? (string.IsNullOrWhiteSpace(description) ? "Monitor" : description);
                    var item = new MonitorInfo(name, physical.Length > 1 ? $"{details}  ·  {i + 1}" : details, primary, DeviceKey: identity.Key);
                    try { devices.Add(new DdcCiMonitor(handle, item)); }
                    catch (Exception ex)
                    {
                        handle.Dispose();
                        devices.Add(new Unavailable(item with { Note = $"Falha ao consultar o monitor. {ex.Message}" }));
                    }
                }
            }
            return devices;
        }
        catch
        {
            foreach (var display in devices) display.Dispose();
            throw;
        }
    }

    private static (PhysicalHandle, string)[] Open(nint logical)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(logical, out uint count) || count == 0) return [];
        var output = new Physical[count];
        if (!GetPhysicalMonitorsFromHMONITOR(logical, count, output)) return [];
        return output.Select(p => (new PhysicalHandle(p.Handle), p.Description)).ToArray();
    }

    private static Dictionary<string, (string? Name, string? Pnp, string? Key)> GetNames()
    {
        const uint active = 2;
        var names = new Dictionary<string, (string?, string?, string?)>(StringComparer.OrdinalIgnoreCase);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (GetDisplayConfigBufferSizes(active, out var n, out var m) != 0) break;
            var paths = new PathInfo[n];
            var modes = new ModeInfo[m];
            int status = QueryDisplayConfig(active, ref n, paths, ref m, modes, 0);
            if (status == 122) continue; // Topology changed between sizing and enumeration.
            if (status != 0) break;
            foreach (var path in paths.Take((int)n))
            {
                var source = new SourceName { Header = new Header { Type = 1, Size = (uint)Marshal.SizeOf<SourceName>(),
                    Adapter = path.SourceAdapter, Id = path.SourceId } };
                var target = new TargetName { Header = new Header { Type = 2, Size = (uint)Marshal.SizeOf<TargetName>(),
                    Adapter = path.TargetAdapter, Id = path.TargetId } };
                if (GetSource(ref source) != 0 || GetTarget(ref target) != 0) continue;
                string? code = target.DevicePath?.Split('#').ElementAtOrDefault(1);
                string? model = string.IsNullOrWhiteSpace(target.Friendly) ? null : target.Friendly.Trim();
                if (!names.TryAdd(source.Device, (model, code, target.DevicePath))) names[source.Device] = default;
            }
            break;
        }
        return names;
    }

    private sealed class Unavailable(MonitorInfo info) : IMonitor
    {
        public MonitorInfo Info => info;
        public IReadOnlyList<Setting> Settings => [];
        public WriteResult Apply(Feature feature, int value) => new(null, info.Note);
        public void Dispose() { }
    }
}
