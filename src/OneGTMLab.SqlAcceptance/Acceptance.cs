using System.Globalization;
using System.Text;

namespace OneGTMLab.SqlAcceptance;

public enum Decision { Accepted, Rejected, Pending }

/// <summary>One lead row. Days is the number of days from handed_over to decided, null while pending.</summary>
public sealed record Lead(string Id, string Source, DateOnly HandedOver, Decision Decision, DateOnly? Decided, int Line)
{
    public int? Days => Decided is null ? null : Decided.Value.DayNumber - HandedOver.DayNumber;
}

/// <summary>Counts for one source (or for all leads). AcceptanceRate is null when nothing is decided.</summary>
public sealed record Counts(string Name, int Leads, int Accepted, int Rejected, int Pending, double? AcceptanceRate);

/// <summary>Totals, days to a decision, and one row per source.</summary>
public sealed record AcceptanceResult(Counts Total, double? RejectionShare, double? AverageDays, double? MedianDays, int DecidedLeads, IReadOnlyList<Counts> Sources);

public static class Acceptance
{
    /// <summary>Split one CSV line. Double quotes may wrap a cell, and "" inside quotes is a quote.</summary>
    public static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    static bool TryDate(string s, out DateOnly d) => DateOnly.TryParseExact(s.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

    /// <summary>Parse the CSV text. Columns are found by header name (any order, any case). Row numbers in errors are CSV line numbers, the header being line 1.</summary>
    public static List<Lead> ParseCsv(string text)
    {
        var all = text.Replace("\r", "").Split('\n');
        int headLine = -1;
        for (int i = 0; i < all.Length; i++) if (all[i].Trim().Length > 0) { headLine = i; break; }
        if (headLine < 0) throw new ArgumentException("empty input");
        var head = SplitLine(all[headLine]).Select(h => h.Trim().ToLowerInvariant()).ToList();
        string[] need = { "lead_id", "source", "handed_over", "decision", "decided" };
        var missing = need.Where(n => !head.Contains(n)).ToList();
        if (missing.Count > 0) throw new ArgumentException("missing column(s): " + string.Join(", ", missing));
        int ii = head.IndexOf("lead_id"), si = head.IndexOf("source"), hi = head.IndexOf("handed_over"), di = head.IndexOf("decision"), ei = head.IndexOf("decided");
        int maxIdx = need.Max(n => head.IndexOf(n));
        var leads = new List<Lead>();
        for (int i = headLine + 1; i < all.Length; i++)
        {
            if (all[i].Trim().Length == 0) continue;
            int line = i + 1;
            var f = SplitLine(all[i]);
            if (f.Count <= maxIdx) throw new ArgumentException($"row {line}: expected at least {maxIdx + 1} cells but found {f.Count}");
            var id = f[ii].Trim();
            if (id.Length == 0) throw new ArgumentException($"row {line}: empty lead_id");
            var src = f[si].Trim();
            if (src.Length == 0) throw new ArgumentException($"row {line} ({id}): empty source");
            if (!TryDate(f[hi], out var handed)) throw new ArgumentException($"row {line} ({id}): handed_over '{f[hi].Trim()}' is not a date in yyyy-mm-dd form");
            var dtext = f[di].Trim().ToLowerInvariant();
            Decision dec = dtext switch
            {
                "accepted" => Decision.Accepted,
                "rejected" => Decision.Rejected,
                "pending" => Decision.Pending,
                _ => throw new ArgumentException($"row {line} ({id}): decision '{f[di].Trim()}' must be accepted, rejected or pending")
            };
            var etext = f[ei].Trim();
            DateOnly? decided = null;
            if (dec == Decision.Pending)
            {
                if (etext.Length > 0) throw new ArgumentException($"row {line} ({id}): a pending lead must not have a decided date");
            }
            else
            {
                if (etext.Length == 0) throw new ArgumentException($"row {line} ({id}): {dtext} lead has no decided date");
                if (!TryDate(etext, out var d)) throw new ArgumentException($"row {line} ({id}): decided '{etext}' is not a date in yyyy-mm-dd form");
                if (d < handed) throw new ArgumentException($"row {line} ({id}): decided {etext} is earlier than handed_over {f[hi].Trim()}");
                decided = d;
            }
            leads.Add(new Lead(id, src, handed, dec, decided, line));
        }
        if (leads.Count == 0) throw new ArgumentException("no data rows");
        return leads;
    }

    static Counts Count(string name, IReadOnlyCollection<Lead> ls)
    {
        int a = ls.Count(l => l.Decision == Decision.Accepted), r = ls.Count(l => l.Decision == Decision.Rejected), p = ls.Count(l => l.Decision == Decision.Pending);
        return new Counts(name, ls.Count, a, r, p, a + r == 0 ? null : a * 100.0 / (a + r));
    }

    /// <summary>Acceptance rate = accepted / (accepted + rejected); pending leads are left out of it. Days are counted for decided leads only.</summary>
    public static AcceptanceResult Compute(IReadOnlyList<Lead> leads)
    {
        if (leads.Count == 0) throw new ArgumentException("no data rows");
        var total = Count("all", leads.ToList());
        double? rej = total.Accepted + total.Rejected == 0 ? null : total.Rejected * 100.0 / (total.Accepted + total.Rejected);
        var days = leads.Where(l => l.Days != null).Select(l => (double)l.Days!.Value).OrderBy(x => x).ToList();
        double? avg = days.Count == 0 ? null : days.Average();
        double? med = days.Count == 0 ? null : days.Count % 2 == 1 ? days[days.Count / 2] : (days[days.Count / 2 - 1] + days[days.Count / 2]) / 2.0;
        var sources = leads.GroupBy(l => l.Source, StringComparer.Ordinal).Select(g => Count(g.Key, g.ToList()))
            .OrderByDescending(c => c.Leads).ThenBy(c => c.Name, StringComparer.Ordinal).ToList();
        return new AcceptanceResult(total, rej, avg, med, days.Count, sources);
    }

    static string One(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    static string Rate(double? v) => v == null ? "n/a" : One(v.Value) + "%";
    static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>Plain text report. Percentages and days have one decimal.</summary>
    public static string Format(AcceptanceResult r)
    {
        var sb = new StringBuilder();
        sb.Append("leads: ").Append(r.Total.Leads).Append('\n');
        sb.Append("accepted: ").Append(r.Total.Accepted).Append('\n');
        sb.Append("rejected: ").Append(r.Total.Rejected).Append('\n');
        sb.Append("pending: ").Append(r.Total.Pending).Append('\n');
        sb.Append("acceptance rate (accepted / (accepted + rejected)): ").Append(Rate(r.Total.AcceptanceRate)).Append('\n');
        sb.Append("rejection share (rejected / (accepted + rejected)): ").Append(Rate(r.RejectionShare)).Append('\n');
        sb.Append("days from handed over to decision (").Append(r.DecidedLeads).Append(" decided leads): average ")
          .Append(r.AverageDays == null ? "n/a" : One(r.AverageDays.Value)).Append(", median ")
          .Append(r.MedianDays == null ? "n/a" : One(r.MedianDays.Value)).Append('\n');
        sb.Append('\n');
        var rows = new List<string[]> { new[] { "source", "leads", "accepted", "rejected", "pending", "acceptance rate" } };
        foreach (var c in r.Sources) rows.Add(new[] { c.Name, I(c.Leads), I(c.Accepted), I(c.Rejected), I(c.Pending), Rate(c.AcceptanceRate) });
        var w = new int[6];
        foreach (var row in rows) for (int i = 0; i < 6; i++) w[i] = Math.Max(w[i], row[i].Length);
        foreach (var row in rows)
        {
            sb.Append(row[0].PadRight(w[0]));
            for (int i = 1; i < 6; i++) sb.Append("  ").Append(row[i].PadLeft(w[i]));
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
