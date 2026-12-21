# Display Control

![Platform](https://img.shields.io/badge/Platform-Windows%2011-0078D4?style=flat-square&logo=windows)
![Language](https://img.shields.io/badge/Language-C%23-512BD4?style=flat-square&logo=csharp)
![Framework](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![UI](https://img.shields.io/badge/UI-WPF-0078D4?style=flat-square)
![Version](https://img.shields.io/badge/Version-0.2.2-blue?style=flat-square)
![Tests](https://img.shields.io/badge/Tests-37%20Passed-brightgreen?style=flat-square)

## Download

[![Download Installer](https://img.shields.io/badge/Download-Windows%20Installer-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/Vasco-Geada/DisplayControl/releases/download/v0.2.2-installer/DisplayControl-Setup-0.2.2-x64.exe)
[![Download Portable](https://img.shields.io/badge/Download-Portable%20Version-2EA44F?style=for-the-badge&logo=files&logoColor=white)](https://github.com/Vasco-Geada/DisplayControl/releases/download/v0.2.2-portable/DisplayControl-Portable-0.2.2-x64.zip)

| Edition | Recommended for |
| --- | --- |
| Windows Installer | Regular use and Windows integration |
| Portable Version | Quick access without installation |

[View all releases](https://github.com/Vasco-Geada/DisplayControl/releases)

**Display Control** is a lightweight desktop application for Windows 11 that allows users to manage multiple monitors through a single, accessible interface.

Built with C#, .NET 10 and WPF, the application communicates directly with compatible monitors using the DDC/CI protocol, allowing users to adjust their physical display settings without navigating through individual monitor menus.

Display Control is designed to simplify everyday monitor management, particularly for users with multi-monitor setups who frequently switch between different display configurations.

---

## Table of Contents

- [Features](#features)
- [User Interface](#user-interface)
- [How It Works](#how-it-works)
- [Requirements](#requirements)
- [Installation](#installation)
- [Usage](#usage)
- [Custom Profiles](#custom-profiles)
- [Project Architecture](#project-architecture)
- [Development](#development)
- [Testing](#testing)
- [Performance](#performance)
- [Compatibility and Limitations](#compatibility-and-limitations)
- [Troubleshooting](#troubleshooting)
- [Technologies](#technologies)

---

## Features

### Monitor Management

- Automatic detection of connected monitors.
- Monitor identification through Windows Display APIs.
- Independent control of each monitor.
- Automatic detection of supported monitor capabilities.
- Automatic handling of monitor connection and disconnection events.
- Manual monitor refresh.
- Hardware value verification after applying changes.

### Display Settings

| Feature | Availability |
| --- | --- |
| Brightness | Supported on compatible monitors |
| Contrast | Supported on compatible monitors |
| Volume | Hardware dependent |
| Color temperature | Hardware dependent |
| Multi-monitor synchronization | Available |
| Custom profiles | Available |
| Automatic profile restoration | Available |

### Windows Integration

- Native Windows desktop application.
- Windows 11-inspired interface.
- Automatic light and dark theme switching.
- System tray integration.
- Optional startup with Windows.
- Background execution.
- Single-instance management.
- High DPI support.

### Profile Management

- Create custom display profiles.
- Save individual settings for multiple monitors within a single profile.
- Edit and rename existing profiles.
- Delete profiles with confirmation.
- Apply profiles directly from a dropdown menu.
- Switch profiles from the system tray.
- Automatically restore the last selected profile on startup.
- Preserve settings for temporarily disconnected monitors.
- Local storage with automatic backup.

---

## User Interface

The application features a compact vertical panel positioned in the bottom-right corner of the primary monitor, inspired by the Windows 11 notification center and calendar.

The interface automatically adapts to the current Windows theme.

### Main Panel

The main panel displays all detected monitors and their available controls.

Each monitor is represented by an individual card containing its identification, supported settings and current hardware values.

<!-- Add main panel screenshots here -->

<!--
<p align="center">
  <img src="Screenshots/main-dark.png" width="350" alt="Dark mode">
  <img src="Screenshots/main-light.png" width="350" alt="Light mode">
</p>
-->

### Profile Management

The profile management interface allows users to create, select, update and delete display configurations.

Selecting a profile automatically applies its saved settings to all compatible connected monitors.

<!--
<p align="center">
  <img src="Screenshots/profiles.png" width="350" alt="Profile selection">
  <img src="Screenshots/edit-profile.png" width="350" alt="Profile editing">
</p>
-->

### System Tray

Display Control remains accessible through the Windows system tray, allowing users to quickly manage their monitors without keeping the main panel open.

The system tray provides access to:

- The main control panel.
- Saved profiles.
- Monitor detection and refresh.
- Windows taskbar settings.
- Startup preferences.
- Application shutdown.

<!--
<p align="center">
  <img src="Screenshots/system-tray.png" width="350" alt="System tray menu">
</p>
-->

> The current application interface is available in Portuguese (PT-PT).

---

## How It Works

### DDC/CI Communication

Display Control uses **DDC/CI (Display Data Channel Command Interface)** to communicate directly with compatible monitors.

This protocol allows the computer to read and modify hardware settings that are normally accessible through the monitor's physical buttons and On-Screen Display (OSD).

Changes made through Display Control are applied directly to the monitor's hardware settings.

### Monitor Detection

When the application starts, it uses Windows native APIs to:

1. Enumerate connected displays.
2. Identify the corresponding physical monitors.
3. Retrieve monitor names and device identifiers.
4. Detect supported hardware capabilities.
5. Retrieve current display settings.
6. Generate the available controls dynamically.
7. Restore the last selected profile, when available.

### Application Workflow

```mermaid
flowchart TD
    A[Application Startup] --> B[Monitor Detection]
    B --> C[Monitor Identification]
    C --> D[Capability Detection]
    D --> E[Read Hardware Settings]
    E --> F{Saved Profile Available?}
    F -->|Yes| G[Restore Profile]
    F -->|No| H[Display Control Panel]
    G --> H
    H --> I[User Interaction]
    I --> J[Process Commands]
    J --> K[Send DDC/CI Commands]
    K --> L[Verify Hardware Values]
    L --> M[Update Interface]
    M --> I
```

### Windows Native APIs

The application uses Platform Invocation Services (P/Invoke) to interact with native Windows libraries.

| Library | Responsibility |
| --- | --- |
| `User32.dll` | Display enumeration and identification |
| `Dxva2.dll` | Physical monitor communication and configuration |

Some of the main native functions used are:

| Function | Purpose |
| --- | --- |
| `EnumDisplayMonitors` | Enumerate connected displays |
| `GetMonitorInfo` | Retrieve display information |
| `QueryDisplayConfig` | Retrieve active display configurations |
| `DisplayConfigGetDeviceInfo` | Retrieve monitor identification |
| `GetPhysicalMonitorsFromHMONITOR` | Retrieve physical monitor handles |
| `GetMonitorCapabilities` | Detect supported capabilities |
| `GetMonitorBrightness` | Read brightness |
| `SetMonitorBrightness` | Modify brightness |
| `GetMonitorContrast` | Read contrast |
| `SetMonitorContrast` | Modify contrast |
| `GetVCPFeatureAndVCPFeatureReply` | Read VCP feature values |
| `SetVCPFeature` | Modify VCP feature values |
| `DestroyPhysicalMonitor` | Release physical monitor resources |

### VCP Codes

The application also uses Virtual Control Panel (VCP) codes defined by the Monitor Control Command Set (MCCS) standard.

| VCP Code | Feature |
| --- | --- |
| `0x10` | Brightness |
| `0x12` | Contrast |
| `0x62` | Audio volume |

Color temperature is managed through the Windows high-level monitor configuration API, using the temperature presets reported by each monitor.

### Hardware Value Normalization

Different monitors may expose different minimum and maximum hardware values.

Display Control converts these values into a standardized percentage range between 0 and 100.

For example, setting brightness to 50% may produce the following hardware values.

| Monitor | Hardware Range | Requested Brightness | Hardware Value |
| --- | --- | --- | --- |
| Monitor A | 0–100 | 50% | 50 |
| Monitor B | 0–255 | 50% | 128 |
| Monitor C | 10–90 | 50% | 50 |

This allows users to manage monitors from different manufacturers through a consistent interface.

The same percentage may produce different perceived brightness levels across monitors.

---

## Requirements

### System Requirements

- Windows 11 (64-bit).
- .NET 10 Desktop Runtime (x64).
- At least one compatible monitor.
- DDC/CI enabled on the monitor.

### Hardware Compatibility

The application is intended for external monitors connected through compatible display interfaces, including:

- HDMI
- DisplayPort
- USB-C with supported display communication

Compatibility depends on the monitor, graphics driver, connection type and any intermediate adapters.

### Installing the .NET Runtime

Download and install the .NET 10 Desktop Runtime for Windows x64 from the official Microsoft website.

[Download .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

To verify the installed runtimes, open PowerShell and execute:

```powershell
dotnet --list-runtimes
```

The output should include an entry similar to:

```text
Microsoft.WindowsDesktop.App 10.0.x
```

---

## Installation

Display Control provides two ways to run the application.

### Option 1 — Installer

The installer is recommended for regular use.

1. Download the project files.
2. Extract the downloaded archive.
3. Run `DisplayControl-Setup-0.2.2-x64.exe`.
4. Follow the installation wizard.
5. Launch Display Control from the Windows Start menu.

The installer includes:

- Per-user installation.
- Start menu shortcut.
- .NET Desktop Runtime detection.
- Uninstallation support.
- Preservation of existing user profiles.

The default installation directory is:

```text
%LOCALAPPDATA%\Programs\DisplayControl
```

Administrator privileges are not required for the application installation.

### Option 2 — Portable Version

The portable version allows users to run Display Control without installing it.

1. Download or clone the repository.
2. Open the `Portable Version` directory.
3. Run `DisplayControl.exe`.

Alternatively, open PowerShell in the repository's root directory and execute:

```powershell
& ".\Portable Version\DisplayControl.exe"
```

Keep all DLL and JSON files distributed with the executable in the same directory.

Both installation methods require the .NET 10 Desktop Runtime.

> The application and installer are currently unsigned. Windows may display an unknown publisher warning.

### Updating the Application

1. Right-click the Display Control system tray icon.
2. Select **Sair** (Exit).
3. Run the new installer or replace the portable application files.
4. Launch the updated application.

Existing profiles are preserved during updates.

---

## Usage

### Opening the Application

Once Display Control is running, click its icon in the Windows system tray to open the control panel.

The application automatically displays all detected monitors and their supported settings.

### Adjusting Monitor Settings

1. Open the main panel.
2. Locate the desired monitor.
3. Adjust the available sliders.
4. Wait for the application to confirm the hardware changes.

Each monitor can be configured independently.

A small indicator appears while a hardware operation is pending.

### Synchronizing Monitors

Enable the **Sincronizar monitores** (Synchronize monitors) option to apply brightness and contrast adjustments across compatible monitors.

Synchronization applies to:

- Brightness.
- Contrast.

Volume and color temperature remain independent.

Enabling synchronization preserves the existing settings until the next adjustment.

### Keyboard Shortcuts and Interactions

| Action | Behavior |
| --- | --- |
| Left-click the tray icon | Open the main panel |
| Right-click the tray icon | Open the context menu |
| `F5` | Refresh monitors and hardware values |
| `Esc` | Close the active editor or hide the panel |
| Click outside the panel | Hide the panel |
| Click the close button | Hide the panel |
| Arrow keys | Adjust the focused slider |
| Select Exit from the tray menu | Close the application completely |

### Starting with Windows

To automatically start Display Control when signing into Windows:

1. Right-click the system tray icon.
2. Enable **Iniciar com o Windows** (Start with Windows).

The application will start in the background and restore the last selected profile when available.

This feature is disabled by default.

---

## Custom Profiles

Custom profiles allow users to save and restore complete multi-monitor configurations.

Each profile stores the supported settings of each monitor independently.

### Example Profiles

| Profile | Monitor 1 Brightness | Monitor 1 Contrast | Monitor 2 Brightness | Monitor 2 Contrast |
| --- | --- | --- | --- | --- |
| Work | 70% | 60% | 65% | 55% |
| Gaming | 90% | 80% | 40% | 50% |
| Night | 25% | 45% | 15% | 40% |
| Cinema | 50% | 75% | 10% | 30% |

These values are illustrative examples. Users can create their own configurations.

### Creating a Profile

1. Adjust each monitor to the desired settings.
2. Click the **+** button in the Profiles section.
3. Enter a profile name.
4. Save the current configuration.

### Applying a Profile

Select a profile from the dropdown menu.

Display Control automatically applies the saved values to the corresponding monitors.

Profiles can also be applied directly from the system tray context menu.

### Editing a Profile

1. Select the profile.
2. Click the pencil icon.
3. Modify the profile name or monitor settings.
4. Click **Guardar Alterações** (Save Changes).

The application preserves previously saved settings for temporarily disconnected monitors.

### Deleting a Profile

1. Select the profile.
2. Click the pencil icon.
3. Click the red delete button.
4. Confirm the deletion.

### Automatic Profile Restoration

Display Control remembers the last selected profile and automatically restores it when the application starts.

This behavior also applies when the application starts automatically with Windows.

Manual adjustments do not overwrite saved profiles unless the user explicitly saves the changes.

### Local Storage

All profiles are stored locally under the current Windows user account.

```text
%LOCALAPPDATA%\DisplayControl\
```

| File | Purpose |
| --- | --- |
| `profiles.json` | Saved monitor profiles |
| `profiles.json.bak` | Previous version of the profile configuration |
| `last-profile.json` | Last selected profile |
| `profiles.demo.json` | Demonstration profiles |
| `last-profile.demo.json` | Last selected demonstration profile |

The installed and portable versions share the same user configuration directory.

---

## Project Architecture

Display Control follows the Model-View-ViewModel (MVVM) pattern and separates hardware communication, application logic and user interface responsibilities.

The solution is organized into four projects.

```mermaid
flowchart TD
    A[DisplayControl.App] --> B[DisplayControl.Core]
    A --> C[DisplayControl.Windows]
    C --> B
    C --> D[Windows Native APIs]
    D --> E[Physical Monitors]
    F[DisplayControl.Tests] --> B
```

### Repository Structure

```text
DisplayControl/
│
├── Codigo/
│   ├── DisplayControl.sln
│   ├── Directory.Build.props
│   │
│   ├── DisplayControl.App/
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── MainWindow.xaml
│   │   ├── MainWindow.xaml.cs
│   │   ├── MainWindow.Profiles.cs
│   │   ├── ProfileCatalog.cs
│   │   └── DemoSource.cs
│   │
│   ├── DisplayControl.Core/
│   │   ├── Monitors.cs
│   │   ├── PanelViewModel.cs
│   │   ├── Profiles.cs
│   │   └── ProfileSession.cs
│   │
│   ├── DisplayControl.Windows/
│   │   ├── Interop/
│   │   │   ├── User32Native.cs
│   │   │   └── Dxva2Native.cs
│   │   ├── MonitorDetectionService.cs
│   │   └── DdcCiMonitor.cs
│   │
│   ├── DisplayControl.Tests/
│   │   ├── PanelTests.cs
│   │   └── ProfileTests.cs
│   │
│   ├── Installer/
│   │   ├── Build.ps1
│   │   └── DisplayControl.nsi
│   │
│   └── Tools/
│       └── Measure-DisplayControl.ps1
│
├── Portable Version/
│   ├── DisplayControl.exe
│   ├── DisplayControl.dll
│   ├── DisplayControl.Core.dll
│   ├── DisplayControl.Windows.dll
│   └── ...
│
├── DisplayControl-Setup-0.2.2-x64.exe
├── SHA256.txt
└── README.md
```

### Project Responsibilities

| Project | Responsibility |
| --- | --- |
| `DisplayControl.App` | WPF interface, application lifecycle, themes, system tray and user interactions |
| `DisplayControl.Core` | Business logic, models, ViewModels, profile management and command processing |
| `DisplayControl.Windows` | Windows API integration, monitor detection and DDC/CI communication |
| `DisplayControl.Tests` | Automated unit tests and simulated monitor behavior |

---

## Development

### Prerequisites

- Windows 11.
- .NET 10 SDK.
- Visual Studio with the .NET desktop development workload or another compatible IDE.
- Git.
- NSIS 3, if building the installer.

### Getting Started

Clone the repository and open its root directory.

Navigate to the source code directory:

```powershell
cd Codigo
```

Restore the project dependencies:

```powershell
dotnet restore
```

Build the solution:

```powershell
dotnet build
```

Run the application:

```powershell
dotnet run --project DisplayControl.App
```

Alternatively, open `DisplayControl.sln` in Visual Studio and set `DisplayControl.App` as the startup project.

### Demo Mode

Display Control includes a demonstration mode that simulates two monitors with different capabilities.

This mode allows developers to test the interface, synchronization and profile management without modifying physical monitor settings.

Run the application in demonstration mode:

```powershell
dotnet run --project DisplayControl.App -- --demo
```

Using the portable executable from the repository root:

```powershell
& ".\Portable Version\DisplayControl.exe" --demo
```

Demo profiles are stored separately from real monitor profiles.

### Background Mode

To start the application directly in the system tray:

```powershell
dotnet run --project DisplayControl.App -- --background
```

### Modifying the Application

The following table identifies the main files responsible for each feature.

| Modification | File |
| --- | --- |
| Main interface layout | `DisplayControl.App/MainWindow.xaml` |
| Reusable styles and controls | `DisplayControl.App/App.xaml` |
| Window positioning and themes | `DisplayControl.App/MainWindow.xaml.cs` |
| Profile interface and interactions | `DisplayControl.App/MainWindow.Profiles.cs` |
| Application startup and system tray | `DisplayControl.App/App.xaml.cs` |
| Profile catalog | `DisplayControl.App/ProfileCatalog.cs` |
| Monitor models and interfaces | `DisplayControl.Core/Monitors.cs` |
| Synchronization and command processing | `DisplayControl.Core/PanelViewModel.cs` |
| Profile storage and restoration | `DisplayControl.Core/Profiles.cs` |
| Last selected profile | `DisplayControl.Core/ProfileSession.cs` |
| Monitor detection | `DisplayControl.Windows/MonitorDetectionService.cs` |
| Hardware communication | `DisplayControl.Windows/DdcCiMonitor.cs` |
| Native API declarations | `DisplayControl.Windows/Interop/` |
| Simulated monitors | `DisplayControl.App/DemoSource.cs` |
| Installer configuration | `Installer/DisplayControl.nsi` |

### Building a Release Version

From the `Codigo` directory, execute:

```powershell
dotnet build -c Release
```

To generate the portable application files:

```powershell
dotnet publish DisplayControl.App `
    -c Release `
    -r win-x64 `
    --self-contained false `
    -p:DebugType=None `
    -o ".\artifacts\win-x64"
```

The generated files will be available in:

```text
Codigo/artifacts/win-x64/
```

Copy the generated files into the `Portable Version` directory to update the portable build.

### Building the Installer

Install NSIS 3 and ensure that `makensis` is available in the system PATH.

From the `Codigo` directory, execute:

```powershell
.\Installer\Build.ps1
```

The build script automatically:

1. Runs the unit tests.
2. Publishes the application.
3. Generates the Windows installer.

The resulting installer will be available in the `artifacts` directory.

---

## Testing

Display Control uses xUnit for automated testing.

Run all tests from the `Codigo` directory:

```powershell
dotnet test
```

To run the tests using the Release configuration:

```powershell
dotnet test -c Release
```

The test suite covers:

- Hardware value normalization.
- Monitor synchronization.
- Independent monitor adjustments.
- Invalid input handling.
- Command processing.
- Hardware communication error handling with simulated devices.
- Profile creation and persistence.
- Profile editing and deletion.
- Automatic profile restoration.
- Disconnected monitor handling.
- Demonstration profile isolation.
- Resource disposal.

### Current Test Status

| Metric | Result |
| --- | --- |
| Total unit tests | 37 |
| Passed | 37 |
| Failed | 0 |
| Skipped | 0 |

Automated tests use simulated devices. Physical monitor compatibility must be validated on the target hardware.

---

## Performance

Display Control is designed to minimize resource consumption during both active and background operation.

The application implements several resource management techniques.

- Asynchronous hardware communication to keep the interface responsive.
- Serialized DDC/CI operations.
- Grouping of consecutive slider adjustments.
- Avoidance of redundant hardware writes.
- Deferred interface initialization during background startup.
- Automatic release of the hidden control panel after 45 seconds when no profile is being edited.
- Event-driven monitor detection.
- No continuous hardware polling while idle.
- Explicit disposal of physical monitor handles.

### Measuring Resource Usage

A PowerShell utility is included to measure application resource consumption.

Run the following command from the repository root while Display Control is running:

```powershell
.\Codigo\Tools\Measure-DisplayControl.ps1 -Seconds 30
```

The script reports:

- Average CPU usage.
- Average working set memory.
- Average private memory usage.
- Maximum handle count.

For background measurements, hide the application panel and wait at least 60 seconds before starting the measurement.

---

## Compatibility and Limitations

Display Control relies on the hardware capabilities exposed by each monitor.

The following limitations may apply:

- Some monitors do not support DDC/CI.
- Certain monitors require DDC/CI to be manually enabled.
- Available features vary between manufacturers and models.
- Some HDR and dynamic contrast modes may restrict hardware adjustments.
- Certain docking stations and adapters may interfere with DDC/CI communication.
- Internal laptop displays may require alternative brightness control APIs.
- Changing display ports or graphics drivers may affect monitor identification.
- Identical monitors operating in duplicated display mode may be difficult to identify individually.

The application dynamically exposes controls based on successful hardware queries.

---

## Troubleshooting

### My monitor is detected, but no controls are available

1. Open the monitor's physical settings menu.
2. Locate and enable DDC/CI.
3. Press `F5` in Display Control.
4. Verify the display cable and connection.
5. Try connecting the monitor directly to the graphics card.

### Brightness or contrast cannot be changed

Check whether the monitor is using:

- HDR mode.
- Dynamic contrast.
- Automatic brightness.
- A restricted picture preset.

These features may prevent manual hardware adjustments.

### The application does not open

Verify that the .NET 10 Desktop Runtime is installed.

```powershell
dotnet --list-runtimes
```

Also check whether Display Control is already running in the system tray.

### The application icon is not visible

Open the Windows taskbar settings and enable Display Control under the system tray icon settings.

Alternatively, drag the icon from the hidden icons area into the visible notification area.

### Monitor settings are incorrect after using physical buttons

Press `F5` to refresh the application and retrieve the current hardware values.

---

## Technologies

| Technology | Purpose |
| --- | --- |
| C# | Application development |
| .NET 10 | Application framework |
| WPF | Desktop user interface |
| XAML | Interface layout and styling |
| MVVM | Application architecture |
| Windows API | Native operating system integration |
| P/Invoke | Native library interoperability |
| DDC/CI | Monitor communication |
| MCCS | Monitor control standard |
| JSON | Local configuration storage |
| xUnit | Automated testing |
| NSIS | Windows installer generation |
| PowerShell | Build automation and resource monitoring |

---

## References

- [Microsoft Monitor Configuration API](https://learn.microsoft.com/en-us/windows/win32/monitor/monitor-configuration)
- [Microsoft Windows Presentation Foundation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
- [.NET Documentation](https://learn.microsoft.com/en-us/dotnet/)
- [xUnit](https://xunit.net/)
- [NSIS](https://nsis.sourceforge.io/)

---

## Author

**Vasco Geada** - Developed with Codex

- GitHub — [Vasco-Geada](https://github.com/Vasco-Geada)
