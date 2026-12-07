using SofaScript.Charts;
using SofaScript.Components;
using SofaScript.Host;
using SofaScript.State;

namespace SofaScript.Tests;

public sealed class ChartTests : IDisposable
{
    /// <summary>Inspiron 16 5620 panel at 100% scaling.</summary>
    private const double PxPerMm = 141.5 / 25.4;

    private static readonly Viewing At20Ft = new(1920, 1200, PxPerMm, 20 * ChartState.MmPerFoot);

    private readonly string _settingsPath = Path.Combine(Path.GetTempPath(), $"sofa-test-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_settingsPath);

    private ChartState NewState()
    {
        var host = new HostInfo("http://test/admin", [], "<svg/>", [new PanelSize(344.68, 215.43)]);
        var state = new ChartState(new SettingsStore(_settingsPath), host);
        state.SetViewport(1920, 1200, 1920, 1200, 1);
        return state;
    }

    [Fact]
    public void Letter_20_20_at_20_feet_is_8_87_mm()
    {
        double mm = At20Ft.LetterPx(20) / PxPerMm;
        Assert.InRange(mm, 8.86, 8.88);
    }

    [Fact]
    public void Page_starting_at_20_70_reaches_at_least_20_25()
    {
        var rows = CoreLayoutEngine.FitRows(At20Ft, Acuity.IndexOf(70)).Select(i => Acuity.Rows[i]).ToList();
        Assert.Equal(70, rows[0]);
        Assert.Contains(25, rows);
    }

    [Theory]
    [InlineData(0, 180)]
    [InlineData(60, 60)]
    [InlineData(90, 90)]
    [InlineData(180, 180)]
    [InlineData(270, 90)]
    [InlineData(-30, 150)]
    public void Axis_labels_follow_rule_of_30(int clockDegrees, int expected) =>
        Assert.Equal(expected, Axis.Label(clockDegrees));

    [Fact]
    public void Duochrome_rows_have_even_letter_counts()
    {
        var layout = CoreLayoutEngine.Compute(At20Ft, Acuity.IndexOf(100), null, false, duochrome: true);
        Assert.All(layout.Rows, r => Assert.Equal(0, r.Xs.Length % 2));
    }

    [Fact]
    public void Equal_spacing_aligns_columns()
    {
        var layout = CoreLayoutEngine.Compute(At20Ft, Acuity.IndexOf(70), null, equalSpacing: true, duochrome: false);
        var centers = layout.Rows.Select(r => r.Xs.Select(x => Math.Round(x + (r.Size / 2), 3)).ToArray()).ToList();
        Assert.All(centers, c => Assert.Equal(centers[0], c));
    }

    [Fact]
    public void Crowding_boxes_on_every_row_do_not_overlap()
    {
        var layout = CoreLayoutEngine.Compute(At20Ft, Acuity.IndexOf(70), null, false, false, crowding: true);
        Assert.True(layout.Rows.Count >= 3);
        const double pad = CoreLayoutEngine.CrowdingGap + CoreLayoutEngine.CrowdingBar;
        for (int k = 1; k < layout.Rows.Count; k++)
        {
            var above = layout.Rows[k - 1];
            var below = layout.Rows[k];
            Assert.True(above.Y + above.Size + (pad * above.Size) < below.Y - (pad * below.Size));
        }

        var first = layout.Rows[0];
        var last = layout.Rows[^1];
        Assert.True(first.Y - (pad * first.Size) >= 0);
        Assert.True(last.Y + last.Size + (pad * last.Size) <= At20Ft.H);
    }

    [Fact]
    public void Stacked_duo_letters_fit_in_one_band()
    {
        var state = NewState();
        state.Update(s => { s.Mode = Mode.Duo; s.DuoChart = DuoChart.Letters; s.DuoSplit = DuoSplit.Horizontal; });
        var layout = state.GetCoreLayout();
        Assert.All(layout.Rows, r => Assert.True(r.Y + r.Size <= 600));
        Assert.All(layout.Rows, r => Assert.InRange(r.Xs.Length, 1, CoreLayoutEngine.MaxLetters));
    }

    [Fact]
    public void Combo_shows_letter_rows_largest_first()
    {
        var state = NewState();
        state.Update(s => { s.Mode = Mode.Duo; s.DuoChart = DuoChart.Combo; });
        var tall = DuoCharts.ComboLetters(state).Select(r => r.Denominator).ToList();
        Assert.Equal([40, 30, 25, 20], tall);
        state.Update(s => s.DuoSplit = DuoSplit.Horizontal);
        Assert.NotEmpty(DuoCharts.ComboLetters(state));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Rows_never_exceed_six_letters_and_stay_inside_the_margins(bool duochrome, bool crowding)
    {
        for (int top = 0; top < Acuity.Rows.Length; top++)
        {
            var layout = CoreLayoutEngine.Compute(At20Ft, top, null, false, duochrome, crowding: crowding);
            foreach (var r in layout.Rows)
            {
                Assert.InRange(r.Xs.Length, 1, 6);
                double pad = crowding ? 0.7 * r.Size : 0;
                if (r.Xs.Length > 1)
                {
                    Assert.True(r.Xs[0] - pad >= 100 - 0.001);
                    Assert.True(r.Xs[^1] + r.Size + pad <= At20Ft.W - 100 + 0.001);
                }
            }
        }

        var small = CoreLayoutEngine.Compute(At20Ft, Acuity.IndexOf(20), null, false, duochrome, crowding: crowding);
        Assert.Equal(6, small.Rows[0].Xs.Length);
    }

    [Fact]
    public void Combo_up_makes_letter_rows_larger()
    {
        var state = NewState();
        state.Update(s => { s.Mode = Mode.Duo; s.DuoChart = DuoChart.Combo; });
        int smallest = DuoCharts.ComboLetters(state).Last().Denominator;
        state.Up();
        Assert.Equal(1, state.ComboStep);
        Assert.Equal(25, DuoCharts.ComboLetters(state).Last().Denominator);
        Assert.Equal(20, smallest);
        state.Down();
        state.Down();
        Assert.Equal(15, DuoCharts.ComboLetters(state).Last().Denominator);
    }

    [Theory]
    [InlineData(ColorDeficiency.Protan, 0)]
    [InlineData(ColorDeficiency.Deutan, 1)]
    [InlineData(ColorDeficiency.Tritan, 2)]
    public void Plate_colors_differ_only_in_the_missing_cone(ColorDeficiency type, int cone)
    {
        static double[] Linear(string hex) => Enumerable.Range(0, 3)
            .Select(i => Convert.ToInt32(hex.Substring(1 + (2 * i), 2), 16) / 255.0)
            .Select(c => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4))
            .ToArray();

        var plates = ColorPlates.Generate(type, 1234);
        Assert.Equal(ColorPlates.PlatesPerType + 1, plates.Count);
        foreach (var plate in plates.Skip(1))
        {
            for (int shade = 0; shade < plate.Figure.Length; shade++)
            {
                var fig = ColorPlates.ToLms(Linear(plate.Figure[shade]));
                var bg = ColorPlates.ToLms(Linear(plate.Background[shade]));
                double Diff(int c) => Math.Abs(fig[c] - bg[c]) / bg[c];
                for (int other = 0; other < 3; other++)
                {
                    if (other != cone)
                    {
                        Assert.True(Diff(other) < 0.02, $"{type} plate {plate.Normal}: cone {other} differs by {Diff(other):P1}");
                    }
                }

                Assert.True(Diff(cone) > 0.03, $"{type} plate {plate.Normal}: cone {cone} differs only by {Diff(cone):P1}");

                if (plate.IsTransformation)
                {
                    // Shared strokes stand out from the background on a cone the deficient eye still has.
                    var shared = ColorPlates.ToLms(Linear(plate.Shared[shade]));
                    int visible = type == ColorDeficiency.Tritan ? 0 : 2;
                    Assert.True(Math.Abs(shared[visible] - bg[visible]) / bg[visible] > 0.05);
                }
            }
        }

        Assert.Contains(plates, p => p.IsTransformation);
        Assert.Contains(plates.Skip(1), p => !p.IsTransformation);
    }

    [Fact]
    public void Transformation_numbers_use_a_subset_of_the_segments()
    {
        foreach (var type in Enum.GetValues<ColorDeficiency>())
        {
            for (int seed = 0; seed < 20; seed++)
            {
                foreach (var plate in ColorPlates.Generate(type, seed).Where(p => p.IsTransformation))
                {
                    Assert.Equal(plate.Normal.Length, plate.Deficient.Length);
                    Assert.NotEqual(plate.Normal, plate.Deficient);
                    for (int i = 0; i < plate.Normal.Length; i++)
                    {
                        string all = ColorPlates.SegmentDigits[plate.Normal[i]];
                        Assert.All(ColorPlates.SegmentDigits[plate.Deficient[i]], seg => Assert.Contains(seg, all));
                    }
                }
            }
        }
    }

    [Fact]
    public void Every_plate_shown_gets_a_fresh_number()
    {
        var state = NewState();
        state.Update(s => { s.Mode = Mode.More; s.MoreChart = MoreChart.ColorPlates; });
        Assert.Equal(0, state.PlateIndex);

        var demo = state.Plates[0];
        state.SetPlateType(ColorDeficiency.Deutan);
        Assert.Equal(0, state.PlateIndex);
        Assert.NotEqual(demo.Seed, state.Plates[0].Seed);

        // Next then Prev comes back to plate 1 with a new number and layout.
        demo = state.Plates[0];
        state.Down();
        Assert.Equal(1, state.PlateIndex);
        state.Up();
        Assert.Equal(0, state.PlateIndex);
        Assert.NotEqual(demo.Seed, state.Plates[0].Seed);

        // Leaving and coming back to the plates starts again at plate 1.
        state.Down();
        state.Update(s => s.MoreChart = MoreChart.Amsler);
        state.Update(s => s.MoreChart = MoreChart.ColorPlates);
        Assert.Equal(0, state.PlateIndex);
    }

    [Theory]
    [InlineData(Mode.Duo)]
    [InlineData(Mode.Asti)]
    public void Contrast_fades_the_marks_in_every_black_ink_mode(Mode mode)
    {
        var state = NewState();
        state.Update(s => { s.Mode = mode; s.Contrast = 0.25; });
        double opacity = SvgWriter.OpacityForContrast(0.25);

        // Black at opacity α over a background leaves (1 − α)^2.2 of its luminance: 75% for 25% contrast.
        Assert.Equal(0.75, Math.Pow(1 - opacity, 2.2), 6);
        Assert.Contains($"opacity='{opacity.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}'", ChartRenderer.Render(state));
    }

    [Theory]
    [InlineData(20, 7.64)]
    [InlineData(30, 9.61)]
    [InlineData(40, 11.31)]
    [InlineData(200, 28.1)]
    public void Dyop_sizes_follow_the_published_conversion(int denominator, double arcMin)
    {
        Assert.Equal(arcMin, DyopChart.DiameterArcMin(denominator), 1);
    }

    [Fact]
    public void Dyop_ignores_brightness_and_contrast()
    {
        var state = NewState();
        state.Update(s => { s.Mode = Mode.Dyop; s.Contrast = 0.25; s.Brightness = 0.5; });
        Assert.DoesNotContain("opacity=", ChartRenderer.Render(state));
        Assert.False(state.Dimmed);
        state.Update(s => s.Mode = Mode.Core);
        Assert.True(state.Dimmed);
    }

    private static ChartState Updated(ChartState state, Action<ChartState> change)
    {
        state.Update(change);
        return state;
    }

    [Fact]
    public void Rx_steps_put_their_chart_on_the_laptop()
    {
        var state = NewState();
        var steps = Instructions.RefractionSequence(state);
        void Show(string prefix) => state.Update(steps.Single(st => st.Title.StartsWith(prefix, StringComparison.Ordinal)).Show!);

        Show("4.");
        Assert.Equal((Mode.Asti, AstiChart.AxisDial), (state.Mode, state.AstiChart));
        Show("7.");
        Assert.Equal((Mode.Asti, AstiChart.CrossCylinderDots), (state.Mode, state.AstiChart));
        Show("3.");
        Assert.Equal(Mode.Duo, state.Mode);
        Show("2.");
        Assert.Equal(Mode.Core, state.Mode);
        Assert.Null(steps.Single(st => st.Title.StartsWith("5.", StringComparison.Ordinal)).Show);

        // The bigger cluster: a hexagon of 5 rings is 91 dots.
        string svg = ChartRenderer.Render(Updated(state, s => { s.Mode = Mode.Asti; s.AstiChart = AstiChart.CrossCylinderDots; }));
        Assert.Equal(91, (svg.Length - svg.Replace("<circle", string.Empty).Length) / "<circle".Length);
    }

    [Fact]
    public void Randomize_tells_the_laptop_to_beep()
    {
        var state = NewState();
        int beeps = 0;
        state.Randomized += () => beeps++;
        state.Down();
        Assert.Equal(0, beeps);
        state.Randomize();
        state.Update(s => s.Mode = Mode.Dyop);
        state.Randomize();
        Assert.Equal(2, beeps);
    }

    [Fact]
    public void Dyop_fine_steps_go_one_at_a_time_and_the_ladder_still_jumps()
    {
        var state = NewState();
        state.Update(s => s.Mode = Mode.Dyop);
        state.SetDyopDenominator(20);
        state.FineDyop(-1);
        Assert.Equal(19, state.DyopDenominator);
        state.FineDyop(-1);
        Assert.Equal(18, state.DyopDenominator);
        Assert.True(DyopChart.DiameterArcMin(18) < DyopChart.DiameterArcMin(19));

        state.Up();     // Larger: next ladder size above 20/18
        Assert.Equal(20, state.DyopDenominator);
        state.Down();   // Smaller: next ladder size below 20/20
        Assert.Equal(15, state.DyopDenominator);

        Assert.Equal(45, DyopChart.FineStep(40, 1));
        Assert.Equal(39, DyopChart.FineStep(40, -1));
        Assert.Equal(40, DyopChart.FineStep(45, -1));
        Assert.Equal(110, DyopChart.FineStep(100, 1));
        Assert.Equal(10, DyopChart.FineStep(10, -1));
    }

    [Fact]
    public void Brightness_is_saved_and_restored()
    {
        var state = NewState();
        state.Update(s => s.Brightness = 0.45);
        Assert.Equal(0.45, NewState().Brightness, 6);
        Assert.Equal(Math.Pow(0.45, 1 / 2.2), state.BrightnessFilter, 6);
    }

    [Fact]
    public void Core_starts_at_20_60()
    {
        var state = NewState();
        Assert.Equal(60, state.GetCoreLayout().Page[0].Denominator);
    }

    [Fact]
    public void Every_test_has_instructions()
    {
        var state = NewState();
        var seen = new HashSet<string>();

        void Check()
        {
            var guide = Instructions.For(state);
            Assert.False(string.IsNullOrWhiteSpace(guide.Title));
            Assert.False(string.IsNullOrWhiteSpace(guide.Purpose));
            Assert.NotEmpty(guide.Steps);
            Assert.NotEmpty(guide.Results);
            seen.Add(guide.Title);
        }

        foreach (var bg in Enum.GetValues<ChartBackground>())
        {
            state.Update(s => { s.Mode = Mode.Core; s.Background = bg; });
            Check();
        }

        foreach (var d in Enum.GetValues<DuoChart>()) { state.Update(s => { s.Mode = Mode.Duo; s.DuoChart = d; }); Check(); }
        foreach (var a in Enum.GetValues<AstiChart>()) { state.Update(s => { s.Mode = Mode.Asti; s.AstiChart = a; }); Check(); }
        foreach (var b in Enum.GetValues<BinoChart>()) { state.Update(s => { s.Mode = Mode.Bino; s.BinoChart = b; }); Check(); }
        foreach (var m in Enum.GetValues<MoreChart>()) { state.Update(s => { s.Mode = Mode.More; s.MoreChart = m; }); Check(); }
        state.Update(s => s.Mode = Mode.Dyop);
        Check();

        // Every astigmatism chart has its own instructions.
        Assert.True(seen.Count >= Enum.GetValues<AstiChart>().Length + 8);
    }

    [Fact]
    public void Mid_gray_is_half_luminance() => Assert.Equal("#BCBCBC", Colors.Gray(0.5));

    [Fact]
    public void Back_disconnects_phone_and_reconnect_resumes_testing()
    {
        var state = NewState();
        int epoch = state.AdminConnect();
        Assert.Equal(AppScreen.Testing, state.Screen);

        state.Back();
        Assert.Equal(AppScreen.Launch, state.Screen);
        Assert.NotEqual(epoch, state.ConnectionEpoch);

        Assert.Equal(state.ConnectionEpoch, state.AdminConnect());
        Assert.Equal(AppScreen.Testing, state.Screen);
    }

    [Fact]
    public void Isolated_row_moves_with_up_and_down_and_stays_on_page()
    {
        var state = NewState();
        int last = Acuity.Rows.Length - 1;
        state.ToggleIsolate(last - 1);
        state.Down();
        Assert.Equal(last, state.Isolated);
        Assert.Contains(state.GetCoreLayout().Page, r => r.Index == last);
        state.ToggleIsolate(last);
        Assert.Null(state.Isolated);
    }

    [Fact]
    public void Every_chart_renders()
    {
        var state = NewState();
        string? dumpDir = Environment.GetEnvironmentVariable("SOFA_DUMP_DIR");

        void Check(string name)
        {
            var svg = ChartRenderer.Render(state);
            Assert.StartsWith("<svg", svg);
            Assert.EndsWith("</svg>", svg);
            if (dumpDir is not null)
            {
                Directory.CreateDirectory(dumpDir);
                File.WriteAllText(Path.Combine(dumpDir, $"{name}.svg"), svg);
            }
        }

        foreach (var o in Enum.GetValues<Optotype>())
        {
            state.SetOptotype(o);
            Check($"core-{o}");
        }

        state.SetOptotype(Optotype.Sloan);
        state.Update(s => s.Background = ChartBackground.Duochrome);
        Check("core-duochrome");
        state.Update(s => { s.Background = ChartBackground.Black; s.Contrast = 0.25; });
        Check("core-black-25");
        state.Update(s => { s.Background = ChartBackground.White; s.Contrast = 1; s.EqualSpacing = true; });
        Check("core-equal");
        state.Update(s => { s.EqualSpacing = false; s.Crowding = true; });
        state.ToggleIsolate(Acuity.IndexOf(30));
        Check("core-isolated-crowded");

        state.ToggleIsolate(Acuity.IndexOf(30));
        Check("core-crowded");
        state.Update(s => s.Crowding = false);
        while (state.GetCoreLayout().Page[0].Denominator > 20)
        {
            state.Down();
        }

        Check("core-small-rows");
        while (state.GetCoreLayout().Page[0].Denominator < 60)
        {
            state.Up();
        }

        foreach (var (mode, values, apply) in new (Mode, Array, Action<ChartState, object>)[]
        {
            (Mode.Duo, Enum.GetValues<DuoChart>(), (s, v) => s.DuoChart = (DuoChart)v),
            (Mode.Asti, Enum.GetValues<AstiChart>(), (s, v) => s.AstiChart = (AstiChart)v),
            (Mode.Bino, Enum.GetValues<BinoChart>(), (s, v) => s.BinoChart = (BinoChart)v),
            (Mode.More, Enum.GetValues<MoreChart>(), (s, v) => s.MoreChart = (MoreChart)v),
        })
        {
            foreach (var value in values)
            {
                state.Update(s => { s.Mode = mode; apply(s, value!); });
                Check($"{mode}-{value}".ToLowerInvariant());
            }
        }

        state.Update(s => { s.Mode = Mode.Duo; s.DuoSplit = DuoSplit.Horizontal; });
        foreach (var chart in Enum.GetValues<DuoChart>())
        {
            state.Update(s => s.DuoChart = chart);
            Check($"duo-h-{chart}".ToLowerInvariant());
        }

        state.Update(s => s.Mode = Mode.Dyop);
        Check("dyop");
        Assert.InRange(state.DyopRingCount(), 1, 4);
        Assert.InRange(state.DyopSpin, 0, state.DyopRingCount() - 1);
    }
}
