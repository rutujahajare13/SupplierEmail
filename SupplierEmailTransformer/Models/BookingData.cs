namespace SupplierEmail.Models;

/// <summary>The intent of the legacy email, which drives header label, status pill and CTA.</summary>
public enum RequestType
{
    Unknown,
    Booking,
    Quote
}

/// <summary>A header/value pair taken from a legacy column or label. Value may be empty, never null.</summary>
public sealed record Field(string Label, string Value)
{
    public bool HasValue => !string.IsNullOrWhiteSpace(Value);
}

/// <summary>A hyperlink found in the legacy content (text is what was visible, or the image alt / URL).</summary>
public sealed record LinkInfo(string Text, string Href);

/// <summary>One line of free text, with any links it contained.</summary>
public sealed record TextLine(string Text, IReadOnlyList<LinkInfo> Links);

public sealed class ServiceItem
{
    public string DateRaw { get; set; } = "";
    public DateTime? Date { get; set; }
    public string Title { get; set; } = "";
    public string Status { get; set; } = "";

    /// <summary>All remaining columns, in original order, including empty ones.</summary>
    public List<Field> Fields { get; } = new();

    /// <summary>Long free-text descriptions, kept verbatim and untruncated.</summary>
    public List<string> Descriptions { get; } = new();

    /// <summary>Errata / safety notices attached to this service. Each entry is a list of lines.</summary>
    public List<List<string>> Notices { get; } = new();
}

public sealed class Passenger
{
    public string Title { get; set; } = "";
    public string Name { get; set; } = "";
    public string KnownAs { get; set; } = "";

    /// <summary>All remaining columns, in original order, including empty ones.</summary>
    public List<Field> Details { get; } = new();
}

public sealed class ClientNote
{
    public string Who { get; set; } = "";
    public List<Field> Fields { get; } = new();
}

public sealed class TotalCost
{
    public string Label { get; set; } = "";
    public string Amount { get; set; } = "";
    public string Currency { get; set; } = "";
    /// <summary>True when the legacy text wrote the currency before the number ("EUR 245.00").</summary>
    public bool CurrencyFirst { get; set; }
    /// <summary>The original total line, used when it could not be split into label/amount.</summary>
    public string Raw { get; set; } = "";
}

/// <summary>A legacy table that matched no known section; kept whole so no data is lost.</summary>
public sealed class ExtraTable
{
    public string Caption { get; set; } = "";
    public List<string> Headers { get; } = new();
    public List<List<string>> Rows { get; } = new();
}

/// <summary>One item of the "Additional information" section: exactly one of the properties is set.</summary>
public sealed record AdditionalItem(string? Text = null, Field? Field = null, ExtraTable? Table = null, IReadOnlyList<LinkInfo>? Links = null);

/// <summary>Column headers of the main sections, taken verbatim from the legacy tables.</summary>
public sealed class ColumnHeaders
{
    public string Date { get; set; } = "";
    public string Service { get; set; } = "";
    public string Status { get; set; } = "";
    public string PassengerTitle { get; set; } = "";
    public string PassengerName { get; set; } = "";
    public string PassengerKnownAs { get; set; } = "";
    public List<string> Notes { get; } = new();
}

/// <summary>Everything extracted from one legacy booking email.</summary>
public sealed class BookingData
{
    public RequestType RequestType { get; set; }
    public string BookingReference { get; set; } = "";
    public string Title { get; set; } = "";
    public string Greeting { get; set; } = "";
    public List<string> IntroLines { get; } = new();

    /// <summary>Header texts such as "Booking Request · 506728" or "Please book" that indicate the request type.</summary>
    public List<string> IntentHints { get; } = new();

    /// <summary>Summary lines of an already-formatted input (e.g. "24 Jan – 02 Feb 2027 · 2 adults · 18 services")
    /// that are regenerated from the actual data instead of being copied.</summary>
    public List<string> DerivedTexts { get; } = new();

    public List<ServiceItem> Services { get; } = new();
    public List<Passenger> Passengers { get; } = new();
    public List<ClientNote> ClientNotes { get; } = new();
    public TotalCost? Total { get; set; }

    /// <summary>Cost grids ("For the above services total cost are:" + Currency | Cost table), shown in the cost section.</summary>
    public List<ExtraTable> CostTables { get; } = new();

    /// <summary>Unmatched content (free text, label/value pairs, unknown tables) in original order.</summary>
    public List<AdditionalItem> Additional { get; } = new();
    public List<TextLine> Signature { get; } = new();

    public IEnumerable<string> AdditionalTexts => Additional.Where(a => a.Text != null).Select(a => a.Text!);

    public ColumnHeaders Headers { get; } = new();

    /// <summary>Section headings as written in the legacy email (key = section id).</summary>
    public Dictionary<string, string> SectionLabels { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Service column labels that are empty in every service: the 506728 format leaves them out.</summary>
    /// Service column headers are not shown either: the itinerary rows carry values only.
    public IEnumerable<string> OmittedLabels() =>
        Services.SelectMany(s => s.Fields).Select(f => f.Label)
                .Concat(new[] { Headers.Date, Headers.Service, Headers.Status })
                .Concat(SectionLabels.Values)
                // Numeric legacy dates are displayed as "24 Jan 2027" (same date, target format).
                .Concat(Services.Where(s => s.Date.HasValue).Select(s => s.DateRaw))
                .Where(l => l.Length > 0).Distinct();

    /// <summary>Every header/label text used in the output (shown once even if repeated per record in the legacy email).</summary>
    public IEnumerable<string> AllLabels()
    {
        foreach (var s in Services) foreach (var f in s.Fields) yield return f.Label;
        foreach (var p in Passengers) foreach (var f in p.Details) yield return f.Label;
        foreach (var n in ClientNotes) foreach (var f in n.Fields) yield return f.Label;
        foreach (var t in CostTables) foreach (var h in t.Headers) yield return h;
        foreach (var a in Additional)
        {
            if (a.Field != null) yield return a.Field.Label;
            if (a.Table != null) foreach (var h in a.Table.Headers) yield return h;
        }
        foreach (var h in new[] { Headers.Date, Headers.Service, Headers.Status, Headers.PassengerTitle, Headers.PassengerName, Headers.PassengerKnownAs }) yield return h;
        foreach (var h in Headers.Notes) yield return h;
        foreach (var h in SectionLabels.Values) yield return h;
    }
}
