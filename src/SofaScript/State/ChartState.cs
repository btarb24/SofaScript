using SofaScript.Charts;
using SofaScript.Host;

namespace SofaScript.State;

/// <summary>
/// The single source of truth shared by the laptop display and every phone. Mutate only through
/// <see cref="Update"/> or the command methods so changes are serialized and everyone re-renders.
/// </summary>
public sealed class ChartState
{
    public const double MmPerFoot = 304.8;

    /// <summary>Fallback when EDID is unavailable: 16" 16:10 1920×1200 panel ≈ 141.5 PPI.</summary>
    private const double FallbackDevicePxPerMm = 141.5 / 25.4;

    private readonly object _gate = new();
    private readonly SettingsStore _store;
    private readonly Random _rng = new();
    private Settings _saved;
    private IReadOnlyList<Plate>? _plates;
    private MoreChart _moreChart = MoreChart.Amsler;

    public ChartState(SettingsStore store, HostInfo host)
    {
        _store = store;
        Host = host;
        _saved = store.Load();
        DistanceFt = _saved.DistanceFt;
        Mirror = _saved.Mirror;
        CalibratedPxPerMm = _saved.CssPxPerMm;
        Brightness = Math.Clamp(_saved.Brightness, MinBrightness, 1);
        PlateSeed = _rng.Next();
        RegenerateSymbols();
    }

    public event Action? Changed;

    /// <summary>Randomize was pressed (phone or laptop key): the laptop beeps to confirm it arrived.</summary>
    public event Action? Randomized;

    public HostInfo Host { get; }

    // ---- Connection ----
    public AppScreen Screen { get; private set; } = AppScreen.Launch;

    /// <summary>Incremented by Back; phones whose epoch differs show "Disconnected".</summary>
    public int ConnectionEpoch { get; private set; }

    // ---- Display geometry (reported by the laptop page) ----
    public double ViewportW { get; private set; } = 1920;
    public double ViewportH { get; private set; } = 1200;
    public double ScreenCssW { get; private set; } = 1920;
    public double ScreenCssH { get; private set; } = 1200;
    public double Dpr { get; private set; } = 1;

    // ---- Persisted settings ----
    public double DistanceFt { get; set; }
    public bool Mirror { get; set; }

    /// <summary>Chart luminance as a fraction of full (white stays white, only dimmer), for matching the room's light.</summary>
    public double Brightness { get; set; } = 1.0;
    public const double MinBrightness = 0.10;

    /// <summary>CSS brightness() multiplies the gamma-encoded values, so the luminance fraction is raised to 1/2.2.</summary>
    public double BrightnessFilter => Math.Pow(Brightness, 1 / 2.2);

    /// <summary>
    /// The dimming filter in effect: none for DYOP, whose sizes are calibrated at full brightness and contrast,
    /// and whose spinning ring would otherwise be re-filtered on every animation frame.
    /// </summary>
    public bool Dimmed => Brightness < 1 && Mode != Mode.Dyop;
    public double? CalibratedPxPerMm { get; set; }

    public double EstimatedPxPerMm
    {
        get
        {
            var panels = Host.PanelSizesMm;
            if (panels.Count == 0)
            {
                return FallbackDevicePxPerMm / Dpr;
            }

            double ratio = ScreenCssW / ScreenCssH;
            var best = panels.MinBy(p => Math.Abs(p.Width / p.Height - ratio));
            return ScreenCssW / best.Width;
        }
    }

    /// <summary>CSS pixels per physical millimetre on the laptop screen.</summary>
    public double PxPerMm => CalibratedPxPerMm ?? EstimatedPxPerMm;

    public Viewing Viewing => new(ViewportW, ViewportH, PxPerMm, DistanceFt * MmPerFoot);

    public Mode Mode { get; set; } = Mode.Core;

    // ---- Core ----
    public Optotype Optotype { get; private set; } = Optotype.Sloan;
    public ChartBackground Background { get; set; } = ChartBackground.White;
    public double Contrast { get; set; } = 1.0;
    public bool EqualSpacing { get; set; }
    public bool Crowding { get; set; }
    public bool RowLabels { get; set; } = true;
    public int CoreTop { get; private set; } = Acuity.IndexOf(60);
    public int? Isolated { get; private set; }
    public string[][] CoreSymbols { get; private set; } = [];

    /// <summary>Duo stacked letters: [band 0 = red top, 1 = green bottom][row index][5 symbols].</summary>
    public string[][][] BandSymbols { get; private set; } = [];

    // ---- Duo ----
    public DuoChart DuoChart { get; set; } = DuoChart.Targets;
    public DuoSplit DuoSplit { get; set; } = DuoSplit.Vertical;

    /// <summary>Combo chart size: 0 = default, positive = larger.</summary>
    public int ComboStep { get; private set; }

    /// <summary>Letter/number rows for the Duo combo chart.</summary>
    public string[][] ComboSymbols { get; private set; } = [];

    // ---- Asti ----
    public AstiChart AstiChart { get; set; } = AstiChart.AxisDial;
    public double AstiThickness { get; set; } = 0.75;

    /// <summary>Clock angle in degrees (0 = 12:00, clockwise) for the rotatable charts.</summary>
    public int AstiAngle { get; private set; }

    // ---- DYOP ----
    /// <summary>Current ring size as 20/xx: any whole number, so fine steps can go between the ladder sizes.</summary>
    public int DyopDenominator { get; private set; } = 40;
    public int DyopSpin { get; private set; }
    public bool DyopClockwise { get; private set; } = true;
    public DyopColors DyopColors { get; set; } = DyopColors.BlackWhiteOnGray;

    // ---- Bino ----
    public BinoChart BinoChart { get; set; } = BinoChart.Worth4Dot;
    public bool WorthLarge { get; set; }

    // ---- More ----
    /// <summary>Switching to the color plates starts a new run: plate 1, fresh numbers.</summary>
    public MoreChart MoreChart
    {
        get => _moreChart;
        set
        {
            if (value == MoreChart.ColorPlates && _moreChart != MoreChart.ColorPlates)
            {
                PlateIndex = 0;
                NewPlateNumbers();
            }

            _moreChart = value;
        }
    }

    public bool AmslerInverted { get; set; }
    public int PlateIndex { get; private set; }
    public int PlateSeed { get; private set; }
    public ColorDeficiency PlateType { get; private set; } = ColorDeficiency.Protan;
    public IReadOnlyList<Plate> Plates => _plates ??= ColorPlates.Generate(PlateType, PlateSeed);
    public bool ShowsPlate => Mode == Mode.More && MoreChart == MoreChart.ColorPlates;

    // ---- Derived ----
    public bool UsesCoreRows => Mode == Mode.Core || (Mode == Mode.Duo && DuoChart == DuoChart.Letters);
    /// <summary>Duo mode with red on top and green below: two copies of the chart, one per band.</summary>
    public bool DuoStacked => Mode == Mode.Duo && DuoSplit == DuoSplit.Horizontal;

    /// <summary>Rows straddle a red/green boundary down the middle, so they need an even letter count.</summary>
    public bool CoreIsDuo => (Mode == Mode.Core && Background == ChartBackground.Duochrome)
        || (Mode == Mode.Duo && DuoChart == DuoChart.Letters && !DuoStacked);

    public bool CoreCrowded => Mode == Mode.Core && Crowding;

    /// <summary>The area the letter rows are laid out in: the whole screen, or one band when stacked.</summary>
    private Viewing RowsViewing => DuoStacked ? Viewing with { H = ViewportH / 2 } : Viewing;

    public CoreLayout GetCoreLayout() =>
        CoreLayoutEngine.Compute(RowsViewing, CoreTop, Isolated, EqualSpacing, CoreIsDuo, Optotypes.Protrusion(Optotype), CoreCrowded);

    public int DyopRingCount() => DyopChart.RingCount(Viewing, DyopDenominator);

    // ---- Commands ----
    public void Update(Action<ChartState> change)
    {
        lock (_gate)
        {
            change(this);
            var now = new Settings(DistanceFt, Mirror, CalibratedPxPerMm, Brightness);
            if (now != _saved)
            {
                _store.Save(now);
                _saved = now;
            }
        }

        Changed?.Invoke();
    }

    /// <summary>A phone joined: leave the launch page. Returns the epoch the phone belongs to.</summary>
    public int AdminConnect()
    {
        Update(s =>
        {
            if (s.Screen == AppScreen.Launch)
            {
                s.Screen = AppScreen.Testing;
            }
        });
        return ConnectionEpoch;
    }

    public void Back() => Update(s =>
    {
        s.Screen = AppScreen.Launch;
        s.ConnectionEpoch++;
    });

    public void SetViewport(double w, double h, double screenW, double screenH, double dpr) => Update(s =>
    {
        s.ViewportW = w;
        s.ViewportH = h;
        s.ScreenCssW = screenW;
        s.ScreenCssH = screenH;
        s.Dpr = dpr;
        s.ClampDyopSpin();
    });

    public void SetOptotype(Optotype o) => Update(s =>
    {
        s.Optotype = o;
        s.RegenerateSymbols();
    });

    public void Randomize()
    {
        Update(s =>
        {
            if (s.Mode == Mode.Dyop)
            {
                s.RandomizeSpin();
            }
            else if (s.ShowsPlate)
            {
                // Nothing to do: every plate already gets a fresh number each time it is shown.
            }
            else
            {
                s.RegenerateSymbols();
            }
        });
        Randomized?.Invoke();
    }

    /// <summary>Larger targets.</summary>
    public void Up() => Update(s => s.Step(-1));

    /// <summary>Smaller targets.</summary>
    public void Down() => Update(s => s.Step(+1));

    public void SetPlateType(ColorDeficiency type) => Update(s =>
    {
        s.PlateType = type;
        s.PlateIndex = 0;
        s.NewPlateNumbers();
    });

    public void ToggleIsolate(int rowIndex) => Update(s => s.Isolated = s.Isolated == rowIndex ? null : rowIndex);

    public void RotateAsti(int degrees) => Update(s => s.AstiAngle = (((s.AstiAngle + degrees) % 180) + 180) % 180);

    public void SetDyopDenominator(int denominator) => Update(s => s.SetDyopDenominatorUnlocked(denominator));

    /// <summary>One fine step: <paramref name="direction"/> −1 = smaller ring (20/20 → 20/19), +1 = larger.</summary>
    public void FineDyop(int direction) => Update(s => s.SetDyopDenominatorUnlocked(DyopChart.FineStep(s.DyopDenominator, direction)));

    private void Step(int direction)
    {
        switch (Mode)
        {
            case Mode.Dyop:
                // Larger/Smaller jump to the next ladder size, from wherever fine steps have left the ring.
                int target = direction < 0
                    ? Acuity.DyopRows.Where(d => d > DyopDenominator).DefaultIfEmpty(DyopChart.MaxDenominator).Min()
                    : Acuity.DyopRows.Where(d => d < DyopDenominator).DefaultIfEmpty(DyopChart.MinDenominator).Max();
                SetDyopDenominatorUnlocked(target);
                break;
            case Mode.Duo when DuoChart == DuoChart.Combo:
                ComboStep = Math.Clamp(ComboStep - direction, DuoCharts.ComboMinStep, DuoCharts.ComboMaxStep);
                break;
            case Mode.More when MoreChart == MoreChart.ColorPlates:
                int next = Math.Clamp(PlateIndex + direction, 0, Plates.Count - 1);
                if (next != PlateIndex)
                {
                    // Plates go in order (strong to subtle), but each one shown gets a fresh number and dot
                    // layout, so answers can't be remembered, even when going back to recheck a plate.
                    NewPlateNumbers();
                    PlateIndex = next;
                }

                break;
            default:
                if (UsesCoreRows)
                {
                    StepCore(direction);
                }

                break;
        }
    }

    private void NewPlateNumbers()
    {
        PlateSeed = _rng.Next();
        _plates = null;
    }

    private void SetDyopDenominatorUnlocked(int denominator)
    {
        DyopDenominator = Math.Clamp(denominator, DyopChart.MinDenominator, DyopChart.MaxDenominator);
        ClampDyopSpin();
    }

    private void StepCore(int direction)
    {
        int last = Acuity.Rows.Length - 1;
        if (Isolated is int current)
        {
            int next = Math.Clamp(current + direction, 0, last);
            Isolated = next;
            if (next < CoreTop)
            {
                CoreTop = next;
            }

            while (CoreTop < next && !CoreLayoutEngine.FitRows(RowsViewing, CoreTop, Optotypes.Protrusion(Optotype), CoreCrowded).Contains(next))
            {
                CoreTop++;
            }
        }
        else
        {
            CoreTop = Math.Clamp(CoreTop + direction, 0, last);
        }
    }

    private void ClampDyopSpin()
    {
        if (DyopSpin >= DyopRingCount())
        {
            RandomizeSpin();
        }
    }

    private void RandomizeSpin()
    {
        int n = DyopRingCount();
        if (n <= 1)
        {
            DyopSpin = 0;
        }
        else
        {
            int next;
            do
            {
                next = _rng.Next(n);
            }
            while (next == DyopSpin);
            DyopSpin = next;
        }

        DyopClockwise = _rng.Next(2) == 0;
    }

    private void RegenerateSymbols()
    {
        var set = Optotypes.Symbols(Optotype);
        CoreSymbols = Acuity.Rows.Select(_ => RandomRow(set)).ToArray();
        BandSymbols = Enumerable.Range(0, 2)
            .Select(_ => Acuity.Rows.Select(_ => RandomRow(set)).ToArray())
            .ToArray();
        ComboSymbols = Enumerable.Range(0, DuoCharts.ComboLetterRows).Select(_ => RandomRow(DuoCharts.ComboSymbolSet)).ToArray();
    }

    private string[] RandomRow(string[] set)
    {
        var row = new string[CoreLayoutEngine.MaxLetters];
        for (int k = 0; k < row.Length; k++)
        {
            string pick;
            do
            {
                pick = set[_rng.Next(set.Length)];
            }
            while ((set.Length >= row.Length && row.Take(k).Contains(pick)) || (k > 0 && row[k - 1] == pick));
            row[k] = pick;
        }

        return row;
    }
}
