using System.Text;
using System.Text.RegularExpressions;
using SupplierEmail.Models;

namespace SupplierEmail.Testing;

/// <summary>
/// Self-contained sample tests (run with --test). Each sample is transformed, saved to TestOutput/,
/// checked against expected counts and content, and validated for data loss against the legacy HTML.
/// </summary>
public static class SampleTestRunner
{
    private sealed record Expect(
        RequestType Type, int Services, int Passengers, int Notes, string? TotalAmount, string? TotalCurrency,
        string[] MustContain, string? Reference = null, int Notices = 0, int ExtraTables = 0);

    private static readonly Dictionary<string, Expect> Expectations = new()
    {
        ["01-booking-mauritius-quote.html"] = new(RequestType.Quote, 2, 2, 2, "245.00", "EUR",
            new[] { ">Tue<", ">Wed<", "17 Nov", "Ved ankomst til Mauritius blir dere møtt av deres private sjåfør", "Not provided:",
                    "Send your quote", "href=\"https://cazloyd.com/curious-travel-magazine/\"", "Explore CURIOUS magazine",
                    "Henrik Fougner", "Ann Karin Refsland Fougner", "vehicle ×1" },
            Reference: "498213"),

        ["02-quote-flight-empty-fields.html"] = new(RequestType.Quote, 1, 3, 0, null, null,
            new[] { ">Thu<", "06 May", "London (LHR)", "Agra (AGR)", "1DA 12", "Business (C)", "DOB 01 Jan 1988 · passport no MR55456 · issued 01 Jan 2025 · expires 01 Jan 2030",
                    "Not provided: nationality · weight · height · place of birth",
                    "London (LHR)&nbsp;&nbsp;·&nbsp;&nbsp;Agra (AGR)&nbsp;&nbsp;·&nbsp;&nbsp;flight no 1DA 12", "Vidya Raghunath Patil", "Awaiting&nbsp;quote" },
            Reference: "500301"),

        ["03-group-booking-12pax-11services.html"] = new(RequestType.Booking, 11, 12, 4, "48,960.00", "GBP",
            new[] { "SERVICE ROW 11 : START", "SERVICE ROW 11 : END", "Confirm the booking", "Kierkegaard-Østergaard", "Nut allergy (severe) — carries EpiPen",
                    "Reasons: Fire Safety - methods of escape", "Children’s Facilities Safety - Babysitting", "International flights, visa fees, tips and personal expenses.",
                    "There is also an excellent spa, pool and a number of wonderful restaurants to choose from.", "Vennligst bekreft at kjøkkenet er informert.",
                    "href=\"https://booking.example.com/b/506900\"", "href=\"https://cazloyd.com/family-travel-magazine/\"", "Allergies &amp; medical conditions", ">Sun<" },
            Reference: "506900", Notices: 2),

        ["04-mixed-status-vertical-cards.html"] = new(RequestType.Booking, 10, 3, 0, "184 350,00", "NOK",
            new[] { ">Info<", ">Quote<", ">Book<", "Rooming list", "King + cot", "Laktosefri (lactose free)", "Nordic Journeys AS", "Ola Nordmann", "Emma Nordmann",
                    "Altitude 5,200 m — adults only", "Med vennlig hilsen", ">Wed<" },
            Reference: "77120", ExtraTables: 1),

        ["05-edge-cases-entities-empty.html"] = new(RequestType.Unknown, 4, 2, 2, "£ 3,410.50", null,
            new[] { "Hotel d'Angleterre &amp; Spa", "København", "Flåm Railway &amp; Nærøyfjord cruise (Norway in a Nutshell®)", "Mr Ægir Þórsson",
                    "&lt;please note&gt;", "Ground-floor rooms wherever possible.", "Vennligst send bekreftelse innen fredag – takk!", "On request", ">Mon<", "Room preference" },
            Reference: ""),
    };

    public static int Run(string baseDir)
    {
        var samplesDir = Path.Combine(baseDir, "Samples");
        var outDir = Path.Combine(Directory.GetCurrentDirectory(), "TestOutput");
        Directory.CreateDirectory(outDir);

        int passed = 0, failed = 0;
        var transformer = new HtmlEmailTransformer();

        foreach (var file in Directory.GetFiles(samplesDir, "*.html").OrderBy(f => f))
        {
            var name = Path.GetFileName(file);
            var failures = RunOne(transformer, File.ReadAllText(file, Encoding.UTF8), Path.Combine(outDir, name),
                                  Expectations.GetValueOrDefault(name));
            Report(name, failures, ref passed, ref failed);
        }

        // Generated stress case: unlimited rows (100 services, 60 passengers).
        var big = BuildLargeLegacy(100, 60);
        Report("generated-100-services-60-passengers", RunOne(transformer, big, Path.Combine(outDir, "generated-large.html"),
            new Expect(RequestType.Booking, 100, 60, 0, null, null, new[] { "SERVICE ROW 100 : END", "Passenger 60 Surname60" })), ref passed, ref failed);

        // Robustness: the already-modern sample emails in the parent folder (read only, never modified).
        var parent = Directory.GetParent(baseDir.TrimEnd(Path.DirectorySeparatorChar));
        var root = FindRepoRoot(Directory.GetCurrentDirectory());
        if (root != null)
        {
            foreach (var file in Directory.GetFiles(root, "supplier-email-booking-*.html"))
            {
                var name = "existing/" + Path.GetFileName(file);
                Report(name, RunOne(transformer, File.ReadAllText(file, Encoding.UTF8), Path.Combine(outDir, "existing-" + Path.GetFileName(file)), null), ref passed, ref failed);
            }
        }

        // Error handling: null / empty input.
        var errorFailures = new List<string>();
        try { transformer.TransformHtml(null!); errorFailures.Add("null input did not throw"); } catch (ArgumentNullException) { }
        try { transformer.TransformHtml("   "); errorFailures.Add("empty input did not throw"); } catch (ArgumentException) { }
        var garbage = transformer.Transform("just some text without any html <<<>>>");
        if (garbage.Html.Length == 0) errorFailures.Add("plain text input produced empty output");
        Report("error-handling", errorFailures, ref passed, ref failed);

        Console.WriteLine();
        Console.WriteLine($"Test outputs written to: {outDir}");
        Console.WriteLine($"RESULT: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static string? FindRepoRoot(string start)
    {
        for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "supplier-email-template.html"))) return dir.FullName;
        return null;
    }

    private static void Report(string name, List<string> failures, ref int passed, ref int failed)
    {
        if (failures.Count == 0) { passed++; Console.WriteLine($"PASS  {name}"); return; }
        failed++;
        Console.WriteLine($"FAIL  {name}");
        foreach (var f in failures) Console.WriteLine($"        - {f}");
    }

    private static List<string> RunOne(HtmlEmailTransformer transformer, string legacy, string outPath, Expect? expect)
    {
        var failures = new List<string>();
        var result = transformer.Transform(legacy);
        if (result.UsedFallback) { failures.Add($"fallback used: {result.Error}"); return failures; }

        // Returned string and saved file must be identical.
        var utf8 = new UTF8Encoding(false);
        File.WriteAllText(outPath, result.Html, utf8);
        if (File.ReadAllText(outPath, utf8) != result.Html) failures.Add("saved file differs from returned HTML");
        if (transformer.TransformHtml(legacy) != result.Html) failures.Add("TransformHtml is not deterministic");

        var v = result.Validation!;
        failures.AddRange(v.Errors.Select(e => "structure: " + e));
        failures.AddRange(v.MissingTokens.Take(15).Select(t => "missing word: " + t));
        failures.AddRange(v.MissingFragments.Take(10).Select(t => "missing text: " + t));
        failures.AddRange(v.MissingLinks.Select(t => "missing link: " + t));

        if (expect == null) return failures;
        var d = result.Data!;
        void Eq<T>(string what, T actual, T expected) { if (!Equals(actual, expected)) failures.Add($"{what}: expected {expected}, got {actual}"); }

        Eq("request type", d.RequestType, expect.Type);
        Eq("services", d.Services.Count, expect.Services);
        Eq("passengers", d.Passengers.Count, expect.Passengers);
        Eq("client notes", d.ClientNotes.Count, expect.Notes);
        Eq("total amount", d.Total?.Amount, expect.TotalAmount);
        if (expect.TotalCurrency != null) Eq("total currency", d.Total?.Currency, expect.TotalCurrency);
        if (expect.Reference != null) Eq("booking ref", d.BookingReference, expect.Reference);
        Eq("errata notices", d.Services.Sum(s => s.Notices.Count), expect.Notices);
        Eq("extra tables", d.Additional.Count(a => a.Table != null), expect.ExtraTables);
        Eq("service row blocks", Regex.Matches(result.Html, @"SERVICE ROW \d+ : START").Count, expect.Services);

        foreach (var s in expect.MustContain)
            if (!result.Html.Contains(s, StringComparison.Ordinal)) failures.Add($"output does not contain: {s}");

        if (Regex.IsMatch(result.Html, "<img", RegexOptions.IgnoreCase)) failures.Add("output contains <img>");
        return failures;
    }

    private static string BuildLargeLegacy(int services, int passengers)
    {
        var sb = new StringBuilder("<html><body><p>Dear Test Supplier,</p><p>Please book the following services.</p><table border=1>");
        sb.Append("<tr><th>Date</th><th>Service</th><th>Location</th><th>Pax</th><th>Status</th></tr>");
        var start = new DateTime(2027, 1, 1);
        for (int i = 1; i <= services; i++)
        {
            sb.Append($"<tr><td>{start.AddDays(i):dd MMM yyyy}</td><td>Service number {i}</td><td>{(i % 3 == 0 ? "" : "City " + i)}</td><td>2 AD</td><td>Book</td></tr>");
            if (i % 10 == 0) sb.Append($"<tr><td colspan=5>Long description for service {i}: " + string.Join(" ", Enumerable.Repeat($"lorem{i}", 80)) + "</td></tr>");
        }
        sb.Append("</table><p>Passengers</p><table border=1><tr><th>Title</th><th>Name</th><th>Known as</th><th>DOB</th><th>Passport</th></tr>");
        for (int i = 1; i <= passengers; i++)
            sb.Append($"<tr><td>{(i % 2 == 0 ? "Mr" : "")}</td><td>Passenger {i} Surname{i}</td><td></td><td>{(i % 4 == 0 ? "01 Jan 1980" : "")}</td><td>P{i:000000}</td></tr>");
        sb.Append("</table><p>Kind regards,</p><p>Test Agent</p></body></html>");
        return sb.ToString();
    }
}
