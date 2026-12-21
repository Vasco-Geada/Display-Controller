using DisplayControl.Core;
using Xunit;
using static DisplayControl.Core.Feature;

namespace DisplayControl.Tests;

public sealed class PanelTests
{
    private sealed class Screen(bool primary, params Setting[] settings) : IMonitor
    {
        public MonitorInfo Info { get; } = new("Monitor", "Simulação", primary);
        public IReadOnlyList<Setting> Settings => settings;
        public List<(Feature, int)> Calls { get; } = [];
        public Func<Feature, int, WriteResult> Handler { get; set; } = (_, value) => new(value);
        public bool Disposed { get; private set; }

        public WriteResult Apply(Feature feature, int value)
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            Calls.Add((feature, value));
            return Handler(feature, value);
        }
        public void Dispose() => Disposed = true;
    }

    private sealed class Source(params IMonitor[] devices) : IMonitorSource
    {
        public IMonitor[] Devices { get; set; } = devices;
        public IReadOnlyList<IMonitor> Discover() => Devices;
    }

    private static Screen Standard(bool primary) => new(primary,
        new(Brightness, 30), new(Contrast, 48), new(Volume, 22), new(Feature.Temperature, 6500, [5000, 6500]));
    private static ControlViewModel Control(PanelViewModel vm, int monitor, int index) =>
        vm.Monitors[monitor].Controls[index];

    [Theory]
    [InlineData(0, 255, 50, 128)]
    [InlineData(10, 90, 0, 10)]
    [InlineData(10, 90, 50, 50)]
    [InlineData(20, 200, 150, 200)]
    [InlineData(20, 200, -2, 20)]
    public void PercentagesUseNativeRange(uint min, uint max, int percent, uint expected)
    {
        var range = new Scale(min, max);
        Assert.Equal(expected, range.FromPercent(percent));
        Assert.Equal(Math.Clamp(percent, 0, 100), range.ToPercent(expected));
    }

    [Fact]
    public void RejectsInvalidRange()
    {
        Assert.False(new Scale(10, 10).Includes(10));
        Assert.Throws<InvalidOperationException>(() => new Scale(10, 5).FromPercent(30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Scale(5, 95).ToPercent(4));
    }

    [Fact]
    public void TemperatureUsesEnumeratedCodesAndMask()
    {
        Assert.Equal(new[] { 4000, 6500, 11500 }, Core.Temperature.Available(0x85));
        Assert.Equal(0u, Core.Temperature.ToCode(5100));
        Assert.Equal(0, Core.Temperature.FromCode(9));
        foreach (int k in Core.Temperature.Available(255))
            Assert.Equal(k, Core.Temperature.FromCode(Core.Temperature.ToCode(k)));
    }

    [Fact]
    public async Task DiscoveryIsReadOnlyAndPrimaryIsFirst()
    {
        var a = Standard(false);
        var b = Standard(true);
        var panel = new PanelViewModel(new Source(a, b));
        await panel.RefreshAsync();
        Assert.True(panel.Monitors[0].Info.Primary);
        Assert.False(panel.Sync);
        panel.Sync = true;
        await panel.WhenIdle;
        Assert.Empty(a.Calls);
        Assert.Empty(b.Calls);
        await panel.CloseAsync();
        Assert.True(a.Disposed && b.Disposed);
    }

    [Fact]
    public async Task SliderBurstsCoalesceAndStayLocal()
    {
        var a = Standard(true);
        var b = Standard(false);
        var panel = new PanelViewModel(new Source(a, b));
        await panel.RefreshAsync();
        var c = Control(panel, 0, 0);
        c.Value = 40;
        c.Value = 65;
        c.Value = 82;
        await panel.WhenIdle;
        Assert.Equal((Brightness, 82), Assert.Single(a.Calls));
        Assert.Empty(b.Calls);
        Assert.False(c.Pending);
    }

    [Fact]
    public async Task SyncOnlySharesMatchingControls()
    {
        var a = Standard(true);
        var b = Standard(false);
        var c = new Screen(false, new Setting(Brightness, 70));
        var panel = new PanelViewModel(new Source(a, b, c));
        await panel.RefreshAsync();
        panel.Sync = true;
        Control(panel, 0, 0).Value = 15;
        Control(panel, 0, 1).Value = 36;
        Control(panel, 0, 2).Value = 82;
        Control(panel, 0, 3).Value = 5000;
        await panel.WhenIdle;
        Assert.Equal(4, a.Calls.Count);
        Assert.Equal(new[] { (Brightness, 15), (Contrast, 36) }, b.Calls);
        Assert.Equal((Brightness, 15), Assert.Single(c.Calls));
        Assert.Equal(36, Control(panel, 1, 1).Value);
        Assert.Equal(22, Control(panel, 1, 2).Value);
    }

    [Fact]
    public async Task UnsupportedValuesNeverReachDevice()
    {
        var a = Standard(true);
        var panel = new PanelViewModel(new Source(a, new Screen(false)));
        await panel.RefreshAsync();
        panel.Sync = true;
        Assert.False(panel.CanSync);
        Assert.False(panel.Sync);
        Control(panel, 0, 3).Value = 7100;
        Control(panel, 0, 0).Value = -1;
        await panel.WhenIdle;
        Assert.Empty(a.Calls);
    }

    [Fact]
    public async Task FailureIsLocalAndReadbackWins()
    {
        var a = Standard(true);
        var b = Standard(false);
        var panel = new PanelViewModel(new Source(a, b));
        await panel.RefreshAsync();
        a.Handler = (_, _) => throw new IOException("Desligado");
        b.Handler = (_, _) => new(59);
        panel.Sync = true;
        Control(panel, 0, 0).Value = 60;
        await panel.WhenIdle;
        Assert.Equal(30, Control(panel, 0, 0).Value);
        Assert.Contains("Desligado", Control(panel, 0, 0).Warning);
        Assert.Equal(59, Control(panel, 1, 0).Value);
    }

    [Fact]
    public async Task RescanWaitsForWritesAndIgnoresOldControls()
    {
        var a = Standard(true);
        var source = new Source(a);
        var panel = new PanelViewModel(source);
        await panel.RefreshAsync();
        var old = Control(panel, 0, 1);
        old.Value = 17;
        source.Devices = [];
        await panel.RefreshAsync();
        old.Value = 15;
        await panel.WhenIdle;
        Assert.Equal((Contrast, 17), Assert.Single(a.Calls));
        Assert.True(a.Disposed);
        Assert.Empty(panel.Monitors);
        Assert.NotNull(panel.Message);
    }

    [Fact]
    public async Task ClosingDrainsChanges()
    {
        var a = Standard(true);
        var panel = new PanelViewModel(new Source(a));
        await panel.RefreshAsync();
        Control(panel, 0, 1).Value = 60;
        await panel.CloseAsync();
        Assert.True(a.Disposed);
        Assert.Equal((Contrast, 60), Assert.Single(a.Calls));
    }

    [Fact]
    public async Task UnconfirmedWriteKeepsPreviousReading()
    {
        var a = Standard(true);
        var panel = new PanelViewModel(new Source(a));
        await panel.RefreshAsync();
        a.Handler = (_, _) => new(null, "Sem confirmação");
        var c = Control(panel, 0, 0);
        c.Value = 42;
        await panel.WhenIdle;
        Assert.Equal(30, c.Value);
        Assert.Equal("Sem confirmação", c.Warning);
    }

    [Fact]
    public async Task LaterChangeWinsWhenDeviceIsBusy()
    {
        var a = Standard(true);
        var panel = new PanelViewModel(new Source(a));
        await panel.RefreshAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        a.Handler = (_, value) =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
            return new(value);
        };
        var c = Control(panel, 0, 0);
        c.Value = 41;
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        c.Value = 81;
        release.Set();
        await panel.WhenIdle;
        Assert.Equal(81, c.Value);
        Assert.Equal(2, a.Calls.Count);
        Assert.Null(c.Warning);
    }
}
