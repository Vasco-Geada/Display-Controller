using System.Collections.Generic;
using DisplayControl.Core;

namespace DisplayControl.App;

// Separate in-memory devices. No monitor APIs are called in demo mode.
internal sealed class DemoSource : IMonitorSource
{
    private readonly DemoMonitor[] _monitors =
    [
        new(new("Monitor de trabalho", "Ecrã 1  ·  Simulação", true, DeviceKey: "demo-1"),
            [new(Feature.Brightness, 72), new(Feature.Contrast, 58), new(Feature.Volume, 24),
             new(Feature.Temperature, 6500, new[] { 5000, 6500, 7500, 9300 })]),
        new(new("Monitor secundário", "Ecrã 2  ·  Simulação", false, DeviceKey: "demo-2"),
            [new(Feature.Brightness, 43), new(Feature.Contrast, 69)])
    ];

    public IReadOnlyList<IMonitor> Discover() => _monitors;

    private sealed class DemoMonitor(MonitorInfo info, List<Setting> settings) : IMonitor
    {
        public MonitorInfo Info => info;
        public IReadOnlyList<Setting> Settings => settings;
        public WriteResult Apply(Feature feature, int value)
        {
            int index = settings.FindIndex(s => s.Feature == feature);
            settings[index] = settings[index] with { Value = value };
            return new(value);
        }
        public void Dispose() { }
    }
}
