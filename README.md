<p align="center">
  <a href="https://clickn.dev/en/softbeam/"><img src="docs/cover.png" width="100%" alt="Softbeam website — turn your screen into a key light for video calls, lessons and recordings on Windows and macOS"></a>
</p>

<p align="center">
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam.exe"><img src="docs/download.png" alt="Download Softbeam for Windows" width="264"></a>
  &nbsp;
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam-macOS.zip"><img src="docs/download-mac.png" alt="Download Softbeam for macOS" width="264"></a>
</p>

<p align="center">
  <a href="https://clickn.dev/en/softbeam/"><strong>Website · clickn.dev/softbeam</strong></a>
  &nbsp; · &nbsp;
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest">Release notes</a>
  &nbsp; · &nbsp;
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest/download/SHA256SUMS.txt">SHA-256</a>
  &nbsp; · &nbsp;
  <a href="README.ru.md">По-русски</a>
</p>

# Softbeam

You open a dark editor to teach a class and your face disappears into shadow. **Softbeam keeps a steady patch of light facing you**, even when the windows underneath change. Use a strip around your work or turn a spare display into a full-size light.

Move your pointer to an edge and the light fades around it. Click through to the window underneath. The taskbar, Dock and Mac menu bar stay clear by default. Change the radius or extend the light to the edges in **Settings → General**.

The light works offline. Softbeam never opens your camera or microphone. The optional update check contacts GitHub.

## Set up your first call

<img align="right" src="docs/panel.png" width="298" alt="Softbeam window with display selection, light shapes and four sliders">

**1. Pick a screen.** On Windows run [Softbeam.exe](https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam.exe). On Mac unzip [Softbeam-macOS.zip](https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam-macOS.zip) and drag the app to Applications. The light starts off. Screen 1 is your main display.

**2. Watch your camera preview.** Start with **Frame** and press **Turn on**. Switch to **Top** if you need the left and right edges for tools.

**3. Set the light.** Increase **Width** to light more pixels. Adjust **Brightness** to blend the light into your desktop. **Softness** controls the fade along the inner edge.

**4. Check the colour.** Try 5600 K for a slightly warm light or 6500 K for your screen's white. The 2500–8500 K scale is approximate. Use the camera preview to judge skin tones.

**5. Hide the controls.** On Windows, press **−** to hide the panel in the tray without changing the light. On Mac, use the sun in the menu bar to bring the panel back.

<br clear="all">

## Find the right shape

<img src="docs/shapes.png" width="100%" alt="Examples of Frame, Top, Sides, Softbox and Studio">

| On your desk | Try | What stays visible |
| --- | --- | --- |
| One screen and a centred camera | **Frame** | Your work in the middle |
| A camera above the monitor | **Top** | The lower part of the display |
| Slides with a toolbar at the top | **Sides** | The full height of the centre column |
| A spare monitor facing you | **Softbox** | Your working display, with a solid light on the other one |
| Two displays and a dark room | **Both → Studio** | A frame on the main screen and a full light on the spare |

**Two displays, two looks.** Select **Both** to light both monitors. In the **Adjust** row, select **№ 1** for a dim warm frame or **№ 2** for a bright cool strip. The other screen stays on. Each display remembers its shape, four sliders, pointer opening and taskbar or Dock setting. In **Together**, a range indicates different values. Moving one slider sets just that parameter on both displays.

**Need more light?** Use **Max light** for 100% brightness, pure white, a 24% strip and a short fade. **Restore** brings each display's previous values back. For an even larger surface, widen the strip up to 36% of the screen's shorter side. The panel's physical brightness and your distance from it set the limit.

**Sharing a lesson?** Minimize the panel and check your sharing preview. Softbeam asks Windows to exclude the light from compatible captures. On Mac share just the window you need, since a full desktop capture may include the light.

## Updates on your terms

Open **Settings → Updates** to check GitHub for the latest stable release. Optional reminders are on by default and check once a day while Softbeam is running. Choose **Download from GitHub**, **Remind me tomorrow** or **Skip this version**. A manual check includes skipped releases. Softbeam never downloads or installs a new build on its own. Quit the app before replacing the old copy.

## Start quietly, open the panel when you need it

Open **Settings → Startup**. For a quiet sign-in, choose **In tray** on Windows or **Menu bar** on Mac. Leave **Manual launch** on **Show panel** so opening Softbeam yourself brings up the controls. Both settings work independently. By default, automatic startup is off and the light starts off.

On Windows, keep `Softbeam.exe` in a permanent folder. Enabling startup adds a shortcut to your account’s Startup folder. If you move the EXE, select the mode again. On Mac, install the app in Applications. Managing login items from Softbeam requires macOS 13 or later.

## Closing the panel

The first time you click **×**, choose **Hide in tray** (Windows), **Hide panel** (Mac) or **Quit**. Hiding keeps the light as it is. Quitting turns it off. Check **Remember my choice** to use the same action next time. Press **Esc** to cancel.

To change your mind, open **Settings → General**. Enable **Ask when closing** to see the question again, or select the action you want. To quit directly, right-click the Windows tray icon or click the sun in the Mac menu bar and choose **Quit Softbeam**.

## Keep your hands on the keyboard

| Shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>L</kbd> | Toggle light |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>K</kbd> | Bring back the controls |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>PgUp</kbd> / <kbd>PgDn</kbd> | Adjust brightness in steps of five percentage points |
| <kbd>Esc</kbd> in the main panel | Turn off the light, then hide the panel on a second press |

On Windows, left-click the tray icon to show the panel, right-click for the menu or middle-click to toggle the light. On macOS use the sun in the menu bar, **⌃ ⌥ L** for light, **⌃ ⌥ K** for controls and **⌃ ⌥ ↑ / ↓** for brightness. Settings offers English and Russian, a global shortcut switch and a list of shortcut conflicts.

<details>
<summary><strong>macOS requirements and build</strong></summary>

- macOS 12 or later on Apple Silicon or Intel. One universal app supports both.
- The app has an ad hoc signature and has not been notarized by Apple. Gatekeeper may block the first launch. Compare `shasum -a 256 Softbeam-macOS.zip` with the [release checksums](https://github.com/jabrailkhalil/Softbeam/releases/latest/download/SHA256SUMS.txt).
- To build with Xcode on a Mac, run `bash macos/build.sh --test`. It compiles both architectures, checks the signature, launches the unpacked app and saves views in `obj`. The archive is in `dist`. The test briefly switches a light on at 1%.

</details>

<details>
<summary><strong>Control Softbeam from a macro key or a script</strong></summary>

Run these from the folder containing the EXE. Use `--tray` to start quietly or hide a running panel, and `--show` to bring it back. Each command targets the existing instance in your Windows session.

```powershell
.\Softbeam.exe --on
.\Softbeam.exe --off
.\Softbeam.exe --toggle
.\Softbeam.exe --brighter
.\Softbeam.exe --dimmer
.\Softbeam.exe --tray
.\Softbeam.exe --show
.\Softbeam.exe --quit
```

</details>

<details>
<summary><strong>Windows requirements, settings and troubleshooting</strong></summary>

- Windows 10 version 2004 or later, or Windows 11, with .NET Framework 4.8 or later. No installer or administrator access is required.
- The release is unsigned. Compare the output of `Get-FileHash .\Softbeam.exe -Algorithm SHA256` against the [published checksums](https://github.com/jabrailkhalil/Softbeam/releases/latest/download/SHA256SUMS.txt).
- Softbeam stores the controls in `%LOCALAPPDATA%\Softbeam\settings.ini`. Normal launches start with the light off. Changing the display arrangement turns the light off so you can check the new layout.
- Softbox needs a second extended display. In Studio, all secondary displays become lights. Narrow the frame if it covers controls you need to see.
- If a shortcut is busy, click the tray icon. You can turn off global shortcuts in Settings.
- To remove Softbeam, turn off startup in **Settings → Startup**, choose **Quit Softbeam** from the tray menu, then remove the executable and the local settings folder.

</details>

<details>
<summary><strong>Build and test on Windows</strong></summary>

From a source checkout, run PowerShell on an interactive Windows desktop.

```powershell
.\build.ps1
.\build.ps1 -Test -Package
```

The build uses the .NET Framework compiler, WPF and Win32. It requires no package restore. The test suite checks light geometry, saved settings, monitor bounds, click-through styles and layout. It briefly creates transparent test windows, draws a small patch at 1% brightness on each display and writes panel renders to `obj`.

The executable, ZIP and SHA-256 manifest are placed in `dist`. Run `.\build.ps1 -Artwork` to render the repository illustrations from the same drawing code as the app.

</details>
