using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using DisplayControl.Core;
using DisplayControl.Windows;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

namespace DisplayControl.App;

public partial class App : Application
{
    private PanelViewModel _panel = null!;
    private MainWindow? _window;
    private Forms.NotifyIcon? _tray;
    private Forms.ContextMenuStrip? _menu;
    private Forms.ToolStripMenuItem _profiles = null!;
    private ProfileCatalog _catalog = null!;
    private Icon? _icon;
    private readonly DispatcherTimer _rescan = new() { Interval = TimeSpan.FromMilliseconds(850) };
    private readonly DispatcherTimer _release = new() { Interval = TimeSpan.FromSeconds(45) };
    private EventWaitHandle? _show;
    private RegisteredWaitHandle? _listener;
    private bool _exiting, _demo, _dirty = true, _quickApplying;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _demo = e.Args.Contains("--demo", StringComparer.OrdinalIgnoreCase);
        bool background = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset,
            _demo ? @"Local\DisplayControl.Demo.Show" : @"Local\DisplayControl.Show", out bool first);
        if (!first)
        {
            if (!background) _show.Set();
            Shutdown();
            return;
        }

        _catalog = new ProfileCatalog(_demo);
        _catalog.Session.SaveFailed += Notify;
        _panel = new PanelViewModel(_demo ? new DemoSource() : new MonitorDetectionService(), _catalog.Session);
        _catalog.Changed += UpdateMenu;
        _listener = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) =>
            Dispatcher.InvokeAsync(OpenPanel), null, Timeout.Infinite, false);

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add("Abrir painel", null, (_, _) => OpenPanel());
        _profiles = new Forms.ToolStripMenuItem("Perfis");
        _menu.Items.Add(_profiles);
        UpdateMenu();
        _menu.Opening += (_, _) => _profiles.Enabled = !_quickApplying && _panel.CanUseProfiles;
        _menu.Items.Add("Atualizar monitores", null, (_, _) => OpenPanel(true));
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("Definições da barra de tarefas", null, (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true }); }
            catch (Exception ex) { Notify(ex.Message); }
        });
        if (!_demo)
        {
            var launch = new Forms.ToolStripMenuItem("Iniciar com o Windows");
            _menu.Items.Add(launch);
            _menu.Opening += (_, _) =>
            {
                try { launch.Checked = LoginLaunch.Enabled; }
                catch { launch.Enabled = false; }
            };
            launch.Click += (_, _) =>
            {
                try { LoginLaunch.Enabled = !launch.Checked; }
                catch (Exception ex) { Notify(ex.Message); }
            };
        }
        _menu.Items.Add("Sair", null, async (_, _) => await QuitAsync());
        _icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (Icon)System.Drawing.SystemIcons.Application.Clone();
        _tray = new Forms.NotifyIcon
        {
            Icon = _icon, ContextMenuStrip = _menu, Visible = true,
            Text = _demo ? "Display Control · Demonstração" : "Display Control"
        };
        _tray.MouseClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left) OpenPanel();
        };
        _release.Tick += (_, _) =>
        {
            _release.Stop();
            if (_window is not { IsVisible: false } window || window.Editing) return;
            window.Exiting = true;
            window.Close();
            _window = null;
        };
        _rescan.Tick += Rescan;
        SystemEvents.DisplaySettingsChanged += ScreensChanged;
        SystemEvents.PowerModeChanged += PowerChanged;
        SystemEvents.UserPreferenceChanged += PreferenceChanged;
        if (!background) OpenPanel();
        else if (_panel.HasPendingProfile) await Discover();
    }

    private void UpdateMenu()
    {
        while (_profiles.DropDownItems.Count > 0)
        {
            var old = _profiles.DropDownItems[0];
            _profiles.DropDownItems.RemoveAt(0);
            old.Dispose();
        }
        if (_catalog.Items.Length == 0)
            _profiles.DropDownItems.Add("Criar no painel…", null, (_, _) => OpenPanel());
        foreach (var item in _catalog.Items)
            _profiles.DropDownItems.Add(item.Name.Replace("&", "&&"), null, async (_, _) => await ApplyFromTray(item));
    }

    private void Notify(string message) =>
        _tray?.ShowBalloonTip(2200, "Display Control", message, Forms.ToolTipIcon.Info);

    private async Task ApplyFromTray(Profile profile)
    {
        if (_exiting || _quickApplying || !_panel.CanUseProfiles) return;
        _quickApplying = true;
        try
        {
            if (_dirty) await Discover();
            if (_exiting) return;
            if (!_panel.CanUseProfiles || _dirty)
            {
                Notify("Os monitores mudaram. Atualiza o painel e volta a tentar.");
                return;
            }
            await _panel.ApplyProfileAsync(profile);
            if (!_exiting) Notify(_panel.Feedback ?? "Verifica os valores no painel.");
        }
        finally { _quickApplying = false; }
    }

    private async Task Discover()
    {
        if (!_panel.Ready) return;
        _dirty = false;
        _rescan.Stop();
        await _panel.RefreshAsync();
        if (_panel.Monitors.Count == 0) _dirty = true;
    }

    private void OpenPanel() => OpenPanel(false);
    private async void OpenPanel(bool refresh)
    {
        if (_exiting) return;
        _release.Stop();
        if (_window == null)
        {
            _window = new MainWindow(_panel, _demo, _catalog);
            MainWindow = _window;
            _window.IsVisibleChanged += (_, args) =>
            {
                if (!(bool)args.NewValue && !_exiting) _release.Start();
            };
        }
        _window.Present();
        if (refresh || _dirty) await Discover();
    }

    private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e) =>
        Dispatcher.InvokeAsync(() =>
        {
            if (!_exiting && _window is { IsVisible: true } window)
            {
                window.UpdateAppearance();
                window.Place();
            }
        });

    private void PowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) ScreensChanged(sender, EventArgs.Empty);
    }

    private void ScreensChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() =>
        {
            if (_exiting) return;
            _dirty = true;
            _rescan.Stop();
            if (_window?.IsVisible == true || _panel.HasPendingProfile) _rescan.Start();
        });

    private async void Rescan(object? sender, EventArgs e)
    {
        if (!_panel.Ready) return;
        _rescan.Stop();
        if (_window?.IsVisible != true && !_panel.HasPendingProfile) return;
        _window?.Place();
        await Discover();
    }

    private async Task QuitAsync()
    {
        if (_exiting) return;
        _exiting = true;
        _rescan.Stop();
        _release.Stop();
        if (_window != null)
        {
            _window.Exiting = true;
            _window.Hide();
        }
        await _panel.CloseAsync();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= ScreensChanged;
        SystemEvents.PowerModeChanged -= PowerChanged;
        SystemEvents.UserPreferenceChanged -= PreferenceChanged;
        _listener?.Unregister(null);
        _show?.Dispose();
        _tray?.Dispose();
        _menu?.Dispose();
        _icon?.Dispose();
        base.OnExit(e);
    }
}

internal static class LoginLaunch
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "DisplayControl";
    private static string Command => $"\"{Environment.ProcessPath}\" --background";
    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return string.Equals(key?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (value) key.SetValue(Name, Command);
            else if (Enabled) key.DeleteValue(Name, false);
        }
    }
}
