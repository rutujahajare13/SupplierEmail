using System.Text.RegularExpressions;
using HtmlAgilityPack;
using SupplierEmail.Models;
using SupplierEmail.Parsing;

namespace SupplierEmail.Extraction;

/// <summary>
/// Turns the ordered legacy content blocks into a <see cref="BookingData"/> model.
/// Rule of thumb: anything that is not recognised is kept as "Additional information",
/// so data is never discarded.
/// </summary>
public sealed class BookingExtractor
{
    private enum Section { None, Services, Passengers, Notes, Additional }

    private readonly BookingData _data = new();
    private Section _section = Section.None;
    private bool _inSignature;
    private bool _afterCta;
    private bool _titleFromBody;
    private List<string>? _openNotice;
    private string? _pendingCostCaption;

    /// <summary>A cost caption that was not followed by a cost table is kept as ordinary text.</summary>
    private void FlushCostCaption()
    {
        if (_pendingCostCaption == null) return;
        _data.Additional.Add(new AdditionalItem(Text: _pendingCostCaption));
        _pendingCostCaption = null;
    }

    /// <summary>"For the above services total cost are:" + a Currency | Cost table form the cost section.</summary>
    private bool TryCostTable(RawTable table)
    {
        if (_pendingCostCaption == null) return false;
        var (headers, dataStart, _) = DetectHeader(table);
        if (headers.Count == 0 || !headers.All(h => TextRules.CostHeader.IsMatch(h)))
        {
            FlushCostCaption();
            return false;
        }
        var cost = new ExtraTable { Caption = _pendingCostCaption };
        cost.Headers.AddRange(headers);
        foreach (var row in table.Rows.Skip(dataStart).Where(r => r.Any(c => c.Text.Length > 0)))
            cost.Rows.Add(row.Select(c => c.Text.Replace("\n", " · ")).ToList());
        _data.CostTables.Add(cost);
        _pendingCostCaption = null;
        return true;
    }

    // State for services written as blocks of lines instead of table rows.
    private string _pendingWeekday = "";
    private string _pendingDayMonth = "";
    private ServiceItem? _streamService;
    private int _streamLinesSinceTitle;

    /// <summary>
    /// Recognises a service written as a block of lines, e.g. the 506728 layout:
    ///   Sun / 24 Jan / 2027 / Taj Mahal Palace / Book / Mumbai · Taj Club Sea View · … / description / Errata …
    /// A weekday and/or date starts a new service; the next lines fill title, status, details and description.
    /// </summary>
    private bool TryStreamService(string text)
    {
        if (_section != Section.Services) return false;

        if (TextRules.WeekdayOnly.IsMatch(text)) { _pendingWeekday = text; _pendingDayMonth = ""; return true; }
        if (TextRules.DayMonthOnly.IsMatch(text)) { _pendingDayMonth = text; return true; }

        string? dateRaw = null;
        bool lineIsDate = true;
        if (TextRules.YearOnly.IsMatch(text) && _pendingDayMonth.Length > 0) dateRaw = _pendingDayMonth + " " + text;
        else if (text.Length <= 32 && TextRules.FullDateLine.IsMatch(text)) dateRaw = text;
        else if (_pendingDayMonth.Length > 0) { dateRaw = _pendingDayMonth; lineIsDate = false; }   // "24 Jan" with no year line

        if (dateRaw != null)
        {
            if (_pendingWeekday.Length > 0) dateRaw = _pendingWeekday + " " + dateRaw;
            _pendingWeekday = _pendingDayMonth = "";
            StartStreamService(dateRaw);
            return lineIsDate || TryStreamService(text);
        }

        if (_streamService == null || _streamService != _data.Services.LastOrDefault() || _openNotice != null) return false;

        var s = _streamService;
        if (s.Title.Length == 0) { s.Title = text; _streamLinesSinceTitle = 0; return true; }
        _streamLinesSinceTitle++;
        if (s.Status.Length == 0 && _streamLinesSinceTitle == 1 && TextRules.StatusValue.IsMatch(text)) { s.Status = text; _streamLinesSinceTitle = 0; return true; }
        // The first short line after title/status is the details line ("Mumbai · Taj Club Sea View · 2 AD").
        if (s.Fields.Count == 0 && s.Descriptions.Count == 0 && _streamLinesSinceTitle == 1 && text.Length <= 250 && (text.Contains(" · ") || text.Length <= 60))
        {
            foreach (var part in text.Split(" · ", StringSplitOptions.RemoveEmptyEntries))
                s.Fields.Add(new Field("", part.Trim()));
            return true;
        }
        s.Descriptions.Add(text);
        return true;
    }

    private void StartStreamService(string dateRaw)
    {
        _openNotice = null;
        _streamService = new ServiceItem { DateRaw = dateRaw, Date = TextRules.TryParseDate(dateRaw) };
        _streamLinesSinceTitle = -1;
        _data.Services.Add(_streamService);
    }

    /// <summary>A one-row "title | status" table inside a block-style service (506728 layout).</summary>
    private bool TryStreamTitleTable(RawTable table)
    {
        if (_section != Section.Services || _streamService == null || _streamService != _data.Services.LastOrDefault()
            || _streamService.Title.Length > 0 || table.Rows.Count != 1 || table.Rows[0].Count > 2) return false;
        var cells = table.Rows[0];
        _streamService.Title = cells[0].Text.Replace("\n", " ");
        if (cells.Count > 1) _streamService.Status = cells[1].Text.Replace("\n", " ");
        _streamLinesSinceTitle = 0;
        return true;
    }

    public static BookingData Extract(HtmlDocument doc)
    {
        var extractor = new BookingExtractor();
        var title = LegacyHtmlReader.ReadDocumentTitle(doc);
        extractor._data.Title = title;
        foreach (var block in LegacyHtmlReader.Read(doc))
            extractor.Process(block);
        extractor.Finish();
        return extractor._data;
    }

    private void Process(ContentBlock block)
    {
        switch (block)
        {
            case TableBlock t:
                _openNotice = null;
                if (_inSignature) { AddTableToSignature(t.Table); return; }
                ProcessTable(t.Table);
                break;
            case TextBlock line:
                ProcessLine(line);
                break;
        }
    }

    // ------------------------------------------------------------------ free text

    private void ProcessLine(TextBlock line)
    {
        var text = line.Text;
        if (text.Length == 0) return;

        // Footer line of an already-formatted email ("[Your Company] · Booking ref. 506728 · Sent via booking system").
        if (TextRules.FooterLine.IsMatch(text))
        {
            var fr = TextRules.FooterRef.Match(text);
            if (fr.Success && _data.BookingReference.Length == 0) _data.BookingReference = fr.Groups["ref"].Value;
            return;
        }

        // Cost caption: belongs to the cost table that follows, not to the last service.
        if (!_inSignature && TextRules.CostCaption.IsMatch(text))
        {
            FlushCostCaption();
            _pendingCostCaption = text;
            _openNotice = null;
            _section = Section.None;
            return;
        }
        FlushCostCaption();

        if (_inSignature)
        {
            _data.Signature.Add(new TextLine(text, line.Links));
            return;
        }

        // Call-to-action of an already-formatted email: regenerated by the template; what follows is the signature.
        if (TextRules.CtaLine.IsMatch(text))
        {
            _openNotice = null;
            _afterCta = true;
            return;
        }
        if (_afterCta)
        {
            _inSignature = true;
            _data.Signature.Add(new TextLine(text, line.Links));
            return;
        }

        // Header eyebrow / status pill / meta line ("Booking Request · 506728", "Please book", "24 Jan – 02 Feb 2027 · 2 adults · 18 services").
        if (_data.Greeting.Length == 0 && _data.Services.Count == 0)
        {
            var eb = TextRules.RequestEyebrow.Match(text);
            if (eb.Success)
            {
                if (eb.Groups["ref"].Success && _data.BookingReference.Length == 0) _data.BookingReference = eb.Groups["ref"].Value;
                _data.IntentHints.Add(text);
                return;
            }
            if (TextRules.StatusPillText.IsMatch(text)) { _data.IntentHints.Add(text); return; }
            if (TextRules.HeaderMetaLine.IsMatch(text)) { _data.DerivedTexts.Add(text); return; }   // recomputed from the data
        }

        if (TextRules.SignOff.IsMatch(text) && (_data.Greeting.Length > 0 || _data.Services.Count > 0 || _data.Passengers.Count > 0))
        {
            _openNotice = null;
            _inSignature = true;
            _data.Signature.Add(new TextLine(text, line.Links));
            return;
        }

        // Section headings: remember the legacy wording so it is shown as the section label.
        if (TrySetSection(text)) { _openNotice = null; return; }

        if (_data.Greeting.Length == 0 && TextRules.Greeting.IsMatch(text))
        {
            _data.Greeting = text;
            return;
        }

        if (_data.Services.Count == 0 && _data.Passengers.Count == 0 && TextRules.IntroLine.IsMatch(text)
            && (TextRules.BookIntent.IsMatch(text) || TextRules.QuoteIntent.IsMatch(text) || _data.Greeting.Length > 0))
        {
            _data.IntroLines.Add(text);
            return;
        }

        if (_data.BookingReference.Length == 0)
        {
            var refMatch = TextRules.BookingRef.Match(text);
            if (refMatch.Success && Regex.IsMatch(text, @"ref|booking|reservation|no\.|number|#", RegexOptions.IgnoreCase))
            {
                _data.BookingReference = refMatch.Groups["ref"].Value;
                _data.Additional.Add(new AdditionalItem(Field: SplitLabelValue(text)));
                return;
            }
        }

        var total = TextRules.Total.Match(text);
        if (total.Success && _data.Total == null)
        {
            _data.Total = BuildTotal(total.Groups["label"].Value.Trim(), total.Groups["amount"].Value.Trim(), text);
            return;
        }

        if (TextRules.Errata.IsMatch(text) && _data.Services.Count > 0)
        {
            _openNotice = new List<string> { text };
            _data.Services[^1].Notices.Add(_openNotice);
            return;
        }

        // Services laid out as blocks rather than table rows (weekday / date / year, title, status, details…).
        if (TryStreamService(text)) return;

        if (_openNotice != null && !line.IsHeading)
        {
            _openNotice.Add(text);
            return;
        }

        // Title: a heading before the greeting that is not a known section. A visible heading wins over <title>.
        if (line.IsHeading && _data.Greeting.Length == 0 && _data.Services.Count == 0)
        {
            if (!_titleFromBody) { _data.Title = text; _titleFromBody = true; return; }
            if (string.Equals(_data.Title, text, StringComparison.OrdinalIgnoreCase)) return;
        }

        switch (_section)
        {
            case Section.Notes:
                var note = new ClientNote();
                var lv = SplitLabelValue(text);
                if (lv.Label.Length > 0 && lv.Label.Length <= 40) { note.Who = lv.Label; note.Fields.Add(new Field("", lv.Value)); }
                else note.Fields.Add(new Field("", text));
                _data.ClientNotes.Add(note);
                return;
            case Section.Services when _data.Services.Count > 0 && !line.IsHeading:
                _data.Services[^1].Descriptions.Add(text);
                return;
            default:
                _data.Additional.Add(new AdditionalItem(Text: text, Links: line.Links));
                return;
        }
    }

    private bool TrySetSection(string text)
    {
        if (text.Length > 60) return false;
        (Section section, string key)? hit =
            TextRules.ServiceHeading.IsMatch(text) ? (Section.Services, "services") :
            TextRules.PassengerHeading.IsMatch(text) ? (Section.Passengers, "passengers") :
            TextRules.NotesHeading.IsMatch(text) ? (Section.Notes, "notes") :
            TextRules.AdditionalHeading.IsMatch(text) ? (Section.Additional, "additional") : null;
        if (hit == null) return false;

        _section = hit.Value.section;
        var label = text.TrimEnd(':', ' ');
        if (_data.SectionLabels.TryGetValue(hit.Value.key, out var existing))
        {
            // A second heading of the same kind (e.g. "Includes" then "Excludes") is content: keep it.
            if (hit.Value.section == Section.Additional || !string.Equals(existing, label, StringComparison.OrdinalIgnoreCase))
            {
                _data.Additional.Add(new AdditionalItem(Text: text));
            }
        }
        else
        {
            _data.SectionLabels[hit.Value.key] = label;
            // "Includes"/"Excludes" headings are content in their own right, not just a section label.
            if (hit.Value.section == Section.Additional && !Regex.IsMatch(label, "information", RegexOptions.IgnoreCase))
                _data.Additional.Add(new AdditionalItem(Text: text));
        }
        return true;
    }

    // ------------------------------------------------------------------ tables

    private enum TableKind { Service, Passenger, Notes, KeyValue, Generic }

    private void ProcessTable(RawTable table)
    {
        if (TryCostTable(table)) return;
        if (TryStreamTitleTable(table)) return;

        // Header row of an already-formatted email: "Booking Request · 506728 | Please book".
        if (_data.Greeting.Length == 0 && _data.Services.Count == 0 && table.Rows.Count == 1
            && table.Rows[0].Where(c => c.Text.Length > 0).All(c => TextRules.RequestEyebrow.IsMatch(c.Text) || TextRules.StatusPillText.IsMatch(c.Text))
            && table.Rows[0].Any(c => c.Text.Length > 0))
        {
            foreach (var c in table.Rows[0].Where(c => c.Text.Length > 0))
                ProcessLine(new TextBlock(c.Text, c.Links, false));
            return;
        }
        var (headers, dataStart, captionRow) = DetectHeader(table);
        // Captions that name a known section set that section; any other caption is content and is kept.
        var captions = new[] { table.Caption, captionRow }.Where(c => c.Length > 0 && !TrySetSection(c)).ToList();

        var rows = table.Rows.Skip(dataStart).Where(r => r.Any(c => c.Text.Length > 0)).ToList();
        var kind = Classify(headers, rows);

        switch (kind)
        {
            case TableKind.Service: ReadServices(headers, rows); _section = Section.Services; break;
            case TableKind.Passenger: ReadPassengers(headers, rows); _section = Section.Passengers; break;
            case TableKind.Notes: ReadNotes(headers, rows); break;
            case TableKind.KeyValue: ReadKeyValue(rows); break;
            default: ReadGeneric(headers, rows, string.Join(" · ", captions)); captions.Clear(); _section = Section.None; break;
        }
        foreach (var c in captions) _data.Additional.Add(new AdditionalItem(Text: c));
    }

    private static (List<string> headers, int dataStart, string caption) DetectHeader(RawTable t)
    {
        if (t.Rows.Count == 0) return (new(), 0, "");
        string caption = "";
        int start = 0;
        // A single full-width first row followed by a header row is a caption ("Passengers").
        if (t.Rows.Count > 1 && t.Rows[0].Count(c => c.Text.Length > 0) == 1 && t.Rows[0].Count == 1 && t.Rows[1].Count > 1)
        {
            caption = t.Rows[0][0].Text;
            start = 1;
        }
        var row = t.Rows[start];
        bool allHeaderCells = row.All(c => c.IsHeader || c.Text.Length == 0) && row.Any(c => c.Text.Length > 0);
        int keywordHits = row.Count(c => IsKnownHeader(c.Text));
        bool looksLikeData = row.Any(c => TextRules.TryParseDate(c.Text) != null || c.Text.Length > 40);

        if (row.Count >= 2 && (allHeaderCells || (keywordHits >= 2 && !looksLikeData)))
            return (row.Select(c => c.Text.Replace("\n", " ").TrimEnd(':').Trim()).ToList(), start + 1, caption);

        return (new(), start, caption);
    }

    private static bool IsKnownHeader(string h) =>
        h.Length <= 40 && (TextRules.IsDateHeader(h) || TextRules.IsServiceHeader(h) || TextRules.IsStatusHeader(h)
        || TextRules.IsPassengerHeader(h) || TextRules.IsNotesHeader(h) || TextRules.TitleHeader.IsMatch(h)
        || TextRules.KnownAsHeader.IsMatch(h) || Regex.IsMatch(h, @"^(qty|quantity|nights?|units?|pax|adults?|children|room|board|basis|location|city|from|to|price|rate|amount|dob|date of birth|nationality|passport)$", RegexOptions.IgnoreCase));

    private static TableKind Classify(List<string> headers, List<List<RawCell>> rows)
    {
        if (headers.Count > 0)
        {
            bool hasDate = headers.Any(TextRules.IsDateHeader);
            bool hasService = headers.Any(h => TextRules.IsServiceHeader(h) && !TextRules.IsNotesHeader(h));
            bool hasStatus = headers.Any(TextRules.IsStatusHeader);
            bool hasPaxName = headers.Any(h => TextRules.FullNameHeader.IsMatch(h) || TextRules.FirstNameHeader.IsMatch(h)
                                              || TextRules.LastNameHeader.IsMatch(h) || TextRules.KnownAsHeader.IsMatch(h));
            bool hasNotes = headers.Any(TextRules.IsNotesHeader);

            if (hasNotes && headers.Count <= 3 && !hasDate && !hasService) return TableKind.Notes;
            if (hasDate && (hasService || hasStatus)) return TableKind.Service;
            if (hasPaxName || (headers.Any(TextRules.IsPassengerHeader) && !hasService)) return TableKind.Passenger;
            return TableKind.Generic;
        }

        if (rows.Count == 0) return TableKind.Generic;

        bool keyValue = rows.All(r => r.Count(c => c.Text.Length > 0) <= 2 && r.Count <= 3)
                        && rows.All(r => r[0].Text.Length <= 45);
        if (keyValue && rows.Count(r => r.Count >= 2) >= Math.Max(1, rows.Count / 2)) return TableKind.KeyValue;

        int dated = rows.Count(r => r.Count >= 2 && TextRules.TryParseDate(r[0].Text) != null);
        if (dated > 0 && dated >= rows.Count(r => r.Count >= 2) / 2.0) return TableKind.Service;

        return TableKind.Generic;
    }

    // ---- services

    private void ReadServices(List<string> headers, List<List<RawCell>> rows)
    {
        int width = headers.Count > 0 ? headers.Count : rows.Max(r => r.Count);
        int dateCol = -1, statusCol = -1, titleCol = -1;
        var descCols = new HashSet<int>();

        if (headers.Count > 0)
        {
            dateCol = headers.FindIndex(TextRules.IsDateHeader);
            statusCol = headers.FindIndex(h => TextRules.IsStatusHeader(h));
            titleCol = headers.FindIndex(h => Regex.IsMatch(h, @"\b(services?|product|item|supplier|accommodation|hotel|activity|transfer|flight|excursion|tour|name)\b", RegexOptions.IgnoreCase)
                                              && !TextRules.IsDateHeader(h) && !TextRules.IsStatusHeader(h));
            if (titleCol < 0) titleCol = headers.FindIndex(h => TextRules.IsDescriptionHeader(h));
            // A "Description"-type column is shown as paragraphs only when it really holds prose;
            // short values (e.g. "Room / details: Sea View") stay labelled meta fields.
            for (int i = 0; i < headers.Count; i++)
            {
                if (i == titleCol || i == dateCol || i == statusCol || !TextRules.IsDescriptionHeader(headers[i])) continue;
                var values = rows.Where(r => r.Count > i && r[i].Text.Length > 0).Select(r => r[i].Text).ToList();
                if (values.Count > 0 && values.Average(v => v.Length) > 60) descCols.Add(i);
            }
        }
        else
        {
            dateCol = 0;
            for (int i = 1; i < width; i++)
            {
                var values = rows.Where(r => r.Count > i && r[i].Text.Length > 0).Select(r => r[i].Text).ToList();
                if (values.Count > 0 && statusCol < 0 && values.All(v => TextRules.StatusValue.IsMatch(v))) statusCol = i;
            }
        }

        // Columns whose values are long free text are descriptions, not meta fields.
        for (int i = 0; i < width; i++)
        {
            if (i == dateCol || i == statusCol) continue;
            var values = rows.Where(r => r.Count > i && r[i].Text.Length > 0).Select(r => r[i].Text).ToList();
            if (values.Count > 0 && values.Average(v => v.Length) > 140) descCols.Add(i);
        }
        if (titleCol < 0 || descCols.Contains(titleCol))
            titleCol = Enumerable.Range(0, width).FirstOrDefault(i => i != dateCol && i != statusCol && !descCols.Contains(i), -1);
        descCols.Remove(titleCol);

        if (headers.Count > 0)
        {
            if (dateCol >= 0 && _data.Headers.Date.Length == 0) _data.Headers.Date = headers[dateCol];
            if (titleCol >= 0 && _data.Headers.Service.Length == 0) _data.Headers.Service = headers[titleCol];
            if (statusCol >= 0 && _data.Headers.Status.Length == 0) _data.Headers.Status = headers[statusCol];
        }

        foreach (var row in rows)
        {
            var nonEmpty = row.Where(c => c.Text.Length > 0).ToList();

            // Total row inside the services table.
            var totalCell = row.FindIndex(c => TextRules.TotalLabel.IsMatch(c.Text));
            if (totalCell >= 0 && (dateCol < 0 || dateCol >= row.Count || TextRules.TryParseDate(row[dateCol].Text) == null) && nonEmpty.Count <= 3)
            {
                var label = row[totalCell].Text;
                var amount = string.Join(" ", row.Skip(totalCell + 1).Select(c => c.Text).Where(s => s.Length > 0));
                var m = TextRules.Total.Match(label);
                _data.Total = amount.Length > 0 ? BuildTotal(label.TrimEnd(':'), amount, label + " " + amount)
                            : m.Success ? BuildTotal(m.Groups["label"].Value, m.Groups["amount"].Value, label)
                            : BuildTotal(label, "", label);
                continue;
            }

            // A row with one cell (or a single filled spanning cell) continues the previous service.
            bool continuation = _data.Services.Count > 0 &&
                                (row.Count == 1 || (nonEmpty.Count == 1 && row.Count < width && nonEmpty[0].ColSpan > 1));
            if (continuation)
            {
                var (before, notice) = SplitErrata(nonEmpty[0].Text);
                if (before.Length > 0) _data.Services[^1].Descriptions.Add(before);
                if (notice != null) _data.Services[^1].Notices.Add(notice);
                continue;
            }

            var service = new ServiceItem();
            for (int i = 0; i < row.Count; i++)
            {
                var (value, notice) = SplitErrata(row[i].Text);
                if (notice != null) service.Notices.Add(notice);
                string header = i < headers.Count ? headers[i] : "";

                if (i == dateCol)
                {
                    service.DateRaw = value.Replace("\n", " ");
                    service.Date = TextRules.TryParseDate(service.DateRaw);
                }
                else if (i == statusCol) service.Status = value.Replace("\n", " ");
                else if (i == titleCol)
                {
                    // First line is the title; further lines in the same cell are description.
                    var lines = value.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    service.Title = lines.FirstOrDefault() ?? "";
                    service.Descriptions.AddRange(lines.Skip(1));
                }
                else if (descCols.Contains(i))
                {
                    if (value.Length > 0) service.Descriptions.AddRange(value.Split('\n', StringSplitOptions.RemoveEmptyEntries));
                    else if (header.Length > 0) service.Fields.Add(new Field(header, ""));
                }
                else service.Fields.Add(new Field(header, value.Replace("\n", " · ")));
            }
            // Columns missing from a short row are still shown, with an empty value.
            for (int i = row.Count; i < headers.Count; i++)
                if (i != dateCol && i != statusCol && i != titleCol) service.Fields.Add(new Field(headers[i], ""));

            _data.Services.Add(service);
        }
    }

    /// <summary>Splits a cell into normal text and an errata/safety notice that starts on its own line.</summary>
    private static (string before, List<string>? notice) SplitErrata(string cellText)
    {
        var lines = cellText.Split('\n');
        int idx = Array.FindIndex(lines, l => TextRules.Errata.IsMatch(l.Trim()));
        if (idx < 0) return (cellText, null);
        var before = string.Join("\n", lines.Take(idx)).Trim();
        var notice = lines.Skip(idx).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        return (before, notice);
    }

    // ---- passengers

    private void ReadPassengers(List<string> headers, List<List<RawCell>> rows)
    {
        int Find(Regex r) => headers.FindIndex(h => r.IsMatch(h));
        int titleCol = Find(TextRules.TitleHeader);
        int fullCol = Find(TextRules.FullNameHeader);
        int firstCol = Find(TextRules.FirstNameHeader);
        int middleCol = Find(TextRules.MiddleNameHeader);
        int lastCol = Find(TextRules.LastNameHeader);
        int knownCol = Find(TextRules.KnownAsHeader);
        if (fullCol < 0 && firstCol < 0 && lastCol < 0)
            fullCol = headers.FindIndex(h => TextRules.IsPassengerHeader(h));
        if (fullCol < 0 && firstCol < 0 && lastCol < 0)
            fullCol = Enumerable.Range(0, headers.Count).FirstOrDefault(i => i != titleCol && i != knownCol, 0);

        var nameCols = new[] { fullCol, firstCol, middleCol, lastCol }.Where(i => i >= 0).ToList();

        if (_data.Headers.PassengerName.Length == 0)
        {
            _data.Headers.PassengerTitle = titleCol >= 0 ? headers[titleCol] : "";
            _data.Headers.PassengerName = string.Join(" / ", nameCols.Select(i => headers[i]));
            _data.Headers.PassengerKnownAs = knownCol >= 0 ? headers[knownCol] : "";
        }

        foreach (var row in rows)
        {
            string Cell(int i) => i >= 0 && i < row.Count ? row[i].Text.Replace("\n", " ") : "";
            var nonEmpty = row.Where(c => c.Text.Length > 0).ToList();

            if (_data.Passengers.Count > 0 && (row.Count == 1 || (nonEmpty.Count == 1 && nonEmpty[0].ColSpan > 1 && row.Count < headers.Count)))
            {
                foreach (var line in nonEmpty[0].Text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    // "Not provided: weight · height" lists empty fields: keep them as empty fields.
                    var np = Regex.Match(line, @"^not\s+provided\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                    if (np.Success)
                    {
                        foreach (var label in np.Groups[1].Value.Split('·', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                            _data.Passengers[^1].Details.Add(new Field(label, ""));
                        continue;
                    }
                    // "DOB 1 Jan 1971 · British · passport …" is an already-formatted detail line: keep each part.
                    if (line.Contains(" · ") && !line.Contains(':'))
                    {
                        foreach (var part in line.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                            _data.Passengers[^1].Details.Add(new Field("", part));
                        continue;
                    }
                    _data.Passengers[^1].Details.Add(SplitLabelValue(line));
                }
                continue;
            }

            var p = new Passenger
            {
                Title = Cell(titleCol),
                Name = fullCol >= 0 ? Cell(fullCol)
                     : string.Join(" ", new[] { Cell(firstCol), Cell(middleCol), Cell(lastCol) }.Where(s => s.Length > 0)),
                KnownAs = Cell(knownCol),
            };
            for (int i = 0; i < Math.Max(row.Count, headers.Count); i++)
            {
                if (i == titleCol || i == knownCol || nameCols.Contains(i)) continue;
                p.Details.Add(new Field(i < headers.Count ? headers[i] : "", Cell(i)));
            }
            _data.Passengers.Add(p);
        }
    }

    // ---- notes

    private void ReadNotes(List<string> headers, List<List<RawCell>> rows)
    {
        if (_data.Headers.Notes.Count == 0) _data.Headers.Notes.AddRange(headers);
        int whoCol = headers.FindIndex(h => !TextRules.IsNotesHeader(h));
        foreach (var row in rows)
        {
            var note = new ClientNote();
            for (int i = 0; i < Math.Max(row.Count, headers.Count); i++)
            {
                var text = i < row.Count ? row[i].Text.Replace("\n", " ") : "";
                if (i == whoCol) note.Who = text;
                else note.Fields.Add(new Field(i < headers.Count ? headers[i] : "", text));
            }
            _data.ClientNotes.Add(note);
        }
    }

    // ---- label/value tables (booking header blocks, vertical passenger or service cards)

    private void ReadKeyValue(List<List<RawCell>> rows)
    {
        var pairs = new List<Field>();
        foreach (var row in rows)
        {
            var cells = row.Where(c => c.Text.Length > 0).Select(c => c.Text.Replace("\n", " ")).ToList();
            if (cells.Count == 0) continue;
            if (cells.Count == 1)
            {
                var lv = SplitLabelValue(cells[0]);
                pairs.Add(lv.Label.Length > 0 ? lv : new Field("", cells[0]));
            }
            else pairs.Add(new Field(cells[0].TrimEnd(':', ' '), string.Join(" ", cells.Skip(1))));
        }

        var labels = pairs.Select(p => p.Label).ToList();
        bool isPassenger = labels.Any(l => TextRules.FullNameHeader.IsMatch(l) || TextRules.FirstNameHeader.IsMatch(l) || TextRules.LastNameHeader.IsMatch(l));
        bool isService = labels.Any(TextRules.IsDateHeader) && labels.Any(l => TextRules.IsServiceHeader(l));

        if (isService)
        {
            var headers = pairs.Select(p => p.Label).ToList();
            var row = pairs.Select(p => new RawCell { Text = p.Value }).ToList();
            ReadServices(headers, new List<List<RawCell>> { row });
            _section = Section.Services;
            return;
        }
        if (isPassenger)
        {
            var headers = pairs.Select(p => p.Label).ToList();
            var row = pairs.Select(p => new RawCell { Text = p.Value }).ToList();
            ReadPassengers(headers, new List<List<RawCell>> { row });
            _section = Section.Passengers;
            return;
        }

        foreach (var pair in pairs)
        {
            if (TextRules.TotalLabel.IsMatch(pair.Label) && _data.Total == null)
            {
                _data.Total = BuildTotal(pair.Label, pair.Value, pair.Label + " " + pair.Value);
                continue;
            }
            if (_data.BookingReference.Length == 0 && TextRules.BookingRefLabel.IsMatch(pair.Label) && pair.HasValue)
                _data.BookingReference = pair.Value.Trim();
            if (TextRules.Greeting.IsMatch(pair.Label) && _data.Greeting.Length == 0 && !pair.HasValue)
            {
                _data.Greeting = pair.Label;
                continue;
            }
            _data.Additional.Add(new AdditionalItem(Field: pair));
        }
    }

    private void ReadGeneric(List<string> headers, List<List<RawCell>> rows, string caption)
    {
        var table = new ExtraTable { Caption = caption };
        table.Headers.AddRange(headers);
        foreach (var row in rows) table.Rows.Add(row.Select(c => c.Text.Replace("\n", " · ")).ToList());
        if (table.Rows.Count > 0 || table.Headers.Count > 0) _data.Additional.Add(new AdditionalItem(Table: table));
    }

    private void AddTableToSignature(RawTable table)
    {
        foreach (var row in table.Rows)
            foreach (var cell in row.Where(c => c.Text.Length > 0))
                foreach (var line in cell.Text.Split('\n'))
                    _data.Signature.Add(new TextLine(line, cell.Links.Where(l => line.Contains(l.Text)).ToList()));
    }

    // ------------------------------------------------------------------ helpers

    private static Field SplitLabelValue(string text)
    {
        int idx = text.IndexOf(':');
        if (idx > 0 && idx <= 45 && !Regex.IsMatch(text[..idx], @"\d{1,2}$")) // avoid splitting times like 14:25
            return new Field(text[..idx].Trim(), text[(idx + 1)..].Trim());
        return new Field("", text);
    }

    private static TotalCost BuildTotal(string label, string amountText, string raw)
    {
        var (amount, currency) = TextRules.SplitAmount(amountText);
        bool currencyFirst = currency.Length > 0 && amountText.TrimStart().StartsWith(currency.Split(' ')[0], StringComparison.Ordinal);
        return new TotalCost { Label = label.Trim().TrimEnd(':'), Amount = amount, Currency = currency, CurrencyFirst = currencyFirst, Raw = raw };
    }

    private void Finish()
    {
        FlushCostCaption();

        // A section heading whose section ended up empty is still legacy text: keep it.
        bool Empty(string key) => key switch
        {
            "services" => _data.Services.Count == 0,
            "passengers" => _data.Passengers.Count == 0,
            "notes" => _data.ClientNotes.Count == 0,
            "additional" => _data.Additional.Count == 0,
            _ => false,
        };
        foreach (var (key, label) in _data.SectionLabels.Where(kv => Empty(kv.Key)).ToList())
        {
            _data.Additional.Insert(0, new AdditionalItem(Text: label));
            _data.SectionLabels.Remove(key);
        }

        // Request type: the intro wording wins; otherwise the first intent found anywhere.
        var intentText = string.Join(" \n", new[] { _data.Title, _data.Greeting }.Concat(_data.IntentHints).Concat(_data.IntroLines).Concat(_data.AdditionalTexts));
        int q = FirstIndex(TextRules.QuoteIntent, intentText);
        int b = FirstIndex(TextRules.BookIntent, intentText);
        _data.RequestType = q < 0 && b < 0 ? InferFromStatuses() : q < 0 ? RequestType.Booking : b < 0 ? RequestType.Quote : q < b ? RequestType.Quote : RequestType.Booking;
    }

    private RequestType InferFromStatuses()
    {
        var statuses = _data.Services.Select(s => s.Status.ToLowerInvariant()).ToList();
        if (statuses.Count > 0 && statuses.All(s => s.StartsWith("quot"))) return RequestType.Quote;
        if (statuses.Any(s => s.StartsWith("book"))) return RequestType.Booking;
        return RequestType.Unknown;
    }

    private static int FirstIndex(Regex r, string text)
    {
        var m = r.Match(text);
        return m.Success ? m.Index : -1;
    }
}
