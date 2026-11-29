using System.Diagnostics;
using OneGTMLab.SqlAcceptance;
var fail = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + name); if (!ok) fail++; }
bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;
static bool Throws(Action a, string? contains = null) { try { a(); return false; } catch (ArgumentException e) { return contains == null || e.Message.Contains(contains); } }
const string H = "lead_id,source,handed_over,decision,decided\n";

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
var csv = File.ReadAllText(Path.Combine(root, "sample.csv"));
var leads = Acceptance.ParseCsv(csv);
Check("12 leads read; decision is case-insensitive", leads.Count == 12 && leads[10].Decision == Decision.Pending && leads[11].Decision == Decision.Accepted);
var r = Acceptance.Compute(leads);
// Hand count. Accepted: L01 L03 L05 L08 L09 L12 = 6. Rejected: L02 L06 L07 = 3. Pending: L04 L10 L11 = 3.
Check("12 leads, 6 accepted, 3 rejected, 3 pending", r.Total.Leads == 12 && r.Total.Accepted == 6 && r.Total.Rejected == 3 && r.Total.Pending == 3);
// Acceptance 6 / (6 + 3) = 66.7%; rejection share 3 / 9 = 33.3%.
Check("acceptance 66.7%, rejection share 33.3%", Near(Math.Round(r.Total.AcceptanceRate!.Value, 1), 66.7) && Near(Math.Round(r.RejectionShare!.Value, 1), 33.3));
// Days for the 9 decided leads: L01 2, L02 7, L03 2, L05 1, L06 2, L07 6, L08 3, L09 8, L12 1 -> sum 32 -> average 3.6; sorted 1 1 2 2 2 3 6 7 8 -> median 2.0.
Check("9 decided leads, average 3.6 days, median 2.0 days", r.DecidedLeads == 9 && Near(Math.Round(r.AverageDays!.Value, 1), 3.6) && Near(r.MedianDays!.Value, 2));
// Source A: L01 L02 L03 L04 L12 = 5 leads, 3 accepted, 1 rejected, 1 pending, 3/4 = 75.0%.
// Source B: 4 leads, 2 accepted, 2 rejected, 0 pending, 50.0%. Source C: 3 leads, 1 accepted, 0 rejected, 2 pending, 1/1 = 100.0%.
var a = r.Sources[0]; var b = r.Sources[1]; var c = r.Sources[2];
Check("sources sorted by leads: A 5, B 4, C 3", a.Name == "Source A" && a.Leads == 5 && b.Name == "Source B" && b.Leads == 4 && c.Name == "Source C" && c.Leads == 3);
Check("Source A 3/1/1 and 75.0%", a.Accepted == 3 && a.Rejected == 1 && a.Pending == 1 && Near(a.AcceptanceRate!.Value, 75));
Check("Source B 2/2/0 and 50.0%", b.Accepted == 2 && b.Rejected == 2 && b.Pending == 0 && Near(b.AcceptanceRate!.Value, 50));
Check("Source C 1/0/2 and 100.0%", c.Accepted == 1 && c.Rejected == 0 && c.Pending == 2 && Near(c.AcceptanceRate!.Value, 100));
Check("per source counts add to the totals", r.Sources.Sum(s => s.Leads) == 12 && r.Sources.Sum(s => s.Accepted) == 6 && r.Sources.Sum(s => s.Rejected) == 3 && r.Sources.Sum(s => s.Pending) == 3);
var text = Acceptance.Format(r);
Check("format shows totals, days and per source rates", text.Contains("leads: 12") && text.Contains("66.7%") && text.Contains("33.3%") && text.Contains("average 3.6, median 2.0") && text.Contains("75.0%") && text.Contains("50.0%") && text.Contains("100.0%"));

// Edge cases.
var none = Acceptance.Compute(Acceptance.ParseCsv(H + "X1,S,2026-01-01,pending,\nX2,S,2026-01-02,pending,\n"));
Check("nothing decided: rate n/a, days n/a", none.Total.AcceptanceRate == null && none.AverageDays == null && Acceptance.Format(none).Contains("n/a"));
var tie = Acceptance.Compute(Acceptance.ParseCsv(H + "1,Zed,2026-01-01,accepted,2026-01-01\n2,Alpha,2026-01-01,rejected,2026-01-03\n"));
Check("equal lead counts sort by name; same-day decision is 0 days", tie.Sources[0].Name == "Alpha" && tie.Sources[1].Name == "Zed" && Near(tie.AverageDays!.Value, 1.0));
Check("columns in any order", Acceptance.ParseCsv("decided,decision,handed_over,source,lead_id\n2026-01-02,Accepted,2026-01-01,S,1\n")[0].Days == 1);

// Errors name the row.
Check("bad decision names the row", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-01-01,accepted,2026-01-02\n2,S,2026-01-01,maybe,2026-01-02\n"), "row 3"));
Check("bad handed_over date", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-13-01,pending,\n"), "row 2"));
Check("bad decided date", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-01-01,accepted,03/01/2026\n"), "decided"));
Check("decided earlier than handed_over", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-01-05,rejected,2026-01-04\n"), "earlier"));
Check("pending with a decided date", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-01-01,pending,2026-01-02\n"), "pending"));
Check("accepted without a decided date", Throws(() => Acceptance.ParseCsv(H + "1,S,2026-01-01,accepted,\n"), "no decided date"));
Check("missing columns", Throws(() => Acceptance.ParseCsv("lead_id,source\n1,S\n"), "handed_over"));
Check("no rows", Throws(() => Acceptance.ParseCsv(H), "no data rows"));
Check("empty input", Throws(() => Acceptance.ParseCsv("")));

// Command line: missing file exits non-zero with a clear message.
var dll = Path.Combine(AppContext.BaseDirectory, "OneGTMLab.SqlAcceptance.dll");
(int code, string err, string outp) Run(params string[] args)
{
    var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
    psi.ArgumentList.Add(dll);
    foreach (var x in args) psi.ArgumentList.Add(x);
    using var p = Process.Start(psi)!;
    var o = p.StandardOutput.ReadToEnd(); var e = p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, e, o);
}
var miss = Run(Path.Combine(root, "does-not-exist.csv"));
Check("CLI: missing file exits non-zero with an error message", miss.code != 0 && miss.err.StartsWith("error:"));
var good = Run(Path.Combine(root, "sample.csv"));
Check("CLI: sample runs with exit 0", good.code == 0 && good.outp.Contains("leads: 12"));
return fail;
