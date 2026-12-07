# SofaScript — Specification

A home visual-acuity and refraction chart system. A laptop at testing distance shows the charts. A phone
is the remote and a cheat sheet showing what is on the screen.

## Architecture

- **One Windows app (`SofaScript.exe`)**, an ASP.NET Core project with `UseWPF`:
  - **WPF host window** (`Host/MainWindow.cs`):
    - Borderless, maximized, with a WebView2 control showing `/display`.
    - The page's Close button posts `close` to the window, which exits the app.
    - Keeps the display awake with `SetThreadExecutionState`, and blocks the screen saver and
      monitor power-off (`WM_SYSCOMMAND`). The page also requests a Screen Wake Lock.
    - Disables WebView2 zoom so the calibration can't be thrown off.
  - **Blazor Server** (interactive server, no prerender) in the same process, listening on `http://0.0.0.0:5080`:
    - `/display`: launch page and charts (laptop).
    - `/admin` (also `/`): phone remote, reached from the QR code.
  - **`ChartState`**: a singleton holding all state. Every change goes through `Update`, which
    serializes it, saves the settings, and raises `Changed`. Both pages re-render from that event.
- **Rendering**: C# builds each chart as one full-screen SVG. Optotypes are vector shapes on a 5×5
  design grid, not font glyphs. DYOP rotation uses a CSS animation, so it runs on the laptop and never
  waits on the network. Color plates are drawn on a canvas by `wwwroot/sofa.js`, with colours computed in C#.
- **Scale**: CSS px per mm = calibrated value. If not yet calibrated, it is estimated as
  `screen.width / panel width (EDID)`. Because the calibration is measured in CSS pixels,
  Windows display scaling doesn't affect it.
- **Network**: plain HTTP on the LAN. The QR code holds the best LAN IPv4; other adapters are
  listed below it as text.

### Size math

- An optotype for 20/D at distance d is `2·d·tan(5′·D/20 / 2)` tall: 8.87 mm for 20/20 at 20 ft
  (≈ 49 px on a 141.5 PPI panel).
- Rows (largest first): 20/400, 300, 200, 150, 100, 80, 70, 60, 50, 40, 30, 25, 20, 15, 10.
- The space above each row is 0.75 × that row's letter height. With 24 px margins, a page starting at
  20/70 fits 20/70 down to about 20/20 on a 1200 px tall screen. Core starts at 20/60.
- Letters per row: up to 6, as many as fit on one line with one letter-width between letters (logMAR
  spacing). Rows never wrap; large rows simply get fewer letters, as on a printed Snellen chart. On a
  duochrome background the count is even, so the red/green boundary falls in a gap (a single letter too
  big to pair up is centred across the boundary).
- Each row is numbered in the left margin: 1 for the top row of the page, then 2, 3… The phone shows the
  number next to the row's 20/xx. Each label is 1.3× as tall as its row's letters, capped at what fits the side margin (phone checkbox
  **Row labels**, on by default): big rows get margin-sized labels, small rows labels just larger than their letters,
  which always fit in the space between rows. Labels sit in one column on the left, just outside the chart.

## 1. Launch page (laptop)

1. **Viewing distance**: 20 ft (default), 15 ft, 13.1 ft (4 m), 10 ft, 9 ft, 6 ft. This is the optical path
   length; with a mirror, measure through the mirror.
2. **Mirror mode** (default off): flips only the chart area horizontally.
3. **Scale calibration**: an ID-1 card outline (85.60 × 53.98 mm, corner radius 3.18 mm) with a slider and
   −/+ buttons. The slider covers 0.6×–1.6× of the estimate. The value is saved.
4. **QR code** for the admin URL, with the text "Scan the QR code with your phone when you're ready to begin."
   When a phone connects, the laptop switches to the test chart.

## 2. Phone admin page

- Mode buttons, always visible (sticky): **Core · Duo · Asti · DYOP · Bino · More**.
- Brightness and contrast sliders sit in each mode's settings: Core under Crowding bars, Duo under Split, Asti under
  the line thickness; Bino and More have brightness only. DYOP is always shown at 100% brightness and contrast,
  because its sizes are calibrated that way.
- **Instructions** at the bottom of the page for the chart on screen: what it's for, how to do it, and what
  the results mean (text in `Components/Instructions.cs`).
- **Contrast** slider (Core, Duo, Asti; 100 % down to 1.25 % in 0.1 log steps; Weber contrast in linear
  luminance). On white or black it sets the ink grey; elsewhere (duochrome, Asti) the marks are drawn in an SVG
  group at opacity 1 − (1 − c)^(1/2.2), which fades black to the same contrast over any background colour.
- **Brightness** slider (every mode, 10–100 % of full luminance in 5 % steps, saved): dims the whole chart with a CSS
  `brightness()` filter (value = luminance^(1/2.2), since the filter scales gamma-encoded values). White and letters dim
  together, so contrast is unchanged; it's for matching the chart to the room's light, as a paper chart would be.
- **Rx steps** button (bottom-right corner) opens the full trial-lens refraction sequence. A 🖥 button after a step's title puts that step's chart on the laptop
  (Core, Duo, Asti axis dial, Cross-cylinder dots or Bino). The panel reopens at the scroll position it was left at
  (saved on the phone, so it survives a reconnect). The distance correction is shown as "ignore" at 13 ft and beyond.
- Connection: after the laptop's Back, the phone shows **Disconnected** with a **Reconnect** button.
  Scanning the QR code again also reconnects.

### 2.1 Core

- Optotypes:
  - Snellen (E F P T O Z L D C)
  - Sloan (C D H K N O R S V Z)
  - Landolt C
  - Tumbling E
  - Opened Square (Landolt-style gap)
  - Horned Square and Horned Circle (a 1-unit square nub at 12/3/6/9 o'clock)
  - LEA symbols
  - Numbers (0 2–9)
- Phone layout:
  - Background: **White** (default), **Black**, or **Duochrome**.
  - **Crowding bars**: a box of one-stroke bars half a letter from each row on screen (or from the isolated
    row). Rows are spaced further apart to make room, so fewer fit on a page. **Equal spacing** (grid instead of
    triangle) sits beside it.
  - Brightness and contrast sliders, then **Randomize**.
  - **Up / Down** buttons, and the rows currently on the laptop, each with its acuity label and a
    checkbox to isolate it. Only one row can be isolated at a time. While a row is isolated, Up/Down
    moves the isolation to the next row.
- Horned optotypes get extra space at the top and bottom so the nubs stay on screen.

### 2.2 Duo

- Charts: targets, circles of dots, log circles, letters (current optotype), crosses & lines, combo.
- Several sizes are shown at once (stroke 1′, 1.5′, 2′, 3′, or logMAR rows). Rows go from largest at the
  top to smallest at the bottom; if they don't all fit, the largest rows are dropped.
- **Split**:
  - **Vertical split** (default): red left, green right. The green half is a left-right mirror of the red
    half. Letters form one chart across both halves, as in Core duochrome.
  - **Horizontal split**: red band on top, green band below, each with its own copy of the chart. Letters
    get different symbols in each band; the phone shows both (red line over green line).
- **Combo** mixes targets, dot circles, crosses, a band of 45° lines that thicken across the row (stroke and gap grow ×1.15 per line: eight lines from 1′ beside three 20/20 letters in the vertical split's bottom row; in the horizontal split, six lines from 1.5′ on the top row and six from 1′ between the two letter boxes of the second row) and rows of letters/digits (20/40 to 20/20, each in a
  crowding box) on the same rows. The phone lists the letter rows. Randomize changes the letters, and
  Larger/Smaller (or the laptop's ↑/↓) step the whole chart: one acuity row for the letters, ×1.26
  (0.1 logMAR) for the targets, dots, crosses and lines.

### 2.3 Asti

- Labels (axis dial, fan, line gratings) are as tall as a 20/40 letter, so they can be read while fogged. The dials
  label every 10° when that fits, otherwise every 30° (at 20 ft); the 10° lines are longer than the 5° lines.
- Thickness: 0.25′ / 0.5′ / 0.75′ (default) / 1′ / 1.5′ / 2′. Spacing scales with the thickness, and the dial centers open up so
  lines don't merge.
- Charts:
  - Concentric circles
  - Clock dial (3 parallel lines per hour)
  - Axis dial (default; a line every 5°, labelled every 10° by the rule of 30: 12:00 → 180, 3:00 → 90, 2:00 → 60)
  - Line gratings (180/90/45/135) in a 2×2 grid whose columns are as far apart as its rows
  - Concentric dots
  - Cross grid
  - Fan & blocks (blocks rotate in 5°/15° steps)
  - Rotating arrow (same rotation steps)
  - Cross-cylinder dot cluster (hexagon of 91 dots, dot size = the thickness setting, shown as "Dot size")

### 2.4 DYOP

- Ring geometry: 8 segments and 8 gaps; stroke 10% of the outer diameter; 40 rpm. Sizes follow the published
  conversion logMAR = 0.7674 · ln(diameter′) − 1.5602 (Sum & Woo 2022; it matches the developer's table of
  8′ ≈ 20/20, 11′ ≈ 20/40, 13′ ≈ 20/50, 22′ ≈ 20/130): 20/20 = 7.6′, 20/40 = 11.3′, 20/200 = 28′, 20/10 = 5.2′.
- Task (per the developer): detect which ring spins; the direction of spin is irrelevant. Moving the spinning ring
  (Randomize) is the check against guessing. The phone preview marks the spinning ring and its direction.
- Colors: black/white on mid-gray (#BCBCBC, linear 50%), plus black on white, white on black,
  red/green, and blue/yellow.
- Up to 4 rings in a row, with exactly one spinning. Randomize changes which ring spins and its direction.
- Phone: size ladder (tap to jump), Larger/Smaller buttons, and a ring preview with the spinning ring and its direction marked.
- **Fine** steps between ladder sizes for A/B lens comparison: 1 denominator at a time up to 20/40 (20/20 → 20/19 →
  20/18, about 3% of the ring each), 5 up to 20/100, 10 beyond. Larger/Smaller (and ↑/↓) still jump to the next ladder
  size. The phone shows the current 20/xx.

## 3. Laptop shell

- Fullscreen with no window chrome.
- Close (✕) in the top-right corner.
- Back in the top-left corner while testing.
- Keys: ↑/↓, R, Esc.
- **Beep** on every Randomize (phone button or R key), so the tester hears that it arrived: a 1 kHz sine, 0.16 s,
  with soft edges (Web Audio). WebView2 runs with autoplay allowed, so it plays without a tap on the laptop.

## 4. Bino and More

- **Bino** (red filter over the right eye):
  - Worth 4-dot (Small = 1.25° at the set distance, or Large)
  - Schober
  - Maddox tangent scale (prism dioptres at the set distance)
  - Fixation dot, cross, and animated target
- **More**:
  - Amsler grid: 1° squares at 14 in, black on white or white on black.
  - Generated pseudo-isochromatic plates, one set per type: **Protan (red)**, **Deutan (green)**, **Tritan
    (blue)**. Each set is a demonstration plate (random number, visible to all) plus 8 plates from strong to
    subtle: 5 vanishing plates and 3 transformation plates.
    - Vanishing: figure and background differ only in the excitation of the cone that type lacks (L, M or S),
      so they lie on its confusion line.
    - Transformation: segment-style digits. The deficient number's strokes are a subset of the normal number's
      (8 → 3, 6 → 5…) and also differ from the background on a cone that eye still has (S for protan/deutan,
      L for tritan), so normal vision reads one number and the deficiency reads the other.
    - Each colour comes in several brightness levels to hide lightness cues.
    - The phone shows what normal vision, the deficiency and total color blindness see.
    - Prev/Next step through the plates in order. Every plate shown gets a fresh number and dot layout;
      switching type, or coming back to the plates, starts again at plate 1.

## Not included

Stereo/3D tests, lens and result logging, and a near-vision reading chart. At reading distance the
laptop's pixels are too coarse for letters below about 20/60.
