using System.Text.RegularExpressions;
using HtmlAgilityPack;
using SupplierEmail.Parsing;

namespace SupplierEmail.Validation;

public sealed class ValidationResult
{
    /// <summary>Structural problems with the generated HTML.</summary>
    public List<string> Errors { get; } = new();

    /// <summary>Words present in the legacy email that are missing (or appear fewer times) in the output.</summary>
    public List<string> MissingTokens { get; } = new();

    /// <summary>Longer legacy text fragments that do not appear verbatim (ignoring spacing/punctuation) in the output.</summary>
    public List<string> MissingFragments { get; } = new();

    /// <summary>Legacy link targets that are missing in the output.</summary>
    public List<string> MissingLinks { get; } = new();

    public int LegacyTokenCount { get; set; }

    public bool IsValid => Errors.Count == 0 && MissingTokens.Count == 0 && MissingFragments.Count == 0 && MissingLinks.Count == 0;

    public string Summary() => IsValid
        ? $"OK — all {LegacyTokenCount} legacy words, fragments and links are present in the output."
        : $"{Errors.Count} structural error(s), {MissingTokens.Count} missing word(s), {MissingFragments.Count} missing fragment(s), {MissingLinks.Count} missing link(s).";
}

/// <summary>
/// Compares the generated HTML against the legacy HTML to prove nothing was lost:
/// every legacy word (as a multiset), every longer text fragment and every link must be present.
/// </summary>
public static class OutputValidator
{
    private static readonly Regex Squeeze = new(@"[\s:·•—–\-|,;.()\[\]""'’‘“”/]+", RegexOptions.Compiled);
    private const string TrimChars = ".,:;·•—–-|()[]\"'’‘“”!?*";

    /// <param name="labels">Header/label texts. A legacy layout may repeat a label per record (e.g. one card per
    /// passenger) while the output shows it once as a column header, so label words are checked for presence only.</param>
    /// <param name="optionalLabels">Labels of columns that are empty in every record; the target format leaves them out.</param>
    public static ValidationResult Validate(string legacyHtml, string outputHtml, IEnumerable<string>? labels = null, IEnumerable<string>? optionalLabels = null)
    {
        var result = new ValidationResult();
        CheckStructure(outputHtml, result);

        var legacyDoc = LegacyHtmlReader.Load(legacyHtml);
        var legacyFragments = LegacyFragments(legacyDoc);
        var legacyLinks = LegacyHtmlReader.Read(legacyDoc).SelectMany(Links).Select(l => l.Href).Distinct().ToList();

        var outDoc = LegacyHtmlReader.Load(outputHtml);
        var outText = VisibleText(outDoc);
        var outHrefs = outDoc.DocumentNode.SelectNodes("//a[@href]")?.Select(a => HtmlEntity.DeEntitize(a.GetAttributeValue("href", ""))).ToHashSet() ?? new HashSet<string>();

        // 1. Word multiset: each legacy word must appear at least as often in the output.
        var legacyCounts = CountTokens(legacyFragments);
        var outCounts = CountTokens(new[] { outText });
        result.LegacyTokenCount = legacyCounts.Values.Sum();
        // Label words: shown once, possibly in lower case ("Passport" → "passport 999…"), so presence only, ignoring case.
        var labelTokens = CountTokens(labels ?? Enumerable.Empty<string>()).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var optionalTokens = CountTokens(optionalLabels ?? Enumerable.Empty<string>()).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var outCountsCi = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (t, c) in outCounts) outCountsCi[t] = outCountsCi.GetValueOrDefault(t) + c;
        foreach (var (token, legacyCount) in legacyCounts)
        {
            outCounts.TryGetValue(token, out var have);
            if (labelTokens.Contains(token) || optionalTokens.Contains(token))
            {
                if (outCountsCi.ContainsKey(token) || optionalTokens.Contains(token)) continue;
                result.MissingTokens.Add(token);
                continue;
            }
            int count = legacyCount;
            if (have < count) result.MissingTokens.Add(have == 0 ? token : $"{token} (x{count - have})");
        }

        // 2. Fragments of 25+ characters must appear in sequence (spacing and separators ignored).
        var squeezedOut = Squeeze.Replace(outText, "");
        var optionalSet = (optionalLabels ?? Enumerable.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        foreach (var fragment in legacyFragments.Where(f => f.Length >= 25 && !optionalSet.Contains(f)).Distinct())
        {
            if (!squeezedOut.Contains(Squeeze.Replace(fragment, ""), StringComparison.Ordinal))
                result.MissingFragments.Add(fragment.Length > 120 ? fragment[..117] + "..." : fragment);
        }

        // 3. Links (signature, booking links, marketing links) must keep their destination.
        foreach (var href in legacyLinks)
            if (!outHrefs.Contains(href)) result.MissingLinks.Add(href);

        return result;
    }

    private static IEnumerable<Models.LinkInfo> Links(ContentBlock b) => b switch
    {
        TextBlock t => t.Links,
        TableBlock tb => tb.Table.Rows.SelectMany(r => r).SelectMany(c => c.Links),
        _ => Enumerable.Empty<Models.LinkInfo>(),
    };

    private static void CheckStructure(string html, ValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(html)) { result.Errors.Add("Output is empty."); return; }
        if (html[0] != '<' || html[^1] != '>') result.Errors.Add("Output must start with '<' and end with '>'.");
        if (!html.Contains("<html", StringComparison.OrdinalIgnoreCase) || !html.Contains("</html>", StringComparison.OrdinalIgnoreCase))
            result.Errors.Add("Output is not a complete HTML document.");
        if (Regex.IsMatch(html, @"<script\b", RegexOptions.IgnoreCase)) result.Errors.Add("Output contains JavaScript.");
        if (Regex.IsMatch(html, @"<(img|link)\b[^>]*(src|href)\s*=\s*""https?:", RegexOptions.IgnoreCase))
            result.Errors.Add("Output references external images or stylesheets.");
        if (html.Contains("{{") || html.Contains("[EDIT] Includes")) result.Errors.Add("Output still contains template placeholders.");
        int starts = Regex.Matches(html, @"SERVICE ROW \d+ : START").Count;
        int ends = Regex.Matches(html, @"SERVICE ROW \d+ : END").Count;
        if (starts != ends) result.Errors.Add($"Service row START/END comments do not match ({starts} vs {ends}).");

        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var serious = doc.ParseErrors.Where(e => e.Code != HtmlParseErrorCode.EndTagNotRequired).ToList();
        if (serious.Count > 0) result.Errors.Add($"HTML parse issues: {string.Join("; ", serious.Take(3).Select(e => $"{e.Code} at line {e.Line}"))}");
    }

    /// <summary>All visible legacy text, as lines (table cells split on line breaks).</summary>
    private static List<string> LegacyFragments(HtmlDocument doc)
    {
        var list = new List<string>();
        foreach (var block in LegacyHtmlReader.Read(doc))
        {
            if (block is TextBlock t) list.Add(t.Text);
            else if (block is TableBlock tb)
                foreach (var cell in tb.Table.Rows.SelectMany(r => r))
                    list.AddRange(cell.Text.Split('\n').Where(s => s.Length > 0));
        }
        return list;
    }

    private static string VisibleText(HtmlDocument doc)
    {
        var body = doc.DocumentNode.SelectSingleNode("//body") ?? doc.DocumentNode;
        var parts = body.DescendantsAndSelf()
            .Where(n => n.NodeType == HtmlNodeType.Text && n.ParentNode?.Name is not ("style" or "script" or "title"))
            .Select(n => LegacyHtmlReader.Clean(((HtmlTextNode)n).Text))
            .Where(s => s.Length > 0);
        return string.Join(" ", parts);
    }

    private static Dictionary<string, int> CountTokens(IEnumerable<string> texts)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var text in texts)
        foreach (var raw in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Trim(TrimChars.ToCharArray());
            if (token.Length == 0) continue;
            counts[token] = counts.GetValueOrDefault(token) + 1;
        }
        return counts;
    }
}
