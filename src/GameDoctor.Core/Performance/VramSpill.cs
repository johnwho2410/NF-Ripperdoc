using GameDoctor.Core.Localization;

namespace GameDoctor.Core.Performance;

/// <summary>
/// Erkennt, ob das Spiel Grafikdaten in den Arbeitsspeicher auslagern musste: Die Karte ist (fast) voll und der
/// „geteilte“ Grafikspeicher des Spiels liegt deutlich über seinem Grundwert. Etwas geteilten Speicher braucht jedes
/// Spiel (Upload-Puffer), deshalb zählt nur der Anstieg.
/// </summary>
public static class VramSpill
{
    public sealed record Result(Finding? Finding, double? ShareDuringRhythm);

    private const double FullMarginMb = 400;     // so viel darf auf der Karte noch frei sein und sie gilt als voll
    private const double SpillMinMb = 300;       // Anstieg des geteilten Speichers, ab dem ausgelagert wird

    public static bool IsFull(SensorSample s) =>
        s.VramUsedMb is double u && s.VramTotalMb is double t && u >= t - FullMarginMb;

    public static Result Analyze(List<SensorSample> sensors, List<PeriodicRun> rhythm)
    {
        var game = sensors.Where(s => s.GameRunning && s.GameGpuSharedMb.HasValue).ToList();
        if (game.Count < 10) return new(null, null); // ältere Aufnahme oder Spiel lief nicht

        double baseline = PerformanceAnalyzer.Percentile(game.Select(s => s.GameGpuSharedMb!.Value).ToList(), 10);
        bool Spilling(SensorSample s) => IsFull(s) && s.GameGpuSharedMb - baseline >= SpillMinMb;

        double share = game.Count(Spilling) / (double)game.Count;
        double? duringRhythm = null;
        if (rhythm.Count > 0)
        {
            var inRuns = game.Where(s => rhythm.Any(r => s.TimeMs / 1000 >= r.StartSec && s.TimeMs / 1000 <= r.EndSec)).ToList();
            if (inRuns.Count >= 3) duringRhythm = inRuns.Count(Spilling) / (double)inRuns.Count;
        }

        Finding? finding = null;
        if (share >= 0.1)
        {
            var peak = game.Where(Spilling).MaxBy(s => s.GameGpuSharedMb!.Value)!;
            var evidence = new List<string>
            {
                L.F("Höchstwert: {0:F1} GB auf der Karte, zusätzlich {1:F1} GB ausgelagert (Grundwert {2:F1} GB)",
                    (peak.GameGpuDedicatedMb ?? 0) / 1024, (peak.GameGpuSharedMb!.Value - baseline) / 1024, baseline / 1024),
                L.F("Grafikkarte insgesamt: {0:F1} von {1:F1} GB belegt", peak.VramUsedMb!.Value / 1024, peak.VramTotalMb!.Value / 1024),
            };
            if (game.FirstOrDefault(Spilling) is { } first)
                evidence.Add(L.F("Zuerst ausgelagert bei {0}", TimeSpan.FromMilliseconds(first.TimeMs).ToString(@"m\:ss")));
            finding = new Finding(share >= 0.3 ? Severity.Warning : Severity.Hint,
                L.F("Grafikspeicher läuft über ({0:F0} % der Spielzeit)", share * 100),
                L.T("Die Grafikkarte war voll, und das Spiel musste Grafikdaten in den deutlich langsameren Arbeitsspeicher auslagern. Das kostet Bildrate und verursacht Hänger – besonders mit älteren Mainboards, deren Steckplatz die Daten langsamer überträgt."),
                L.T("Raytracing oder Texturqualität eine Stufe senken, Upscaling eine Stufe niedriger stellen, und beim Spielen Programme mit eigener Grafikausgabe schließen."),
                evidence)
            { Category = "Speicher" };
        }

        return new(finding, duringRhythm);
    }
}
