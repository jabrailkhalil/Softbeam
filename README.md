<p align="center">
  <img src="docs/cover.png" width="100%" alt="Softbeam — turn your screen into a key light for video calls, lessons and recordings on Windows">
</p>

<p align="center">
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam.exe"><img src="docs/download.png" alt="Download Softbeam for Windows" width="264"></a>
</p>

<p align="center">
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest">Release notes &amp; ZIP</a>
  &nbsp; · &nbsp;
  <a href="https://github.com/jabrailkhalil/Softbeam/releases/latest/download/SHA256SUMS.txt">SHA-256</a>
  &nbsp; · &nbsp;
  <a href="README.ru.md">По-русски</a>
</p>

# Softbeam

You open a dark editor to teach a class and your face disappears into shadow. **Softbeam keeps a steady patch of light facing you**, even when the windows underneath change. Use a strip around your work or turn a spare display into a full-size light.

The light lets clicks pass through. Your webcam stays in your calling app. Softbeam runs offline in a single Windows executable and never opens the camera or microphone.

## Set up your first call

<img align="right" src="docs/panel.png" width="298" alt="Softbeam window with display selection, light shapes and four sliders">

**1. Pick a screen.** Download [Softbeam.exe](https://github.com/jabrailkhalil/Softbeam/releases/latest/download/Softbeam.exe) and run it. The light starts off. Screen 1 is your main display.

**2. Watch your camera preview.** Start with **Frame** and press **Turn on**. Switch to **Top** if you need the left and right edges for tools.

**3. Set the light.** Increase **Width** to light more pixels. Adjust **Brightness** to blend the light into your desktop. **Softness** controls the fade along the inner edge.

**4. Check the colour.** Try 5600 K for a slightly warm light or 6500 K for your screen's white. The 2500–8500 K scale is approximate. Use the camera preview to judge skin tones.

**5. Hide the controls.** Press the minus button to send Softbeam to the tray. Your settings are saved for next time.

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

**Need more light?** Use **Max light** for 100% brightness, pure white, a 24% strip and a short fade. **Restore** brings your previous values back. For an even larger surface, widen the strip up to 36% of the screen's shorter side. The panel's physical brightness and your distance from it set the limit.

**Sharing a lesson?** Softbeam asks Windows to exclude the light from compatible captures. The control panel remains visible, so hide it in the tray. Check the actual sharing preview before going live. Some capture methods still show the light.

## Keep your hands on the keyboard

| Shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>L</kbd> | Toggle light |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>K</kbd> | Bring back the controls |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>PgUp</kbd> / <kbd>PgDn</kbd> | Adjust brightness in steps of five percentage points |
| <kbd>Esc</kbd> in the main panel | Turn off the light, then hide the panel on a second press |

Left-click the tray icon to show the panel. Right-click it to toggle the light. **×** turns the light off and quits. Settings offers English and Russian, a global shortcut switch and a list of shortcut conflicts.

<details>
<summary><strong>Control Softbeam from a macro key or a script</strong></summary>

Run these from the folder containing the EXE. Each command targets the existing instance in your Windows session.

```powershell
.\Softbeam.exe --on
.\Softbeam.exe --off
.\Softbeam.exe --toggle
.\Softbeam.exe --brighter
.\Softbeam.exe --dimmer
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
- To remove Softbeam, quit with **×**, then remove the executable and the local settings folder.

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
