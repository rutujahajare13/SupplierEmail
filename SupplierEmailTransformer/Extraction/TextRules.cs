using System.Globalization;
using System.Text.RegularExpressions;

namespace SupplierEmail.Extraction;

/// <summary>Keyword and pattern rules used to recognise legacy content. All matching is case-insensitive.</summary>
public static class TextRules
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    public static readonly Regex Greeting = new(@"^(dear|hello|hi|good (morning|afternoon|day))\b", Opts);
    public static readonly Regex QuoteIntent = new(@"please\s+(provide\s+(a\s+|us\s+(with\s+)?(a\s+)?)?)?quot|quot(e|ation)\s+request|request\s+for\s+(a\s+)?quot", Opts);
    public static readonly Regex BookIntent = new(@"please\s+(book|reserve|confirm)|booking\s+request|book\s+the\s+following", Opts);
    public static readonly Regex IntroLine = new(@"^(please|kindly|we would like|could you|can you|i would like)\b", Opts);
    public static readonly Regex SignOff = new(@"^((kind|best|warm|warmest|many)\s+(regards|wishes|thanks)|regards\b|(med\s+)?(vennlig|venlig|vänliga)\s+hilsen|mvh\b|vh\b|met\s+vriendelijke\s+groet|mit\s+freundlichen\s+grüßen|viele\s+grüße|cordialement|saludos|un\s+saluto|best\s*,?$|(yours\s+)?(sincerely|faithfully)|thank\s*you\b[^.]{0,40}$|thanks\b[^.]{0,40}$|cheers\b)", Opts);
    public static readonly Regex Errata = new(@"^(errata|supplier\s+(notice|alert)|safety\s+(notice|alert|warning)|health\s*&?\s*safety)\b", Opts);
    public static readonly Regex Total = new(@"^(?<label>(?i:(grand\s+)?total)\b[^:]*?)\s*:?\s+(?<amount>(?<cur1>[A-Z]{3}|[€$£¥₹])?\s*-?[\d][\d.,' ]*(?<cur2>\s*[A-Z]{3}|[€$£¥₹])?)\s*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    public static readonly Regex TotalLabel = new(@"^(grand\s+)?total\b", Opts);
    public static readonly Regex BookingRef = new(@"^(our\s+)?(booking|reservation|file|tour)?\s*(ref(erence)?\.?|no\.?|number|id|#)\s*[:.#]?\s*(?<ref>[A-Z0-9][A-Z0-9\-/]{2,})\s*$", Opts);
    public static readonly Regex BookingRefLabel = new(@"^(our\s+)?(booking|reservation|file|tour)\s*(ref(erence)?\.?|no\.?|number|id|#)?\s*:?$|^ref(erence)?\.?\s*:?$", Opts);
    // Cost grid of the legacy view: "For the above services total cost are:" followed by a Currency | Cost table.
    public static readonly Regex CostCaption = new(@"^for\s+the\s+above\s+services\s+total\s+costs?\s+(are|is)\s*:?$", Opts);
    public static readonly Regex CostHeader = new(@"^(currency|cost)$", Opts);
    public static readonly Regex Amount =new(@"(?<cur1>[A-Z]{3}|[€$£¥₹])?\s*(?<num>-?\d[\d.,' ]*\d|\d)\s*(?<cur2>[A-Z]{3}|[€$£¥₹])?", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Elements of an already-formatted (506728-style) email, recognised so they are not duplicated.
    public static readonly Regex RequestEyebrow = new(@"^(booking|quote|quotation|supplier)\s+request(\s*[·\-—–:|]\s*(?<ref>[A-Z0-9][A-Z0-9\-/]{2,}))?$", Opts);
    public static readonly Regex StatusPillText = new(@"^(please\s+book|awaiting\s+quote|awaiting\s+confirmation|please\s+review|please\s+quote)$", Opts);
    public static readonly Regex HeaderMetaLine = new(@"\d+\s+(adults?|passengers?|services?|pax)\b.*·|·.*\d+\s+(adults?|passengers?|services?)$", Opts);
    public static readonly Regex CtaLine = new(@"^(confirm\s+the\s+booking|send\s+your\s+quote|reply\s+to\s+this\s+request)\s*→?$|^or\s+simply\s+reply\s+to\s+this\s+email$", Opts);
    public static readonly Regex FooterLine = new(@"sent\s+via\s+booking\s+system\s*$", Opts);
    public static readonly Regex FooterRef = new(@"booking\s+ref\.?\s*(?<ref>[A-Z0-9][A-Z0-9\-/]{2,})", Opts);

    // Date pieces of a service laid out as separate lines ("Sun" / "24 Jan" / "2027").
    public static readonly Regex WeekdayOnly = new(@"^(mon|tue|tues|wed|thu|thur|thurs|fri|sat|sun)(day|nesday|sday|urday|rsday)?\.?$", Opts);
    public static readonly Regex DayMonthOnly = new(@"^\d{1,2}\s+(jan|feb|mar|apr|may|jun|jul|aug|sep|sept|oct|nov|dec)[a-z]*\.?$", Opts);
    public static readonly Regex YearOnly = new(@"^(19|20)\d{2}$", Opts);
    public static readonly Regex FullDateLine = new(@"^((mon|tue|wed|thu|fri|sat|sun)[a-z]*\.?,?\s+)?(\d{1,2}[\s/.\-](\d{1,2}|[a-z]{3,9})[\s/.\-,]+\d{2,4}|\d{4}-\d{2}-\d{2})$", Opts);

    // Section headings (free-text lines that introduce a section).
    public static readonly Regex PassengerHeading = new(@"^(passengers?|passenger\s+(details|list|information)|travell?ers?|travell?er\s+details|guests?|guest\s+details|pax(\s+details)?|client\s+details|names?)\s*:?$", Opts);
    public static readonly Regex ServiceHeading = new(@"^(itinerary|services?|service\s+details|details\s+of\s+(the\s+)?services|itinerary\s*[-—–:]?\s*details\s+of\s+services|details\s+of\s+(the\s+)?itinerary|requested\s+services|booking\s+details|arrangements)\s*:?$", Opts);
    public static readonly Regex NotesHeading = new(@"^((client|customer|passenger|guest|special)\s+(notes?|requests?|remarks?|comments?)|notes?|remarks?|comments?)\s*:?$", Opts);
    public static readonly Regex AdditionalHeading = new(@"^(additional\s+information|further\s+information|includes|excludes|inclusions|exclusions|terms|important\s+information|other\s+information)\s*:?$", Opts);

    // Column header keywords.
    private static readonly Regex DateHeader = new(@"\b(date|day|check[\s-]?in|arrival|from|start|dep(arture)?\s+date|travel\s+date)\b", Opts);
    private static readonly Regex NotDateHeader = new(@"birth|dob|issue|expir|valid", Opts);
    private static readonly Regex ServiceHeader = new(@"\b(services?|product|item|description|details|supplier|accommodation|hotel|activity|activities|transfer|flight|excursion|tour)\b", Opts);
    private static readonly Regex StatusHeader = new(@"\b(status|action|request(ed)?\s*(type|action)?|req\.?|type\s+of\s+request)\b", Opts);
    private static readonly Regex DescriptionHeader = new(@"\b(description|details|itinerary\s+text|long\s+text|info(rmation)?|notes?)\b", Opts);
    private static readonly Regex PassengerHeader = new(@"\b(name|surname|first\s*name|given\s*name|last\s*name|family\s*name|passengers?|travell?ers?|guests?|pax)\b", Opts);
    private static readonly Regex NotesHeader = new(@"\b(notes?|comments?|remarks?|special\s+requests?)\b", Opts);

    public static readonly Regex TitleHeader = new(@"^(title|salutation|mr\s*/\s*mrs)$", Opts);
    public static readonly Regex FullNameHeader = new(@"^(full\s+)?name$|^(passenger|traveller|traveler|guest|pax|client)(\s+name)?$|^name\s+of\s+passenger$", Opts);
    public static readonly Regex FirstNameHeader = new(@"^(first|given|fore)\s*names?$", Opts);
    public static readonly Regex MiddleNameHeader = new(@"^(middle|second)\s*names?$", Opts);
    public static readonly Regex LastNameHeader = new(@"^(last|sur|family)\s*names?$|^surname$", Opts);
    public static readonly Regex KnownAsHeader = new(@"^(known\s+as|preferred\s+name|nick\s*name|aka|called)$", Opts);

    public static bool IsDateHeader(string h) => DateHeader.IsMatch(h) && !NotDateHeader.IsMatch(h);
    public static bool IsServiceHeader(string h) => ServiceHeader.IsMatch(h);
    public static bool IsStatusHeader(string h) => StatusHeader.IsMatch(h);
    public static bool IsDescriptionHeader(string h) => DescriptionHeader.IsMatch(h);
    public static bool IsPassengerHeader(string h) => PassengerHeader.IsMatch(h);
    public static bool IsNotesHeader(string h) => NotesHeader.IsMatch(h);

    /// <summary>Statuses that legacy systems put in a service row, used to recognise header-less status columns.</summary>
    public static readonly Regex StatusValue = new(@"^(book|booked|info|information|quote|quotation|request|on\s*request|confirm(ed)?|cancel(led)?|amend(ed)?|ok|rq|ok|wl|waitlist(ed)?|hold|option|tba|tbc|pending)$", Opts);

    private static readonly string[] DateFormats =
    {
        "d MMM yyyy", "dd MMM yyyy", "d MMMM yyyy", "dd MMMM yyyy", "d-MMM-yyyy", "dd-MMM-yyyy", "d MMM yy", "dd MMM yy",
        "d/M/yyyy", "dd/MM/yyyy", "d.M.yyyy", "dd.MM.yyyy", "d-M-yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "yyyy/MM/dd",
        "d/M/yy", "dd/MM/yy", "MMM d yyyy", "MMM d, yyyy", "MMMM d, yyyy", "d MMM, yyyy",
        "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "d MMM yyyy HH:mm", "yyyy-MM-ddTHH:mm:ss",
    };

    private static readonly Regex LeadingWeekday = new(@"^(mon|tue|tues|wed|thu|thur|thurs|fri|sat|sun)(day|nesday|sday|urday|rsday)?\.?,?\s+", Opts);

    /// <summary>Parses the date at the start of a cell (day-first for numeric dates). Never throws.</summary>
    public static DateTime? TryParseDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = LeadingWeekday.Replace(raw.Trim(), "");
        text = Regex.Replace(text, @"(\d)(st|nd|rd|th)\b", "$1", RegexOptions.IgnoreCase);
        var candidates = new List<string> { text };
        // The date may be followed by more text (e.g. "17 Nov 2026 – 3 nights"): try progressively shorter prefixes.
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int n = Math.Min(words.Length - 1, 4); n >= 1; n--) candidates.Add(string.Join(' ', words.Take(n)));

        foreach (var c in candidates)
        {
            if (DateTime.TryParseExact(c, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var d))
                return d;
        }
        return null;
    }

    /// <summary>Splits a total amount into number and currency without changing any characters.</summary>
    public static (string amount, string currency) SplitAmount(string amountText)
    {
        var m = Amount.Match(amountText);
        if (!m.Success) return (amountText.Trim(), "");
        var num = m.Groups["num"];
        var cur1 = m.Groups["cur1"];
        bool symbolFirst = cur1.Success && cur1.Value.Length == 1;
        // A leading symbol stays attached exactly as written ("£ 3,410.50" keeps its space).
        var amount = symbolFirst ? amountText[cur1.Index..(num.Index + num.Length)] : num.Value;
        var code = cur1.Success && cur1.Value.Length == 3 ? cur1.Value
                 : m.Groups["cur2"].Success ? m.Groups["cur2"].Value.Trim() : "";
        // Keep any trailing text that is not part of the amount (e.g. "incl. VAT") with the currency.
        var rest = amountText[(m.Index + m.Length)..].Trim();
        var currency = string.Join(" ", new[] { code, rest }.Where(s => s.Length > 0));
        return (amount.Trim(), currency);
    }
}
