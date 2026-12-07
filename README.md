# SofaScript

A home eye chart for testing with trial lenses. A Windows laptop placed 20 feet away shows the charts
full-screen. A phone on the same Wi-Fi works as the remote and shows you exactly what is on the screen,
so you never have to walk over to check an answer.

## Requirements

- Windows 10/11 with the Microsoft Edge WebView2 runtime (already installed on Windows 11)
- .NET 11 SDK to build
- Laptop and phone on the same network

## Run

```powershell
dotnet run --project src/SofaScript
```

Or build once and run `src\SofaScript\bin\Debug\net11.0-windows\SofaScript.exe`.

## Install on another PC

Any build output folder is portable: every build copies the web files next to the exe. Copy
`src\SofaScript\bin\Debug\net11.0-windows` (or `bin\Release\...`) to the laptop and run `SofaScript.exe`.
The laptop needs the .NET 11 Desktop and ASP.NET Core runtimes.

For a tidy Release folder, or one that bundles .NET so nothing needs installing:

```powershell
.\publish.ps1                  # Release build in .\publish
.\publish.ps1 -SelfContained   # bundles .NET: bigger folder, nothing to install
```

The first time it runs, Windows Firewall asks whether SofaScript may communicate on networks.
Allow **Private networks**, or the phone can't connect.

## Using it

1. **Launch page (laptop).**
   - Pick the viewing distance.
   - Turn on mirror mode if you view the chart through a mirror.
   - Calibrate the scale: hold a credit card against the screen and adjust the slider until the red
     outline matches the card. The `−`/`+` buttons and the arrow keys make fine adjustments.
     Calibration is saved.
2. **Scan the QR code with your phone.** The laptop switches to the chart.
3. **Choose a mode on the phone:**

   | Mode | What it shows |
   |------|---------------|
   | Core | Acuity rows (Snellen, Sloan, Landolt C, Tumbling E, opened/horned squares, horned circle, LEA, numbers). Background (white / black / duochrome), contrast slider, equal spacing, crowding bars (every row, or the isolated row), row labels, single-row isolation, Up/Down paging. |
   | Duo | Duochrome: targets, circles of dots, log circles, letters, crosses & lines, combo (mixed targets and boxed letters, Larger/Smaller). Split red \| green side by side (mirrored) or red over green (two copies). |
   | Asti | Concentric circles, clock dial, 5° axis dial (rule-of-30 labels), line gratings, concentric dots, cross grid, fan & blocks, rotating arrow, cross-cylinder dots. Line-thickness choices. |
   | DYOP | Up to four segmented rings with one spinning at 40 rpm. Sizes from 20/200 to 20/10; Randomize changes which ring spins. |
   | Bino | Worth 4-dot, Schober, Maddox tangent scale, fixation targets. |
   | More | Amsler grid (14 in), generated color plates for protan, deutan and tritan deficiencies. |

4. **Brightness** and **Contrast** sliders sit in each mode's settings. Brightness dims the whole chart. Keep the room lights on and match the
   chart's white to a sheet of paper. **Rx steps** (bottom-right on the phone) lists the trial-lens sequence, with a
   calculator for the sphere once the cylinder is found.
5. **Back** (top-left on the laptop) returns to the launch page, and the phone shows *Disconnected*.
   Tap **Reconnect** or scan the QR code again. **✕** (top-right) closes the app.

Laptop keyboard shortcuts while testing: `↑`/`↓` (larger/smaller), `R` (randomize), `Esc` (back).

## Development

- `dotnet run --project src/SofaScript -- --server-only` starts only the web server, without the
  fullscreen window. Open `http://localhost:5080/display` and `http://localhost:5080/admin` in a browser.
- `dotnet test SofaScript.slnx` runs the tests. Set `SOFA_DUMP_DIR` to a folder to also write every
  chart as an SVG file for visual checking.
- Settings are stored in `%LOCALAPPDATA%\SofaScript\settings.json`.

See [SPEC.md](SPEC.md) for the design.

## Caveats

- This is a home tool, not a medical device. Laptop colors are not calibrated, so the duochrome and
  color-plate charts are rough screens, not a diagnosis.
- At 20 ft one prism dioptre is about 2.4 in on screen, so the Maddox tangent scale only reaches
  about ±2.5Δ.
