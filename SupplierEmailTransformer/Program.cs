using System.Text;
using SupplierEmail;
using SupplierEmail.Testing;

Console.OutputEncoding = new UTF8Encoding(false);
Console.InputEncoding = new UTF8Encoding(false);

try
{
    if (args.Contains("--test"))
        return SampleTestRunner.Run(AppContext.BaseDirectory);

    if (args.Contains("--help") || args.Contains("-h"))
    {
        Console.Error.WriteLine("""
            Usage:
              dotnet run                          Paste the legacy HTML into the terminal (default)
              dotnet run -- --html "<html>..."    Pass the legacy HTML as a string argument
              type legacy.html | dotnet run       Pipe the legacy HTML in
              dotnet run -- --file legacy.html    Read the legacy HTML from a file
              dotnet run -- --out C:\temp\x.html  Choose where the HTML file is saved (default: output.html)
              dotnet run -- --test                Run the sample test cases
            """);
        return 0;
    }

    // ---------------------------------------------------------------- 1. get the legacy HTML as a string
    string legacyHtml = ReadLegacyHtml(args);
    if (string.IsNullOrWhiteSpace(legacyHtml))
    {
        Console.Error.WriteLine("No legacy HTML received.");
        return 2;
    }

    // ---------------------------------------------------------------- 2. transform
    var transformer = new HtmlEmailTransformer();
    var result = transformer.Transform(legacyHtml);
    string outputHtmlContent = result.Html;

    // ---------------------------------------------------------------- 3. output 1: save the HTML file
    var outputPath = OptionValue(args, "--out") ?? Path.Combine(Directory.GetCurrentDirectory(), "output.html");
    var utf8 = new UTF8Encoding(false);
    File.WriteAllText(outputPath, outputHtmlContent, utf8);
    bool identical = File.ReadAllText(outputPath, utf8) == outputHtmlContent;

    // ---------------------------------------------------------------- 4. output 2: print the returned HTML string
    Console.Error.WriteLine();
    Console.Error.WriteLine("==================== GENERATED HTML (returned string) ====================");
    Console.Out.Write(outputHtmlContent);
    Console.Out.WriteLine();
    Console.Out.Flush();
    Console.Error.WriteLine("==================== END OF GENERATED HTML ====================");

    // Summary (stderr, so redirecting stdout captures only the HTML).
    Console.Error.WriteLine($"HTML file saved : {Path.GetFullPath(outputPath)} ({utf8.GetByteCount(outputHtmlContent):N0} bytes)");
    Console.Error.WriteLine($"File identical to returned string: {identical}");
    if (result.UsedFallback)
    {
        Console.Error.WriteLine($"Transformation failed, original HTML returned: {result.Error?.GetType().Name}: {result.Error?.Message}");
        return 1;
    }

    var d = result.Data!;
    Console.Error.WriteLine($"Request: {d.RequestType} | Ref: {(d.BookingReference.Length > 0 ? d.BookingReference : "-")} | Services: {d.Services.Count} | Passengers: {d.Passengers.Count} | Notes: {d.ClientNotes.Count} | Total: {(d.Total != null ? "yes" : "no")}");
    Console.Error.WriteLine($"Validation: {result.Validation!.Summary()}");
    foreach (var e in result.Validation.Errors) Console.Error.WriteLine($"  error   : {e}");
    foreach (var t in result.Validation.MissingTokens.Take(20)) Console.Error.WriteLine($"  missing : {t}");
    foreach (var f in result.Validation.MissingFragments.Take(10)) Console.Error.WriteLine($"  fragment: {f}");
    foreach (var l in result.Validation.MissingLinks) Console.Error.WriteLine($"  link    : {l}");
    return identical && result.Validation.IsValid ? 0 : 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Unexpected error: {ex.Message}");
    return 1;
}

static string? OptionValue(string[] args, string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

/// <summary>Gets the legacy HTML string from --html, --file, piped input, or by pasting into the terminal.</summary>
static string ReadLegacyHtml(string[] args)
{
    var inline = OptionValue(args, "--html");
    if (inline != null) return inline;

    var file = OptionValue(args, "--file");
    if (file != null) return File.ReadAllText(file, Encoding.UTF8);

    // Large buffer so long pasted lines are not cut off.
    using var stdin = new StreamReader(Console.OpenStandardInput(1 << 20), new UTF8Encoding(false), false, 1 << 20);

    if (Console.IsInputRedirected) return stdin.ReadToEnd();   // piped: type legacy.html | dotnet run

    Console.Error.WriteLine("Paste the legacy HTML below.");
    Console.Error.WriteLine("Input ends automatically at </html>. Otherwise type END on its own line (or press Ctrl+Z then Enter).");
    Console.Error.WriteLine();

    var sb = new StringBuilder();
    string? line;
    while ((line = stdin.ReadLine()) != null)
    {
        if (line.Trim() == "END") break;
        sb.AppendLine(line);
        if (line.Contains("</html>", StringComparison.OrdinalIgnoreCase)) break;
    }
    return sb.ToString();
}
