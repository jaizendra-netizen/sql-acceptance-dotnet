using OneGTMLab.SqlAcceptance;

const string Usage = "usage: sqlaccept leads.csv\nCSV columns: lead_id, source, handed_over (yyyy-mm-dd), decision (accepted, rejected or pending), decided (yyyy-mm-dd, empty only when pending). More: https://www.onegtmlab.dev/glossary/sales-qualified-lead";

if (args.Length != 1 || args[0] is "-h" or "--help")
{
    Console.Error.WriteLine(Usage);
    return 2;
}
try
{
    Console.Write(Acceptance.Format(Acceptance.Compute(Acceptance.ParseCsv(File.ReadAllText(args[0])))));
    return 0;
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("error: " + e.Message);
    return 1;
}
