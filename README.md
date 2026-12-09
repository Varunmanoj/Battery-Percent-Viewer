# Battery % Viewer

Battery % Viewer makes a computer’s battery percentage and power status easier to see and hear. Version 12.4 uses WinUI 3 on Windows and SwiftUI on Mac. Both apps offer a large, resizable reading, keyboard controls, and on-device speech. Settings follows the chosen light, dark, or system appearance, with green highlights on Windows and the native accent on macOS.

## Use the viewer

Open **Battery % Viewer** from Applications on Mac or from Start on Windows. The display checks the battery every five seconds while the app is running. **Speak battery** reads the current percentage and power status aloud. A plugged-in laptop can show **Connected to power** while charging is paused. A desktop without a battery shows **No battery detected**.

Settings has five sections on the left. Select one to see its controls on the right. Use **Display** to change the battery text from 48 to 180 points or switch between system, light and dark appearance. **View → Battery Percentage Size** opens Display and focuses the slider so the arrow keys adjust it one point at a time. **Speech** lets you select and preview an installed voice, and **About** shows the installed version. Opening the app again brings its existing window forward. Settings are saved for your user account. Windows contrast themes take precedence over the app’s palette.

Automatic speech is off at first. In **Settings → Announcements**, turn on **Announce low battery** and set **Low battery threshold** from 1% to 100%. The default is 20%. The alert plays when the battery drops to or below the threshold while unplugged, or when you unplug at or below the threshold. You can also enable an announcement whenever power is connected or disconnected. The app must be running for these announcements.

In **Settings → Background**, turn on **Keep running when the window closes** to continue monitoring and playing enabled announcements with the window closed. Use the **Battery % Viewer** icon in the Mac menu bar or the Windows notification area to reopen the window, speak the battery level or charging status, or quit completely. On Windows, press Windows+B to reach the notification area and open the icon’s context menu. The setting is off by default, so closing the window quits the app until you enable it.

### Keyboard shortcuts

| Action | Mac | Windows |
| --- | --- | --- |
| Speak battery | Command+S | Ctrl+S |
| Speak power status | Command+C | Ctrl+C |
| Open Settings | Command+, | Ctrl+, |
| Light appearance | Command+L | Ctrl+L |
| Dark appearance | Command+D | Ctrl+D |
| Close Settings | Escape or Done | Escape or Done |
| Close window | Command+W | Alt+F4 |
| Quit completely | Command+Q | Ctrl+Q |

Use Tab and Shift+Tab to move between controls. On Mac, enable Keyboard navigation in System Settings to tab through every control. VoiceOver and Windows screen readers can navigate the battery reading and controls through their normal reading commands.

## Build and install

**Mac** — On a Mac with Xcode installed, run `./script/build_and_run.sh` to build and launch. Use `./script/build_and_run.sh --build` to build only. Copy `dist/Battery % Viewer.app` to Applications to install. The universal bundle targets macOS 13 and later and is ad-hoc signed for local use.

**Windows** — Open `Windows/WinUI/BatteryViewer.slnx` in Visual Studio 2026 with .NET 10 and the Windows app development workload. Select the architecture of your development PC and run the packaged launch profile. The app includes the .NET and Windows App SDK runtimes and requires Windows 10 version 2004 or later.

To generate both Store packages, run this from a Visual Studio Developer PowerShell in the repository root.

```powershell
foreach ($platform in 'ARM64', 'x64') {
    MSBuild .\Windows\WinUI\BatteryViewer.WinUI.csproj /restore /p:Configuration=Release "/p:Platform=$platform" /p:GenerateAppxPackageOnBuild=true /p:AppxBundle=Never /p:UapAppxPackageBuildMode=StoreUpload /p:AppxPackageSigningEnabled=false
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
```

Upload the ARM64 and x64 packages to the MSIX product in Partner Center. Microsoft signs the packages for distribution through the Store.

For the macOS release, run `./script/package_macos.sh` to produce a universal DMG in `dist/release`. The legacy Windows WPF build and WiX installer scripts remain in `Windows` for earlier distribution workflows.

Current sources are in `macOS` and `Windows`. The older Python sources and installers in `MAC AppFiles` and `windows App Files` belong to previous releases.

[Original Battery % Viewer website](https://sites.google.com/view/batteryviewer-low-vision/home)
