using System.Globalization;
using System.Text.RegularExpressions;
using GameDoctor.Core.Localization;

namespace GameDoctor.Core.Games.Cyberpunk;

/// <summary>Was V zu einem Zeitpunkt gerade tat – grob zusammengefasst für Muster und eine verständliche Anzeige.</summary>
public sealed record GameSituation(string Key, string Label);

/// <summary>
/// Liest das Protokoll der optionalen Mod „Cyberpunk Diagnostics“ (diagnostics.log). Die Mod schreibt auf, was V gerade tut
/// (Fahrzeug, Menü, Terminal, Szene, Zeitlupe) und ob Spielereignisse hängen bleiben. GameDoctor nutzt das nur lesend,
/// um Abstürzen und Rucklern eine Situation zuzuordnen. Unbekannte oder geänderte Zeilen werden übersprungen.
/// </summary>
public sealed class DiagnosticsLog
{
    public sealed record Entry(DateTime Time, string Category, string Text);

    public string File { get; }
    public List<Entry> Entries { get; }

    private DiagnosticsLog(string file, List<Entry> entries) { File = file; Entries = entries; }

    private static readonly Regex Line = new(@"^\[(?<t>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})\] \[(?<c>[A-Z_]+)\] (?<m>.*)$", RegexOptions.Compiled);
    private static readonly Regex Field = new(@"(?<k>[A-Z]+)=(?<v>\S+)", RegexOptions.Compiled);

    /// <summary>Neuestes diagnostics.log im Spielordner oder in den virtuellen Mod-Ordnern (Mod Organizer 2: auch „overwrite“).</summary>
    public static string? Locate(string? gameRoot, IReadOnlyList<string>? extraRoots = null)
    {
        var roots = new List<string>();
        if (gameRoot is not null) roots.Add(gameRoot);
        roots.AddRange(extraRoots ?? []);
        return roots
            .Select(r => Path.Combine(r, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "CyberpunkDiagnostics", "diagnostics.log"))
            .Where(System.IO.File.Exists)
            .OrderByDescending(System.IO.File.GetLastWriteTime)
            .FirstOrDefault();
    }

    /// <summary>Lädt die Einträge ab <paramref name="since"/>. Null, wenn die Mod nicht installiert ist oder die Datei nicht lesbar ist.</summary>
    public static DiagnosticsLog? Load(string? gameRoot, IReadOnlyList<string>? extraRoots, DateTime since)
    {
        var file = Locate(gameRoot, extraRoots);
        if (file is null) return null;
        var entries = new List<Entry>();
        try
        {
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            while (sr.ReadLine() is { } line)
            {
                var m = Line.Match(line);
                if (!m.Success) continue;
                if (!DateTime.TryParseExact(m.Groups["t"].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) continue;
                if (t < since) continue;
                entries.Add(new Entry(t, m.Groups["c"].Value, m.Groups["m"].Value));
            }
        }
        catch { return null; }
        return new DiagnosticsLog(file, entries);
    }

    /// <summary>Für eine Performance-Aufnahme: sucht Spiel und Mod-Ordner selbst und lädt die Einträge ab einer Stunde vor dem Start.</summary>
    public static DiagnosticsLog? ForRecording(DateTime recordingStart)
    {
        try
        {
            var paths = Platform.PathSettings.Load();
            var install = CyberpunkInstall.Locate(paths, out _);
            if (install is null) return null;
            var inventory = Community.ModInventory.Detect(install, paths);
            return Load(install.Root, inventory.ExtraRoots, recordingStart.AddHours(-1));
        }
        catch { return null; }
    }

    private static bool IsGameStart(Entry e) => e.Category == "START" && e.Text.Contains("game started", StringComparison.OrdinalIgnoreCase);
    private static bool IsSaveLoaded(Entry e) => e.Category == "START" && e.Text.Contains("save loaded", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Situation zum Zeitpunkt <paramref name="t"/>. Null, wenn das Protokoll für diesen Zeitpunkt nichts weiß
    /// (Mod lief nicht, Zeitpunkt vor Beginn des Protokolls).
    /// </summary>
    public GameSituation? SituationAt(DateTime t)
    {
        // Nur die laufende Spielsitzung zählt: ab dem letzten Spielstart vor t
        int start = Entries.FindLastIndex(e => e.Time <= t && IsGameStart(e));
        if (start < 0) return null;
        var session = Entries.Skip(start).TakeWhile(e => e.Time <= t.AddSeconds(1)).ToList();
        if (session.Count == 0) return null;

        bool Recent(Entry e, double seconds) => (t - e.Time).TotalSeconds is >= -1 && (t - e.Time).TotalSeconds <= seconds;

        var lastLoad = session.LastOrDefault(IsSaveLoaded);
        if (lastLoad is not null && Recent(lastLoad, 60))
            return new("loading", L.T("kurz nach dem Laden eines Spielstands"));
        if (lastLoad is null)
            return new("menu", L.T("im Hauptmenü oder beim Laden"));

        if (session.LastOrDefault(e => e.Category == "CAR" && Recent(e, 10)) is { } car)
            return new("car-transition", car.Text.Contains("out", StringComparison.OrdinalIgnoreCase) || car.Text.Contains("unmount", StringComparison.OrdinalIgnoreCase)
                ? L.T("beim Aussteigen aus einem Fahrzeug")
                : L.T("beim Einsteigen in ein Fahrzeug"));

        var state = session.LastOrDefault(e => e.Category == "STATE");
        if (state is not null)
        {
            // Zustandszeilen (nicht jede Version bzw. Einstellung der Mod schreibt sie): vollständiges Bild inkl. Menü
            var f = Fields(state.Text);
            string Get(string k) => f.TryGetValue(k, out var v) ? v : "";
            if (Get("MENU") == "true") return new("menu-open", L.T("in einem Menü (Inventar, Karte, Einstellungen …)"));
            if (Get("TIME").StartsWith("ON", StringComparison.OrdinalIgnoreCase)) return new("slow-motion", L.T("während einer Zeitlupe (z. B. Sandevistan)"));
            if (Get("MOUNT") == "true" || (Get("CAR") is { Length: > 0 } c && c != "none")) return new("vehicle", L.T("im Fahrzeug"));
            if (Get("WS").StartsWith("true", StringComparison.OrdinalIgnoreCase)) return new("workspot", L.T("an einem Terminal oder in einer Sitz-/Arbeitsanimation"));
            if (int.TryParse(Get("TIER"), out var tier) && tier >= 3) return new("scene", L.T("in einer Szene oder einem Dialog"));
            return new("free", L.T("beim normalen Spielen"));
        }

        // Ohne Zustandszeilen: aus den Einzelereignissen ableiten, was noch „offen“ war. Ob ein Menü offen war,
        // lässt sich so nicht sagen – findet sich nichts, bleibt die Situation unbekannt.
        bool Open(string category, string startWord, params string[] endWords)
        {
            var last = session.LastOrDefault(e => e.Category == category &&
                (e.Text.Contains(startWord, StringComparison.OrdinalIgnoreCase) || endWords.Any(w => e.Text.Contains(w, StringComparison.OrdinalIgnoreCase))));
            return last is not null && last.Text.Contains(startWord, StringComparison.OrdinalIgnoreCase)
                   && !endWords.Any(w => last.Text.Contains(w, StringComparison.OrdinalIgnoreCase));
        }
        if (Open("TIME", "started", "ending", "clean-up")) return new("slow-motion", L.T("während einer Zeitlupe (z. B. Sandevistan)"));
        if (Open("CAR", "V mounted", "unmounted")) return new("vehicle", L.T("im Fahrzeug"));
        if (Open("TERMINAL", "workspot started", "workspot finished")) return new("workspot", L.T("an einem Terminal oder in einer Sitz-/Arbeitsanimation"));
        return null;
    }

    private static Dictionary<string, string> Fields(string text) =>
        Field.Matches(text).GroupBy(m => m.Groups["k"].Value).ToDictionary(g => g.Key, g => g.Last().Groups["v"].Value);

    /// <summary>Meldungen über Spielereignisse, die nie ankamen (Loot, Terminal, Auto bleiben hängen).</summary>
    public List<Entry> Alerts() => Entries.Where(e => e.Category == "ALERT").ToList();

    /// <summary>Zeitpunkte, zu denen ein Menü geöffnet wurde (Wechsel von MENU=false auf MENU=true).</summary>
    public List<DateTime> MenuOpenings()
    {
        var result = new List<DateTime>();
        bool open = false;
        foreach (var e in Entries)
        {
            if (IsGameStart(e)) { open = false; continue; }
            if (e.Category != "STATE") continue;
            bool now = Fields(e.Text).TryGetValue("MENU", out var v) && v == "true";
            if (now && !open) result.Add(e.Time);
            open = now;
        }
        return result;
    }
}
