using Microsoft.AspNetCore.Mvc.ViewEngines;
using SofaScript.Charts;
using SofaScript.State;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace SofaScript.Components;

/// <summary>How to run one test: what it is for, the steps, and what to do with each result.</summary>
public sealed record Guide(string Title, string Purpose, IReadOnlyList<string> Steps, IReadOnlyList<string> Results);

/// <summary>The instructions shown at the bottom of the phone page for whatever is on the laptop.</summary>
public static class Instructions
{
    private const string OneEye = "Cover the left eye and test the right, then repeat for the left. Do both eyes together last.";

    public static Guide For(ChartState s) => s.Mode switch
    {
        Mode.Core when s.Background == ChartBackground.Duochrome => Duochrome(s, "Duochrome letters"),
        Mode.Core => Core(s),
        Mode.Duo => Duochrome(s, Names.Of(s.DuoChart)),
        Mode.Asti => Astigmatism(s),
        Mode.Dyop => Dyop(),
        Mode.Bino => Binocular(s),
        _ => s.MoreChart == MoreChart.Amsler ? Amsler() : ColorPlatesGuide(),
    };

    private static Guide Core(ChartState s)
    {
        var steps = new List<string>
        {
            OneEye,
            "Read each row left to right, from the top. Follow along on the phone; each row shows its laptop row number and its 20/xx.",
            "Press Down to move to smaller rows and Up for larger. Tick a row's box to show only that row (Up/Down then move the single row).",
            "Press Randomize between eyes and between lens changes so letters can't be remembered.",
        };

        if (Optotypes.IsDirectional(s.Optotype))
        {
            steps.Add(s.Optotype switch
            {
                Optotype.TumblingE => "Answer with the direction the E's arms point: up, down, left or right.",
                Optotype.HornedSquare or Optotype.HornedCircle => "Answer with the side the small square nub sticks out of: up, down, left or right.",
                _ => "Answer with the side of the gap: up, down, left or right.",
            });
        }
        else if (s.Optotype == Optotype.Lea)
        {
            steps.Add("Name or point to each picture (apple, house, circle, square). Useful for anyone who doesn't read letters.");
        }

        if (s.Contrast < 0.999)
        {
            steps.Add($"Low contrast ({s.Contrast * 100:0.#}%): expect a line or two worse than at 100%. It shows small amounts of blur, and differences between eyes, that full contrast can hide.");
        }

        if (s.Crowding)
        {
            steps.Add("Crowding bars surround each row. They make letters harder to pick out, as on a full chart, and are especially telling for a lazy (amblyopic) eye, which reads much worse with bars than without.");
        }

        return new Guide(
            "Visual acuity",
            "Measures how small you can see clearly, one eye at a time. It's the yardstick for every lens change: the best lens is the one that gives the smallest readable row.",
            steps,
            [
                "Acuity is the smallest row where you read more than half the symbols correctly, written as its 20/xx (e.g. 20/25).",
                "20/20 or better is normal. A healthy eye with the right lenses usually reaches 20/20 or 20/15.",
                "Finding the sphere: start with too much plus (blurry) and reduce plus / add minus in 0.25 steps. Take each −0.25 only if you read at least half of a new row. Stop at the most plus that still gives the best row: if a step only makes letters smaller and blacker, go back.",
                "If neither eye reaches 20/20, try the astigmatism tests (Asti). If one eye stays clearly worse with every lens, an eye exam is worthwhile.",
            ]);
    }

    private const string LettersStep = "Compare one row across the two colors, using a row a line or two above your best acuity.";

    private static Guide Duochrome(ChartState s, string chart)
    {
        var steps = new List<string>
        {
            "Do this after you've found the best sphere, one eye at a time. " + OneEye,
            "Look at the black targets, not the colors: on which side are they sharper and blacker, red or green?",
        };

        steps.Add(s.Mode == Mode.Core ? LettersStep : s.DuoChart switch
        {
            DuoChart.Targets or DuoChart.CirclesOfDots => "Compare the rings of the same size on each side; the smallest size where you can see a difference is the most sensitive.",
            DuoChart.LogCircles => "Compare the O's of the same row on each side, using a row a line or two above your best acuity.",
            DuoChart.Crosses => "Compare the crosses and line groups of the same size on each side.",
            DuoChart.Combo => "Compare matching items on each side. The phone lists the letters in the boxes; Larger/Smaller resizes everything.",
            _ => LettersStep,
        });

        if (s.Mode == Mode.Duo)
        {
            steps.Add("Vertical split puts the colors side by side (green side mirrored); Horizontal split stacks them. Use whichever is easier to compare.");
        }

        return new Guide(
            $"Duochrome: {chart}",
            "Fine-tunes the sphere. The eye focuses red light slightly behind green, so whichever color looks sharper shows whether the lens has too much minus or too much plus. It works for color-blind people too, because you judge blackness, not color.",
            steps,
            [
                "Red sharper: not enough minus (or too much plus). Add −0.25 (or remove +0.25) and look again.",
                "Green sharper: too much minus. Add +0.25 (or remove −0.25) and look again.",
                "Equal: done. If it flips from red to green without ever looking equal, keep the lens that leaves red slightly sharper, so you don't end up over-minused.",
            ]);
    }

    private static Guide Astigmatism(ChartState s)
    {
        const string Fog = "Fog first, one eye at a time: from your best sphere, add plus until the best row you can read on Core is about 20/40–20/50 (often +1.00 to +1.50; go by the row, not the lens amount). This puts all the focal lines in front of the retina, where your eye can't focus them away, so the darkest lines point to the axis.";
        const string Correct = "Keep the fog in. Add −0.25 cylinder at that axis, then more in 0.25 steps, until the opposite lines turn darker; then remove 0.25. Stopping as soon as the lines look 'about equal' tends to leave the cylinder too weak.";
        const string Finish = "Remove the fog and set the sphere to the best sphere plus half the cylinder as plus, rounded toward plus (Rx steps, Remove fog), then check it with ±0.25 and the duochrome.";
        const string NoAstig = "All lines equally dark: no meaningful astigmatism in this eye; skip the cylinder.";
        string thickness = "Line thickness: pick one that's clearly visible while fogged. Thinner lines pick up smaller amounts of astigmatism.";

        return s.AstiChart switch
        {
            AstiChart.ClockDial => new Guide(
                "Clock dial",
                "Finds whether the eye has astigmatism and its axis: in an astigmatic eye, lines at one clock hour look darker than the rest.",
                [Fog, "Ask: are any of the 12 line groups darker or sharper than the others? Name the hour.", thickness],
                [NoAstig, "Darkest at hour H: minus-cylinder axis = H × 30, using the smaller hour (12 → 180, 1 → 30, 2 → 60, 3 → 90). Halfway between two hours: use the angle in between.", Correct, Finish]),

            AstiChart.AxisDial => new Guide(
                "Axis dial (5°)",
                "The clock dial with a line every 5°, for a more exact axis. The numbers are already the minus-cylinder axis (rule of 30).",
                [Fog, "Ask which line is darkest and read the number at its end. Numbers are large so you can read them while fogged, so at longer distances only every third long line has one: count from the nearest number. Long lines are 10° apart, the short lines between them 5°.", thickness],
                [NoAstig, "The number at the darkest line is the minus-cylinder axis.", Correct, Finish]),

            AstiChart.ConcentricCircles or AstiChart.ConcentricDots => new Guide(
                s.AstiChart == AstiChart.ConcentricCircles ? "Concentric circles" : "Concentric dots",
                "A quick check for astigmatism: with it, parts of the rings look darker in two opposite directions (a bow-tie), and dots smear into short lines.",
                [Fog, "Ask whether the rings look evenly dark all the way round, or darker at two opposite clock positions. Name the hours.", thickness],
                [
                    NoAstig,
                    "Darker at clock positions H and H+6: astigmatism is present. The minus-cylinder axis is 90° away from the clock-dial rule: H × 30 + 90 (dark at 3 and 9 → 180, at 12 and 6 → 90).",
                    "For an exact axis and amount, switch to the clock dial or axis dial.",
                ]),

            AstiChart.Lines => new Guide(
                "Line gratings (180/90/45/135)",
                "Compares the four main orientations side by side. A difference shows astigmatism and roughly where its axis lies.",
                [Fog, "Ask which circle of lines looks darkest or sharpest, and which looks palest.", thickness],
                [
                    "All four equal: no meaningful astigmatism.",
                    "Darkest grating labeled X: the minus-cylinder axis is 90° from it (180 → 90, 90 → 180, 45 → 135, 135 → 45).",
                    Correct,
                    "Refine the axis with the clock dial or axis dial, then remove the fog and recheck the sphere.",
                ]),

            AstiChart.CrossGrid => new Guide(
                "Cross grid",
                "Checks the two main meridians: vertical and horizontal lines should look equally dark.",
                [Fog, "Ask whether the vertical or the horizontal lines look darker.", thickness],
                [
                    "Equal: no astigmatism along 90/180 (oblique astigmatism can still exist; check the clock dial).",
                    "Vertical lines darker: minus-cylinder axis 180 (the common 'with-the-rule' type). Horizontal darker: axis 90.",
                    Correct,
                    Finish,
                ]),

            AstiChart.FanAndBlocks => new Guide(
                "Fan & blocks",
                "Finds the axis with the fan, then measures the amount with the blocks: when the cylinder is right, both block arms look the same.",
                [
                    Fog,
                    "Fan: ask which line is darkest. Its number is the minus-cylinder axis; if it has none, count from the nearest number (lines are 10° apart).",
                    "Rotate the blocks with the phone buttons until the readout shows that axis. Ask whether the two sets of block lines (up/down arms vs left/right arms) look different.",
                    thickness,
                ],
                [
                    "Both block sets equal and no fan line darker: no meaningful astigmatism.",
                    "Keep the fog in. Add −0.25 cylinder at the readout axis, step by step, until the other block set turns darker; then remove 0.25.",
                    "If they never quite match, turn the blocks 5° either way and keep the angle where they match best: that's the refined axis.",
                    Finish,
                ]),

            AstiChart.RotatingArrow => new Guide(
                "Rotating arrow",
                "Finds the axis precisely: turn the arrow until its two arms look the same; the arrow then points along the axis.",
                [
                    Fog,
                    "Rotate the arrow with the phone buttons (5° and 15° steps). Ask whether one arm looks darker than the other.",
                    "Keep turning toward the darker arm until both arms look equally dark, with the point sharpest.",
                    thickness,
                ],
                [
                    "Arms always look the same at every angle: no meaningful astigmatism.",
                    "When both arms look equal, the readout on the phone is the minus-cylinder axis.",
                    Correct.Replace("the opposite lines turn darker", "the other arm turns darker", StringComparison.Ordinal),
                    Finish,
                ]),

            _ => new Guide(
                "Cross-cylinder dots",
                "A target for refining astigmatism with a Jackson cross-cylinder (JCC): a flip lens with a handle, marked with a red line (minus axis) and a black or green line (plus axis), 45° either side of the handle. The dots look rounder and crisper when the cylinder is right. Same method as Rx steps 6–8.",
                [
                    "Without fog: best sphere plus half the cylinder as plus (Rx steps, Remove fog), with the cylinder in place. " + OneEye,
                    "Choose the JCC by acuity: 20/30 or better → ±0.25; 20/40–20/60 → ±0.50; 20/80 or worse → ±1.00.",
                    "Dot size: the smallest at which you can still see separate dots. Hold the JCC close in front of the trial lenses and flip it quickly; ask 'Which is clearer, one or two?' Both may look a little blurry.",
                    "Can't tell the flips apart? Turn the cylinder axis 20° off for a moment and flip: one view should be clearly better. If not, use axis-knob bracketing and lens swaps judged on DYOP instead.",
                    "Axis: handle along the cylinder axis, so the red and black lines straddle it. Flip; in the better view, turn the cylinder's axis toward the red line: 15° steps for −0.50 cylinder or less, 10° for −0.75 to −1.00, 5° above. Line the handle up with the new axis and repeat; when the direction reverses, halve the step.",
                    "Power: turn the JCC so its red line lies along the cylinder axis. Flip: red on the axis better → add −0.25 cylinder; black better → remove −0.25.",
                    "Sphere balancing: for every 0.50 cylinder change, move the sphere 0.25 the other way (e.g. 0.50 more minus cylinder → +0.25 sphere), as you go.",
                    "If the power changed, check the axis once more.",
                ],
                [
                    "Axis: done when both flips look equally good.",
                    "Power: done when both flips look equal (keep the current cylinder). If it reverses back and forth, take the weaker of the two.",
                    "Use the axis dial for the fogged search, not with the JCC: at the right setting the two flips are equally blurry but smeared in different directions, so lines never look equal; dots show only how blurry each view is.",
                    "Then recheck the sphere with ±0.25 (Rx steps, Sphere with the cylinder).",
                ]),
        };
    }

    private static Guide Dyop() => new(
        "DYOP (spinning rings)",
        "Measures acuity with segmented rings, one of which spins. You can't guess which ring spins from memory, so it's a quick, objective-feeling check, and it's sensitive to small lens changes.",
        [
            OneEye,
            "Ask which ring is spinning: first, second, third… The phone shows the answer. The direction doesn't matter: the DYOP developer defines the endpoint as seeing the spin, and moving the spinning ring is the check against guessing.",
            "Press Randomize after every answer, so the spinning ring changes, then press Smaller.",
            "Keep going until the spinning ring can't be picked out reliably, then step back up one size.",
            "Fine-tuning lenses (A/B): with lens A, use Fine to find the smallest size where you can still see which ring spins (20/20 → 20/19 → 20/18…). Swap to lens B and try that size and one Fine step either side. The lens that shows the spin at a smaller size is the better one; Randomize between tries so you can't follow the last spinner.",
            "For sphere, take the more-minus lens only if it wins by two Fine steps or more: your eye can focus through a little extra minus, so a one-step win isn't reliable.",
        ],
        [
            "The smallest size where the spinning ring is picked out reliably is the acuity (shown as 20/xx on the phone).",
            "Studies differ on how DYOP compares with letter charts: one found them interchangeable, another found wide differences. A laptop screen's motion blur may also cost a line. Compare lenses against each other, not against the letter chart.",
            "The gray background is the standard; the other colors are for comparison and preference.",
        ]);

    private static Guide Binocular(ChartState s) => s.BinoChart switch
    {
        BinoChart.Worth4Dot => new Guide(
            "Worth 4-dot",
            "Checks that the two eyes work together (fusion), or whether one eye is ignored (suppression) or the eyes don't line up (double vision).",
            [
                "Wear red/green glasses: red over the right eye, green over the left, over your new prescription. Dim the room.",
                "Both eyes open. Ask how many dots you see, and what colors.",
                "Try both sizes: Small (1.25°) tests central fusion, Large tests the wider field.",
            ],
            [
                "4 dots (1 red, 2 green, the bottom one mixed or alternating): normal fusion.",
                "2 red only: the left eye is being ignored (suppressed). 3 green only: the right eye is suppressed.",
                "5 dots (2 red + 3 green): double vision. Red dots to the right of the green: the eyes turn in (eso). To the left: they turn out (exo).",
                "Anything other than 4 dots is worth an eye exam; it isn't fixed by changing the sphere or cylinder alone.",
            ]),

        BinoChart.Schober => new Guide(
            "Schober test",
            "Shows whether the eyes have a tendency to drift (phoria) when each sees a different picture: the red cross should sit in the middle of the green rings.",
            [
                "Wear red/green glasses: red over the right eye, green over the left, over your new prescription.",
                "Both eyes open, look at the center. Ask where the red cross sits relative to the green rings.",
            ],
            [
                "Cross centered: no meaningful phoria.",
                "Cross shifted right: the eyes tend to turn in (esophoria). Shifted left: they tend to turn out (exophoria).",
                "Cross below center: the right eye tends upward (right hyperphoria). Above: the left eye tends upward.",
                "A small shift is common and harmless. A large shift, or one with headaches or double vision, is worth a professional check; prism may help.",
            ]),

        BinoChart.MaddoxTangent => new Guide(
            "Maddox tangent scale",
            "Measures how much the eyes tend to drift (phoria), in prism dioptres, using a Maddox rod (the ridged red lens in trial sets).",
            [
                "Put the Maddox rod over the right eye, your prescription in place, both eyes open. Look at the white dot in the center.",
                "Horizontal check: turn the rod's ridges horizontal so you see a vertical red line. Read where it crosses the horizontal scale.",
                "Vertical check: turn the ridges vertical so you see a horizontal red line. Read where it crosses the vertical scale.",
                $"The numbers are prism dioptres at the set viewing distance ({s.DistanceFt:0.#} ft). At closer distances the scale reaches further.",
            ],
            [
                "Line through the dot: no phoria in that direction.",
                "Vertical line to the right of the dot (the rod's side): esophoria (eyes tend in). To the left: exophoria (eyes tend out). The number is the amount.",
                "Horizontal line below the dot: right hyperphoria. Above: left hyperphoria.",
                "Normal at distance: about 0–2Δ exophoria and under 1Δ vertical. Larger amounts with symptoms (eye strain, double vision) are worth a professional check.",
            ]),

        _ => new Guide(
            s.BinoChart == BinoChart.FixationAnimated ? "Fixation (animated)" : "Fixation target",
            "A steady spot to look at while you work on the lenses, or while the other eye is tested; the animated version holds a child's attention.",
            [
                "Look at the center of the target and keep looking at it while the lenses are changed.",
                "Use it with the Maddox rod, cross-cylinder checks of the other eye, or any time a steady gaze matters.",
            ],
            [
                "No result to read; it only keeps the eyes still.",
            ]),
    };

    private static Guide Amsler() => new(
        "Amsler grid",
        "Checks the center of vision (the macula) for distortions, missing patches or blur that an acuity chart can miss. Used to watch for macular degeneration and other retinal problems.",
        [
            $"Sit {MoreCharts.AmslerDistanceIn:0} inches from the screen, wearing your reading glasses if you use them.",
            "Cover one eye. Look only at the center dot; don't move your eyes around the grid.",
            "While looking at the dot, notice: are all lines straight? Are all squares the same size? Are any areas blurry, faded or missing? Can you see all four corners?",
            "Repeat for the other eye. Try white on black too if one is easier to see.",
        ],
        [
            "All lines straight and complete: normal.",
            "Wavy, bent, blurry or missing areas are not fixed by glasses. If they're new or getting worse, see an eye doctor promptly.",
            "If you're at risk, check weekly with the same setup so changes are easy to notice.",
        ]);

    private static Guide ColorPlatesGuide() => new(
        "Color vision plates",
        "Screens for color-vision deficiency, by type: protan (red-weak), deutan (green-weak) and tritan (blue-yellow). Each plate hides a number in colors that someone with that deficiency can't tell apart.",
        [
            "Sit about 3–6 ft from the screen in normal room light. Both eyes together is usual; test each eye separately if you're curious.",
            "Start with the demonstration plate (plate 1). Everyone should read it; if not, the test isn't working (check the screen brightness and distance).",
            "Give about 3 seconds per plate and say the number, or 'nothing'. The phone shows what normal vision, that deficiency, and total color blindness each see.",
            "Two kinds of plate: vanishing plates (normal vision sees a number, the deficiency sees nothing) and transformation plates in digital-style digits (the deficiency sees a different number, made of part of the strokes).",
            "Show the plates in order: they go from strong (plate 2) to subtle (plate 9). Go through all plates of one type, then switch type with the radios.",
            "Every plate gets a fresh number each time it's shown, so answers can't be remembered, even when you go back to recheck a plate or test someone else.",
        ],
        [
            "All plates read correctly: normal for that type.",
            "Several strong plates missed, or transformation plates read as the second number: likely a deficiency of that type. The type with the most misses is the best guess (protan and deutan often overlap).",
            "Seeing both numbers on a transformation plate, or only part of a number, often means a mild form.",
            "Only the subtle plates missed: a mild form, or the limits of a laptop screen.",
            "Color deficiency isn't corrected by glasses. These plates are generated and the screen isn't calibrated, so confirm with a professional test if it matters (for a job, for example).",
        ]);

    /// <summary>A lens power as written on a prescription: +0.25, −0.375, plano.</summary>
    public static string Diopters(double d) =>
        Math.Abs(d) < 1e-9 ? "plano" : d.ToString("+0.00#;-0.00#", System.Globalization.CultureInfo.InvariantCulture).Replace('-', '−');

    // Charts the Rx steps can put on the laptop (the phone's 🖥 button by each step's title).
    private static readonly Action<ChartState> ShowCore = s => s.Mode = Mode.Core;
    private static readonly Action<ChartState> ShowDuo = s => s.Mode = Mode.Duo;
    private static readonly Action<ChartState> ShowAxisDial = s => { s.Mode = Mode.Asti; s.AstiChart = AstiChart.AxisDial; };
    private static readonly Action<ChartState> ShowCrossCylinderDots = s => { s.Mode = Mode.Asti; s.AstiChart = AstiChart.CrossCylinderDots; };
    private static readonly Action<ChartState> ShowBino = s => s.Mode = Mode.Bino;

    /// <summary>The order of a full trial-lens refraction, for the phone's "Rx steps" panel, each with the chart it uses.</summary>
    public static IReadOnlyList<(string Title, IReadOnlyList<string> Steps, Action<ChartState>? Show)> RefractionSequence(ChartState s)
    {
        double meters = s.DistanceFt * ChartState.MmPerFoot / 1000;
        string correction = Diopters(-1 / meters);
        string distanceNote = s.DistanceFt >= 13
            ? $"Test distance: at {s.DistanceFt:0.#} ft the correction is only {correction} D, which rounds to nothing (round toward less minus), so ignore it. Standard 20 ft charts count as infinity."
            : $"Test distance: at {s.DistanceFt:0.#} ft add {correction} D to the sphere (−1 ÷ distance in meters), then round to a 0.25 step toward less minus. That's the prescription for far distance.";
        return
        [
            ("0. Setup", [
                "Room lights on, as for a paper chart. Use the phone's Brightness slider so the chart's white looks like a sheet of white paper in that room: it shouldn't glow. Keep the same setting every session.",
                "Set the trial frame to your PD, level, with the lenses about 12–14 mm from the eye.",
                "Strongest sphere in the back cell (closest to the eye); cylinder in front so its axis can be read.",
            ], null),
            ("1. Baseline acuity (Core|DYOP)", [
                "One eye at a time: cover the left, test the right.",
                "Read with no lenses, then with current glasses. Write both of these values down."
            ], ShowCore),
            ("2. Best sphere (Core|DYOP)", [
                "Apply fog. If your uncorrected acuity is better than 20/40 then apply plus until you're around 20/40 - 20/50. If your uncorrected is worse than 20/50 then add minus until you're around 20/40 - 20/50.",
                "Perform A/B testing by holding a -.25. Approve the −0.25 only if it reads at least half of a new row, or DYOP improves at least two Fine steps smaller",
                "Letters that only look smaller and blacker are not considered an improvement. If the A/B looks equal then choose the lens with more plus.",
            ], ShowCore),
            ("3. Duochrome check (Duo)", [
                "Red sharper → add −0.25. Green sharper → add +0.25. Aim for equal, or slightly red.",
            ], ShowDuo),
            ("4. Astigmatism (Asti)", [
                "Fog first: from the best sphere, add plus until the best row you can read on Core is about 20/40–20/50. Go by the row, not the lens: often +1.00 to +1.50, more if you tolerate blur well.",
                "Switch to Axis dial: If any lines look darker then you have astigmatism. The number associated with the darker lines is your axis. If none are darker then skip to step 9.",
                "Keep the fog in. Add −0.25 cylinder and set to the angle found above. Keep adding -.25 cyl until the opposite lines turn darker (over correction); then back off −0.25. Stopping at 'About equal' is a common error resulting in stopping too early.",
                "If the darker lines move to a different position instead of the opposite one, the axis is off: recheck it before adding more cylinder."
            ], ShowAxisDial),
            ("5. Remove Fog", [
                "Remove the fog and leave the CYL lens in place.",
                "Replace your SPH lens with one that is SPH + abs(CYL / 2) .. round toward more plus",
                "example: -1.00 SPH, -.75 CYL.  half of cyl is .375. added to SPH is -.625. Rounded is -.50 for your new SPH. You keep your -.75 CYL.",
                "example2: +2.00 SPH, -.75 CYL.  half of cyl is .375. added to SPH is +2.375. Rounded is +2.50 for your new SPH. You keep your -.75 CYL.",
            ], null),
            ("6. Choose a JCC", [
                "Determine acuity via Core or DYOP.",
                "If 20/30 or better then choose a .25 JCC.",
                "20/40 to 20/60 choose a .50 JCC.",
                "20/80 or worse choose a 1.00 JCC.",
                "When using a JCC, make sure to use the Cross-Cylinder Dots pattern and not the DYOP or Axis Dial. This is because the JCC will flip axis, so we need a pattern with small circles rather than lines or movement. Choose dot sizes as small as you can still discern.",
                "If someone struggles to tell the difference between flips then temporarily turn the CYL axis 20° off and flip. One view should be clearly better. If it isn't, use axis-knob bracketing and lens swaps with DYOP instead of JCC flips."
            ], ShowCore),
            ("7. Refine Astigmatism - CYL Axis", [
                "If locking onto the ideal axis by spinning the adjuster resulted in a confident ideal axis then you can skip this step and move to refining the CYL power.",
                "Position the JCC so the handle points along the CYL axis. The red and black lines sit 45° either side of the CYL line.",
                "Flip the JCC without changing its axis. Ask which was better (both may be blurry)",
                "In the better view, note which side the red line is on, and turn the CYL lens's axis toward the red line:",
                "15° steps for −0.50 cylinder or less; 10° steps for −0.75 to −1.00; 5° steps for stronger than -1.00 (eg -1.25)",
                "Line the JCC handle up with the new CYL axis and repeat. When the direction reverses, halve the step.",
                "When both views look equal, you've found the axis."
            ], ShowCrossCylinderDots),
            ("8. Refine Astigmatism - CYL Power", [
                "Line up the JCC's red line with the CYL axis.",
                "Flip the JCC without changing its axis. Ask which was better (both may be blurry)",
                "If Red is better then add -.25 CYL. If black is better then remove -.25 CYL. If equal then your current CYL is ideal." ,
                "Sphere balancing: For every 0.50 cylinder modification, adjust the sphere in the opposite direction by 0.25.",
                "Repeat until the views look equal, or when it reverses back; if it reverses, take the weaker of the last two.",
                "If the CYL Power was modified then repeat step 7 to determine if the axis can be improved." ,
            ], ShowCrossCylinderDots),
            ("9. Sphere with the cylinder", [
                "Hold +0.25 in front of the frame: keep it if the chart is no worse. Otherwise hold −0.25: keep it only if you read at least half of a new row.",
                "Duochrome check with the cylinder in place. Red clearly sharper here means the sphere is over-minused.",
                "DYOP can confirm the ±0.25: take the extra minus only if it shows the spin at least two Fine steps smaller.",
                "If the sphere moved 0.50 or more, repeat step 8."
            ], ShowCore),
            ("10. Left eye", [
                "Cover the right eye and repeat steps 1–9.",
                "The two axes usually mirror each other, adding up to about 180 (e.g. 95 and 85). If they don't, recheck the axis of the eye that looks off.",
            ], null),
            ("11. Binocular balance", [
                "Both eyes open: add +0.75 to each eye (about 20/40).",
                "Compare the eyes by covering them alternately; add +0.25 to the clearer eye until they match.",
                "Remove plus from both eyes together in 0.25 steps until the best binocular acuity.",
            ], ShowCore),
            ("12. Binocular checks (Bino)", [
                "Worth 4-dot for fusion and suppression; Maddox rod or Schober for eye alignment.",
            ], ShowBino),
            ("13. Near (from about age 40)", [
                "Find the reading add on top of the distance prescription. SofaScript doesn't do near testing.",
            ], null),
            ("14. Final corrections", [
                distanceNote,
                "Comparing with an older prescription? Do it at the chart, before any distance correction.",
                "Above ±4.00 D, adjust for vertex distance if the final glasses or contacts sit at a different distance: F ÷ (1 − d·F), d in meters.",
                "Use one lens per power where your set allows; stacking several lenses adds small errors.",
                "A home refraction doesn't check eye health; an occasional full eye exam is still worthwhile.",
            ], null),
        ];
    }
}
