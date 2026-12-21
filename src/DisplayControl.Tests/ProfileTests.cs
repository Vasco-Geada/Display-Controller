using DisplayControl.Core;
using Xunit;
using static DisplayControl.Core.Feature;

namespace DisplayControl.Tests;

public sealed class ProfileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string FileName => Path.Combine(_folder, "profiles.json");
    private ProfileStore Store => new(FileName);
    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private sealed class Screen(string key, int brightness, bool primary = false) : IMonitor
    {
        public MonitorInfo Info { get; } = new("Mesmo modelo", "Ligação", primary, DeviceKey: key);
        public IReadOnlyList<Setting> Settings { get; init; } =
            [new(Brightness, brightness), new(Contrast, 72), new(Volume, 18), new(Feature.Temperature, 6500, [5000,6500])];
        public List<(Feature, int)> Calls { get; } = [];
        public bool Disposed { get; private set; }
        public bool Fail { get; init; }
        public WriteResult Apply(Feature feature, int value)
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            Calls.Add((feature, value));
            if (Fail) throw new IOException("Desligado");
            return new(value);
        }
        public void Dispose() => Disposed = true;
    }

    private sealed class Source(Screen[] screens) : IMonitorSource
    {
        public IReadOnlyList<IMonitor> Discover() => screens;
    }
    private static async Task<PanelViewModel> Connect(params Screen[] screens)
    {
        var vm = new PanelViewModel(new Source(screens));
        await vm.RefreshAsync();
        return vm;
    }

    private static Profile Preset(string name) =>
        new(name, [new("left", "A", new() { [Brightness] = 50, [Contrast] = 74 })]);

    [Fact]
    public async Task PersistsAndRestoresDifferentValuesAcrossReorderingWithSync()
    {
        var before = await Connect(new("left", 10, true), new("right", 87));
        Store.Save([before.Capture("  À noite  ")]);
        await before.CloseAsync();
        var left = new Screen("LEFT", 52);
        var right = new Screen("right", 47, true);
        var after = await Connect(right, left);
        after.Sync = true;
        var saved = Assert.Single(Store.Load());
        Assert.Equal("À noite", saved.Name);
        Assert.Contains("Brilho 87%", saved.Summary);
        await after.ApplyProfileAsync(saved);
        Assert.Equal(87, after.Monitors[0].Controls[0].Value);
        Assert.Equal(10, after.Monitors[1].Controls[0].Value);
        Assert.Equal((Feature.Temperature, 6500), left.Calls.First());
        Assert.Contains((Volume, 18), right.Calls);
        Assert.True(after.Sync);
    }

    [Fact]
    public async Task MissingAndIncompatibleSettingsAreSkipped()
    {
        var before = await Connect(new("left", 10, true), new("right", 87));
        var profile = before.Capture("Dia");
        var left = new Screen("left", 44) { Settings = [new(Brightness, 44), new(Feature.Temperature, 7500, [5000,7500])] };
        var newScreen = new Screen("different", 7);
        var after = await Connect(left, newScreen);
        await after.ApplyProfileAsync(profile);
        Assert.Equal((Brightness, 10), Assert.Single(left.Calls));
        Assert.Empty(newScreen.Calls);
        Assert.Contains("7 indisponíveis", after.Feedback);
    }

    [Fact]
    public async Task AmbiguousIdsNeverReceiveSettings()
    {
        var left = new Screen("left", 20);
        var right = new Screen("LEFT", 30);
        var panel = await Connect(left, right);
        Assert.Throws<InvalidOperationException>(() => panel.Capture("A"));
        await panel.ApplyProfileAsync(Preset("A"));
        Assert.Empty(left.Calls);
        Assert.Empty(right.Calls);
    }

    [Fact]
    public async Task FailureDoesNotStopRemainingScreens()
    {
        var before = await Connect(new("left", 10), new("right", 40));
        var bad = new Screen("left", 45) { Fail = true };
        var good = new Screen("right", 30);
        var panel = await Connect(bad, good);
        await panel.ApplyProfileAsync(before.Capture("Jogar"));
        Assert.Contains("4 por confirmar", panel.Feedback);
        Assert.Equal(45, panel.Monitors[0].Controls[0].Value);
        Assert.Equal(40, panel.Monitors[1].Controls[0].Value);
        Assert.Throws<InvalidOperationException>(() => panel.Capture("X"));
    }

    [Fact]
    public async Task NoCaptureWhileWriting()
    {
        var panel = await Connect(new Screen("left", 55));
        panel.Monitors[0].Controls[1].Value = 15;
        Assert.False(panel.CanUseProfiles);
        Assert.Throws<InvalidOperationException>(() => panel.Capture("X"));
        await panel.WhenIdle;
        Assert.Equal(15, panel.Capture("X").Screens[0].Values[Contrast]);
    }

    [Fact]
    public async Task CloseWaitsForRestore()
    {
        var screen = new Screen("left", 20);
        var vm = await Connect(screen);
        var pending = vm.ApplyProfileAsync(Preset("A"));
        await vm.CloseAsync();
        await pending;
        Assert.Equal(2, screen.Calls.Count);
        Assert.True(screen.Disposed);
    }

    [Fact]
    public void StoreMaintainsBackupAndSupportsDelete()
    {
        Assert.Empty(Store.Load());
        Store.Save([Preset("Inicial")]);
        Store.Save([Preset("Atualizado")]);
        Assert.Equal("Inicial", new ProfileStore(FileName + ".bak").Load().Single().Name);
        Assert.Equal("Atualizado", Store.Load().Single().Name);
        Store.Save([]);
        Assert.Empty(Store.Load());
    }

    [Fact]
    public void DuplicateNamesNeverOverwriteExistingFile()
    {
        Store.Save([Preset("A")]);
        Assert.Throws<InvalidDataException>(() => Store.Save([Preset("x"), Preset("X")]));
        Assert.Equal("A", Store.Load().Single().Name);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void InvalidSettingIsRejected(int value)
    {
        var profile = Preset("Mau");
        profile.Screens[0].Values[Contrast] = value;
        Assert.Throws<InvalidDataException>(() => Store.Save([profile]));
        Assert.False(File.Exists(FileName));
    }

    [Fact]
    public void MalformedDataIsPreserved()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FileName, "{");
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => Store.Load());
        Assert.Equal("{", File.ReadAllText(FileName));
    }

    [Fact]
    public async Task SyncSkipsUnchangedPeer()
    {
        var left = new Screen("left", 10);
        var right = new Screen("right", 55);
        var vm = await Connect(left, right);
        vm.Sync = true;
        vm.Monitors[0].Controls[0].Value = 55;
        await vm.WhenIdle;
        Assert.Single(left.Calls);
        Assert.Empty(right.Calls);
    }

    [Fact]
    public async Task SelectionCanBeReappliedAfterManualAdjustment()
    {
        var monitor = new Screen("left", 60);
        var panel = await Connect(monitor);
        var day = Preset("Dia");
        Assert.Null(panel.SelectedProfile);
        await panel.ApplyProfileAsync(day);
        Assert.Same(day, panel.SelectedProfile);
        Assert.True(panel.MatchesSelection);
        panel.Monitors[0].Controls[0].Value = 15;
        await panel.WhenIdle;
        Assert.False(panel.MatchesSelection);
        Assert.Same(day, panel.SelectedProfile);
        await panel.ApplyProfileAsync(day);
        Assert.True(panel.MatchesSelection);
        Assert.Equal(50, panel.Monitors[0].Controls[0].Value);
    }

    [Fact]
    public async Task EditPersistsNewNameAndValuesTogetherWithoutApplyingAgain()
    {
        var left = new Screen("left", 60);
        var right = new Screen("right", 35);
        var panel = await Connect(left, right);
        var old = panel.Capture("Dia");
        Store.Save([old]);
        panel.Monitors[0].Controls[0].Value = 26;
        panel.Monitors[1].Controls[1].Value = 43;
        await panel.WhenIdle;
        var updated = panel.Capture("Noite", old);
        Store.Save([updated]);
        panel.SetSelection(updated);
        var saved = Assert.Single(Store.Load());
        Assert.Equal("Noite", saved.Name);
        Assert.Equal(26, saved.Screens[0].Values[Brightness]);
        Assert.Equal(43, saved.Screens[1].Values[Contrast]);
        Assert.Equal(60, old.Screens[0].Values[Brightness]);
        Assert.Equal(72, old.Screens[1].Values[Contrast]);
        Assert.Single(left.Calls);
        Assert.Single(right.Calls);
        Assert.True(panel.MatchesSelection);
    }

    [Fact]
    public async Task EditPreservesDisconnectedDevicesAndUnavailableSettings()
    {
        var original = await Connect(new("left", 46), new("right", 56));
        var existing = original.Capture("Dia");
        var one = await Connect(new Screen("LEFT", 12) { Settings = [new(Brightness, 12)] });
        var updated = one.Capture("Dia 2", existing);
        Assert.Equal(2, updated.Screens.Length);
        Assert.Equal(12, updated.Screens[0].Values[Brightness]);
        Assert.Equal(72, updated.Screens[0].Values[Contrast]);
        Assert.Equal(56, updated.Screens[1].Values[Brightness]);
        Assert.Equal(46, existing.Screens[0].Values[Brightness]);
    }

    [Fact]
    public async Task ClearingSelectionNeverWritesToTheDisplay()
    {
        var monitor = new Screen("left", 60);
        var panel = await Connect(monitor);
        panel.SetSelection(panel.Capture("Dia"));
        panel.SetSelection(null);
        Assert.Null(panel.SelectedProfile);
        Assert.False(panel.MatchesSelection);
        Assert.Empty(monitor.Calls);
    }

    [Fact]
    public async Task RestartAppliesLastSelectedPresetAndKeepsUnsavedChangesOutOfIt()
    {
        var day = Preset("Dia");
        var night = Preset("À noite");
        night.Screens[0].Values[Brightness] = 18;
        Store.Save([day, night]);
        var old = new PanelViewModel(new Source([new Screen("left", 60)]),
            new ProfileSession(_folder, false, Store.Load()));
        await old.RefreshAsync();
        Assert.Null(old.SelectedProfile);
        await old.ApplyProfileAsync(day);
        await old.ApplyProfileAsync(night);
        old.Monitors[0].Controls[0].Value = 80;
        await old.WhenIdle;
        await old.CloseAsync();

        var monitor = new Screen("left", 80);
        var reopened = new PanelViewModel(new Source([monitor]), new ProfileSession(_folder, false, Store.Load()));
        Assert.True(reopened.HasPendingProfile);
        await reopened.RefreshAsync();
        Assert.Equal("À noite", reopened.SelectedProfile?.Name);
        Assert.True(reopened.MatchesSelection);
        Assert.Equal(18, reopened.Monitors[0].Controls[0].Value);
        Assert.Contains((Brightness, 18), monitor.Calls);
        Assert.False(reopened.HasPendingProfile);
        Assert.False(File.Exists(FileName + ".bak"));
        await reopened.CloseAsync();
    }

    [Fact]
    public async Task SavingRenamingAndDeletingUpdatesPreferenceImmediately()
    {
        var vm = new PanelViewModel(new Source([new Screen("left", 45)]),
            new ProfileSession(_folder, false, []));
        await vm.RefreshAsync();
        var original = vm.Capture("Dia");
        vm.SetSelection(original);
        Assert.Same(original, new ProfileSession(_folder, false, [original]).Last);
        var updated = vm.Capture("Trabalho", original);
        vm.SetSelection(updated);
        Assert.Same(updated, new ProfileSession(_folder, false, [updated]).Last);
        vm.SetSelection(null);
        Assert.Null(new ProfileSession(_folder, false, [updated]).Last);
    }

    [Fact]
    public void DemoAndHardwareSelectionsAreIndependent()
    {
        Profile[] items = [Preset("Dia"), Preset("Noite")];
        new ProfileSession(_folder, false, items).Remember(items[0]);
        new ProfileSession(_folder, true, items).Remember(items[1]);
        Assert.Same(items[0], new ProfileSession(_folder, false, items).Last);
        Assert.Same(items[1], new ProfileSession(_folder, true, items).Last);
    }

    [Fact]
    public async Task MissingOrCorruptPreferenceNeverAppliesAnArbitraryProfile()
    {
        var other = Preset("Outro");
        new ProfileSession(_folder, false, [other]).Remember(other);
        var monitor = new Screen("left", 25);
        var vm = new PanelViewModel(new Source([monitor]), new ProfileSession(_folder, false, [Preset("A")]));
        await vm.RefreshAsync();
        Assert.Empty(monitor.Calls);
        Assert.Null(vm.SelectedProfile);
        File.WriteAllText(Path.Combine(_folder, "last-profile.json"), "{");
        Assert.Null(new ProfileSession(_folder, false, [other]).Last);
    }

    private sealed class DelayedSource : IMonitorSource
    {
        public Screen[] Devices { get; set; } = [];
        public IReadOnlyList<IMonitor> Discover() => Devices;
    }

    [Fact]
    public async Task RestoreWaitsForDetectionAndDoesNotRunOnEveryRefresh()
    {
        var preset = Preset("A");
        var session = new ProfileSession(_folder, false, [preset]);
        session.Remember(preset);
        var source = new DelayedSource();
        var vm = new PanelViewModel(source, session);
        await vm.RefreshAsync();
        Assert.True(vm.HasPendingProfile);
        var monitor = new Screen("left", 60);
        source.Devices = [monitor];
        await vm.RefreshAsync();
        Assert.Equal(2, monitor.Calls.Count);
        var refreshed = new Screen("left", 15);
        source.Devices = [refreshed];
        await vm.RefreshAsync();
        Assert.Empty(refreshed.Calls);
        Assert.Equal(15, vm.Monitors[0].Controls[0].Value);
    }
}
