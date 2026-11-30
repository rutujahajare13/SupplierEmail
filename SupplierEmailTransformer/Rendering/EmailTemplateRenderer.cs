using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SupplierEmail.Extraction;
using SupplierEmail.Models;
using S = SupplierEmail.Rendering.TemplateStyles;

namespace SupplierEmail.Rendering;

/// <summary>
/// Renders a <see cref="BookingData"/> model into the supplier-email-template.html design.
/// Every section of the template is reproduced with its exact inline styles; repeating
/// structures (services, passengers, notes) are emitted once per record with no limit.
/// </summary>
public sealed class EmailTemplateRenderer
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly StringBuilder _sb = new();

    public static string Render(BookingData data) => new EmailTemplateRenderer().Build(data);

    private string Build(BookingData d)
    {
        var labels = RequestLabels.For(d.RequestType);

        _sb.Append("<!DOCTYPE html>\n");
        _sb.Append("<html lang=\"en\" xmlns=\"http://www.w3.org/1999/xhtml\">\n<head>\n");
        _sb.Append("<meta charset=\"utf-8\" />\n");
        _sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />\n");
        _sb.Append("<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\" />\n");
        // 506728 style: "Booking Request 506728 — India itinerary — Mumbai to Delhi".
        var pageTitle = labels.Eyebrow + (d.BookingReference.Length > 0 ? " " + d.BookingReference : "");
        var shownTitle = CleanTitle(d.Title, d.BookingReference);
        if (shownTitle.Length > 0) pageTitle += " — " + shownTitle;
        _sb.Append("<title>").Append(E(pageTitle)).Append("</title>\n");
        _sb.Append(S.HeadStyleBlock).Append("\n</head>\n\n");
        _sb.Append("<body style=\"").Append(S.Body).Append("\">\n");
        _sb.Append("<!-- Preheader (hidden preview text) -->\n");
        _sb.Append("<div style=\"").Append(S.Preheader).Append("\">\n  ").Append(E(Preheader(d, labels))).Append("\n</div>\n\n");

        _sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"background-color:#efeae1;\">\n<tr>\n<td align=\"center\" style=\"padding:32px 12px 48px 12px;\">\n\n");
        _sb.Append("  <!-- ============ MAIN CONTAINER ============ -->\n");
        _sb.Append("  <table role=\"presentation\" class=\"container\" width=\"600\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"").Append(S.Container).Append("\">\n\n");

        Header(d, labels);
        Intro(d);
        Itinerary(d, labels);
        Passengers(d);
        ClientNotes(d);
        Total(d);
        Additional(d);
        Signature(d);

        // Bottom spacing so the last section does not touch the edge of the card.
        _sb.Append("    <tr>\n      <td style=\"height:36px; font-size:0; line-height:0;\">&nbsp;</td>\n    </tr>\n\n");
        _sb.Append("  </table>\n  <!-- ============ /MAIN CONTAINER ============ -->\n\n</td>\n</tr>\n</table>\n</body>\n</html>");
        return _sb.ToString();
    }

    // ------------------------------------------------------------------ sections

    private void Header(BookingData d, RequestLabels labels)
    {
        var eyebrow = E(labels.Eyebrow) + (d.BookingReference.Length > 0 ? S.Dot + E(d.BookingReference) : "");
        _sb.Append("    <!-- HEADER -->\n    <tr>\n      <td class=\"px\" style=\"padding:28px 32px 0 32px;\">\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n          <tr>\n");
        _sb.Append("            <td class=\"stack\" align=\"left\" valign=\"middle\" style=\"").Append(S.Eyebrow).Append("\">\n              ").Append(eyebrow).Append("\n            </td>\n");
        _sb.Append("            <td class=\"stack stack-pad\" align=\"right\" valign=\"middle\">\n              <!-- Status pill -->\n");
        _sb.Append("              <span style=\"").Append(S.StatusPill).Append("\">\n                ").Append(E(labels.Pill).Replace(" ", "&nbsp;")).Append("\n              </span>\n");
        _sb.Append("            </td>\n          </tr>\n        </table>\n\n");

        var title = CleanTitle(d.Title, d.BookingReference);
        if (title.Length == 0) title = labels.Eyebrow + (d.BookingReference.Length > 0 ? " " + d.BookingReference : "");
        _sb.Append("        <div class=\"title\" style=\"").Append(S.Title).Append("\">\n          ").Append(E(title)).Append("\n        </div>\n\n");

        var meta = MetaParts(d);
        if (meta.Count > 0)
            _sb.Append("        <div style=\"").Append(S.MetaLine).Append("\">\n          ").Append(string.Join(S.Dot, meta.Select(E))).Append("\n        </div>\n");
        _sb.Append("      </td>\n    </tr>\n\n");
    }

    private void Intro(BookingData d)
    {
        if (d.Greeting.Length == 0 && d.IntroLines.Count == 0) return;
        _sb.Append("    <!-- INTRO -->\n    <tr>\n      <td class=\"px\" style=\"").Append(S.Intro).Append("\">\n");
        var parts = new List<string>();
        if (d.Greeting.Length > 0) parts.Add(E(d.Greeting));
        if (d.IntroLines.Count > 0) parts.Add(string.Join("<br />\n        ", d.IntroLines.Select(E)));
        _sb.Append("        ").Append(string.Join("<br /><br />\n        ", parts)).Append("\n      </td>\n    </tr>\n\n");
    }

    private void Itinerary(BookingData d, RequestLabels labels)
    {
        if (d.Services.Count == 0) return;
        _sb.Append("    <!-- ITINERARY -->\n    <tr>\n      <td class=\"px\" style=\"padding:30px 32px 0 32px;\">\n");
        SectionLabel(d, "services", "Itinerary — details of services");

        for (int i = 0; i < d.Services.Count; i++)
            ServiceRow(d.Services[i], i + 1, labels);

        // Closing hairline after the last service (as in the approved 506728 format).
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr><td style=\"border-top:1px solid #e2dcce; font-size:0; line-height:0;\">&nbsp;</td></tr></table>\n");
        _sb.Append("      </td>\n    </tr>\n\n");
    }

    private void ServiceRow(ServiceItem s, int n, RequestLabels labels)
    {
        _sb.Append("\n        <!-- ===== SERVICE ROW ").Append(n).Append(" : START — to add a service, copy this whole block ===== -->\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"border-top:1px solid #e2dcce;\">\n          <tr>\n");

        // Date column: weekday (computed) / day + month / year — original characters are kept.
        var (weekday, main, year) = DateParts(s);
        _sb.Append("            <td class=\"stack\" width=\"86\" valign=\"top\" style=\"padding:18px 0;\">\n");
        if (weekday.Length > 0) _sb.Append("              <div style=\"").Append(S.DayName).Append("\">").Append(E(weekday)).Append("</div>\n");
        var mainStyle = main.Length > 7 ? S.DayDate.Replace("font-size:16px", "font-size:13px") : S.DayDate;
        _sb.Append("              <div style=\"").Append(mainStyle).Append("\">").Append(main.Length > 0 ? E(main) : "—").Append("</div>\n");
        if (year.Length > 0) _sb.Append("              <div style=\"").Append(S.DayYear).Append("\">").Append(E(year)).Append("</div>\n");
        _sb.Append("            </td>\n");

        _sb.Append("            <td class=\"stack stack-pad\" valign=\"top\" style=\"padding:18px 0 18px 16px;\">\n");
        _sb.Append("              <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n                <tr>\n");
        _sb.Append("                  <td class=\"stack\" valign=\"top\" style=\"").Append(S.ServiceTitle).Append("\">")
           .Append(s.Title.Length > 0 ? E(s.Title) : "—").Append("</td>\n");
        var pill = s.Status.Length > 0 ? s.Status : labels.DefaultServicePill;
        if (pill.Length > 0)
        {
            _sb.Append("                  <td class=\"stack stack-pad\" align=\"right\" valign=\"top\" width=\"").Append(pill.Length > 6 ? 110 : 70).Append("\">")
               .Append("<span style=\"").Append(S.ServicePill).Append("\">").Append(E(pill)).Append("</span></td>\n");
        }
        _sb.Append("                </tr>\n              </table>\n");

        // Meta line in the 506728 style: values only, empty values left out, a short
        // lower-case label only where a bare value would be ambiguous ("flight AI 2595", "units 1").
        var meta = s.Fields.Where(f => f.HasValue).Select(MetaValue).ToList();
        if (meta.Count > 0)
            _sb.Append("              <div style=\"").Append(S.ServiceMeta).Append("\">").Append(string.Join(S.Dot, meta)).Append("</div>\n");

        foreach (var desc in s.Descriptions)
            _sb.Append("              <div style=\"").Append(S.ServiceDescription).Append("\">").Append(E(desc)).Append("</div>\n");

        foreach (var notice in s.Notices) Notice(notice);

        _sb.Append("            </td>\n          </tr>\n        </table>\n");
        _sb.Append("        <!-- ===== SERVICE ROW ").Append(n).Append(" : END ===== -->\n");
    }

    private void Notice(List<string> lines)
    {
        if (lines.Count == 0) return;
        _sb.Append("              <div style=\"").Append(S.NoticeBox).Append("\">");
        var body = lines;
        if (lines.Count > 1 && lines[0].Length <= 80)
        {
            _sb.Append("<div style=\"").Append(S.NoticeTitle).Append("\">").Append(E(lines[0])).Append("</div>");
            body = lines.Skip(1).ToList();
        }
        _sb.Append("<div style=\"").Append(S.NoticeText).Append("\">").Append(string.Join("<br />", body.Select(E))).Append("</div>");
        _sb.Append("</div>\n");
    }

    private void Passengers(BookingData d)
    {
        if (d.Passengers.Count == 0) return;
        var h = d.Headers;
        bool hasTitle = h.PassengerTitle.Length > 0 || d.Passengers.Any(p => p.Title.Length > 0);
        bool hasKnown = h.PassengerKnownAs.Length > 0 || d.Passengers.Any(p => p.KnownAs.Length > 0);
        int cols = 1 + (hasTitle ? 1 : 0) + (hasKnown ? 1 : 0);

        _sb.Append("    <!-- PASSENGERS -->\n    <tr>\n      <td class=\"px\" style=\"padding:28px 32px 0 32px;\">\n");
        SectionLabel(d, "passengers", "Passengers");
        _sb.Append("        \n        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n          <tr>\n");
        if (hasTitle) _sb.Append("            <td style=\"").Append(S.TableHead).Append("\" width=\"50\">").Append(E(Or(h.PassengerTitle, "Title"))).Append("</td>\n");
        _sb.Append("            <td style=\"").Append(S.TableHead).Append("\">").Append(E(Or(h.PassengerName, "Name"))).Append("</td>\n");
        if (hasKnown) _sb.Append("            <td style=\"").Append(S.TableHead).Append("\" width=\"110\">").Append(E(Or(h.PassengerKnownAs, "Known as"))).Append("</td>\n");
        _sb.Append("          </tr>\n");

        for (int i = 0; i < d.Passengers.Count; i++)
        {
            var p = d.Passengers[i];
            var lines = PassengerDetailLines(p);
            // With a detail line below, the main row has no rule (506728); otherwise it closes with one.
            var rowStyle = lines.Count > 0 ? "padding:11px 0 4px 0; " : "border-bottom:1px solid #ece6d9; padding:11px 0; ";
            var cell = rowStyle + S.Sans + " font-size:14px; color:#6d6553; vertical-align:top;";
            var name = rowStyle + S.Sans + " font-size:14px; font-weight:500; color:#1a1813; vertical-align:top;";

            _sb.Append("          <tr>\n");
            if (hasTitle) _sb.Append("            <td style=\"").Append(cell).Append("\" width=\"50\">").Append(Or(E(p.Title), "—")).Append("</td>\n");
            _sb.Append("            <td style=\"").Append(name).Append("\">").Append(Or(E(p.Name), "—")).Append("</td>\n");
            if (hasKnown) _sb.Append("            <td style=\"").Append(cell).Append("\" width=\"110\">").Append(Or(E(p.KnownAs), "—")).Append("</td>\n");
            _sb.Append("          </tr>\n");

            if (lines.Count == 0) continue;
            _sb.Append("          <tr>\n");
            if (cols > 1) _sb.Append("            <td style=\"").Append(S.PaxSubSpacer).Append("\"></td>\n");
            _sb.Append("            <td").Append(cols > 2 ? " colspan=\"" + (cols - 1) + "\"" : "").Append(" style=\"").Append(S.PaxSub).Append("\">\n              ")
               .Append(string.Join("<br />", lines)).Append("\n            </td>\n          </tr>\n");
        }
        _sb.Append("        </table>\n      </td>\n    </tr>\n\n");
    }

    private void ClientNotes(BookingData d)
    {
        if (d.ClientNotes.Count == 0) return;
        _sb.Append("    <!-- CLIENT NOTES -->\n    <tr>\n      <td class=\"px\" style=\"padding:26px 32px 0 32px;\">\n");
        SectionLabel(d, "notes", "Client notes");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n");

        bool anyWho = d.ClientNotes.Any(n => n.Who.Length > 0);
        var hn = d.Headers.Notes;
        if (hn.Count > 0)
        {
            _sb.Append("          <tr>\n");
            if (anyWho) _sb.Append("            <td width=\"46%\" style=\"").Append(S.TableHead).Append("\">").Append(E(hn[0])).Append("</td>\n");
            _sb.Append("            <td").Append(anyWho ? "" : " colspan=\"2\"").Append(" style=\"").Append(S.TableHead).Append("\">")
               .Append(E(string.Join(" · ", hn.Skip(anyWho ? 1 : 0)))).Append("</td>\n          </tr>\n");
        }

        for (int i = 0; i < d.ClientNotes.Count; i++)
        {
            var n = d.ClientNotes[i];
            bool first = i == 0 && hn.Count == 0;
            bool lastRow = i == d.ClientNotes.Count - 1;
            var bottom = lastRow ? " border-bottom:1px solid #e2dcce;" : "";
            var whoStyle = (first ? S.NoteWhoFirst : S.NoteWho) + bottom;
            var textStyle = (first ? S.NoteTextFirst : S.NoteText) + bottom;

            string noteHtml;
            var filled = n.Fields.Where(f => f.HasValue).ToList();
            if (n.Fields.Count <= 1) noteHtml = filled.Count == 1 ? E(filled[0].Value) : "<span style=\"" + S.NoteEmpty + "\">—</span>";
            else noteHtml = string.Join("<br />", n.Fields.Select(LabelledValue));

            _sb.Append("          <tr>\n");
            if (n.Who.Length > 0 || anyWho)
            {
                _sb.Append("            <td style=\"").Append(whoStyle).Append("\" width=\"46%\">").Append(Or(E(n.Who), "—")).Append("</td>\n");
                _sb.Append("            <td style=\"").Append(textStyle).Append("\">").Append(noteHtml).Append("</td>\n");
            }
            else _sb.Append("            <td colspan=\"2\" style=\"").Append(textStyle).Append("\">").Append(noteHtml).Append("</td>\n");
            _sb.Append("          </tr>\n");
        }
        _sb.Append("        </table>\n      </td>\n    </tr>\n\n");
    }

    /// <summary>Cost grid in the total-band style: caption, then the Currency | Cost columns exactly as in the legacy table.</summary>
    private void CostTable(ExtraTable t)
    {
        const string head = S.Mono + " font-size:10px; letter-spacing:1.5px; text-transform:uppercase; color:#6d6553; padding:12px 0 4px 0;";
        const string cell = S.Sans + " font-size:15px; line-height:22px; color:#1a1813; padding:4px 0;";
        int width = Math.Max(t.Headers.Count, t.Rows.Count == 0 ? 0 : t.Rows.Max(r => r.Count));
        string Align(int c) => c < t.Headers.Count && t.Headers[c].Trim().Equals("Cost", StringComparison.OrdinalIgnoreCase) ? " align=\"right\"" : "";

        _sb.Append("    <!-- TOTAL -->\n    <tr>\n      <td class=\"px\" style=\"padding:28px 32px 0 32px;\">\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"").Append(S.TotalBand).Append("\">\n          <tr>\n");
        _sb.Append("            <td style=\"padding:18px 22px;\">\n");
        _sb.Append("              <div style=\"").Append(S.TotalLabel.Replace("padding:18px 22px; ", "")).Append("\">").Append(E(t.Caption)).Append("</div>\n");
        _sb.Append("              <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n");
        if (t.Headers.Count > 0)
        {
            _sb.Append("                <tr>\n");
            for (int c = 0; c < width; c++)
                _sb.Append("                  <td").Append(Align(c)).Append(" style=\"").Append(head).Append("\">").Append(E(c < t.Headers.Count ? t.Headers[c] : "")).Append("</td>\n");
            _sb.Append("                </tr>\n");
        }
        foreach (var row in t.Rows)
        {
            _sb.Append("                <tr>\n");
            for (int c = 0; c < width; c++)
            {
                var v = c < row.Count ? row[c] : "";
                var style = Align(c).Length > 0 ? cell + " font-weight:700;" : cell;
                _sb.Append("                  <td").Append(Align(c)).Append(" style=\"").Append(style).Append("\">")
                   .Append(v.Length > 0 ? E(v) : "<span style=\"" + S.EmptyValue + "\">—</span>").Append("</td>\n");
            }
            _sb.Append("                </tr>\n");
        }
        _sb.Append("              </table>\n            </td>\n          </tr>\n        </table>\n      </td>\n    </tr>\n\n");
    }

    private void Total(BookingData d)
    {
        foreach (var cost in d.CostTables) CostTable(cost);
        if (d.Total == null) return;
        var t = d.Total;
        _sb.Append("    <!-- TOTAL -->\n    <tr>\n      <td class=\"px\" style=\"padding:28px 32px 0 32px;\">\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"").Append(S.TotalBand).Append("\">\n          <tr>\n");
        _sb.Append("            <td class=\"stack\" style=\"").Append(S.TotalLabel).Append("\">\n              ").Append(E(Or(t.Label, "Total"))).Append("\n            </td>\n");
        _sb.Append("            <td class=\"stack stack-pad\" align=\"right\" style=\"padding:18px 22px;\">\n");
        if (t.Amount.Length > 0)
        {
            // Currency is placed where the legacy text had it ("EUR 245.00" vs "245.00 EUR").
            if (t.Currency.Length > 0 && t.CurrencyFirst)
                _sb.Append("              <span style=\"").Append(S.TotalCurrency).Append("\">").Append(E(t.Currency)).Append("&nbsp;</span>\n");
            _sb.Append("              <span class=\"total-amount\" style=\"").Append(S.TotalAmount).Append("\">").Append(E(t.Amount)).Append("</span>\n");
            if (t.Currency.Length > 0 && !t.CurrencyFirst)
                _sb.Append("              <span style=\"").Append(S.TotalCurrency).Append("\">&nbsp;").Append(E(t.Currency)).Append("</span>\n");
        }
        else _sb.Append("              <span style=\"").Append(S.TotalCurrency).Append("\">—</span>\n");
        _sb.Append("            </td>\n          </tr>\n        </table>\n      </td>\n    </tr>\n\n");
    }

    private void Additional(BookingData d)
    {
        if (d.Additional.Count == 0) return;
        _sb.Append("    <!-- ---------- ADDITIONAL INFORMATION — optional free-text section ----------\n");
        _sb.Append("         Plain paragraphs on purpose: this is the safe place for users to add\n");
        _sb.Append("         \"Includes / Excludes\" or any extra text in an HTML editor. -->\n");
        _sb.Append("    <tr>\n      <td class=\"px\" style=\"padding:26px 32px 0 32px;\">\n");
        SectionLabel(d, "additional", "Additional information");
        _sb.Append("        <div style=\"").Append(S.AdditionalBody).Append("\">\n");

        for (int i = 0; i < d.Additional.Count; i++)
        {
            var item = d.Additional[i];
            var margin = i == d.Additional.Count - 1 ? "margin:0;" : "margin:0 0 10px 0;";
            if (item.Text != null)
                _sb.Append("          <p style=\"").Append(margin).Append("\">").Append(LineWithLinks(new TextLine(item.Text, item.Links ?? Array.Empty<LinkInfo>()))).Append("</p>\n");
            else if (item.Field != null)
                _sb.Append("          <p style=\"").Append(margin).Append("\">").Append(LabelledValue(item.Field)).Append("</p>\n");
            else if (item.Table != null)
                ExtraTableHtml(item.Table, margin);
        }
        _sb.Append("        </div>\n      </td>\n    </tr>\n\n");
    }

    private void ExtraTableHtml(ExtraTable t, string margin)
    {
        if (t.Caption.Length > 0)
            _sb.Append("          <p style=\"margin:0 0 6px 0; font-weight:600;\">").Append(E(t.Caption)).Append("</p>\n");
        int width = Math.Max(t.Headers.Count, t.Rows.Count == 0 ? 0 : t.Rows.Max(r => r.Count));
        _sb.Append("          <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"").Append(margin).Append("\">\n");
        if (t.Headers.Count > 0)
        {
            _sb.Append("            <tr>\n");
            for (int c = 0; c < width; c++)
                _sb.Append("              <td style=\"").Append(S.SmallHead).Append("\">").Append(E(c < t.Headers.Count ? t.Headers[c] : "")).Append("</td>\n");
            _sb.Append("            </tr>\n");
        }
        foreach (var row in t.Rows)
        {
            _sb.Append("            <tr>\n");
            for (int c = 0; c < width; c++)
            {
                var v = c < row.Count ? row[c] : "";
                _sb.Append("              <td style=\"").Append(S.SmallCell).Append("\">").Append(v.Length > 0 ? E(v) : "<span style=\"" + S.EmptyValue + "\">—</span>").Append("</td>\n");
            }
            _sb.Append("            </tr>\n");
        }
        _sb.Append("          </table>\n");
    }

    private void Cta(RequestLabels labels)
    {
        _sb.Append("    <!-- CTA -->\n    <tr>\n      <td class=\"px\" align=\"center\" style=\"padding:34px 32px 10px 32px;\">\n");
        _sb.Append("        <!-- [EDIT] replace href=\"#\" with your ").Append(labels.CtaLinkHint).Append(" link -->\n");
        _sb.Append("        <table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" align=\"center\">\n          <tr>\n");
        _sb.Append("            <td align=\"center\" style=\"").Append(S.CtaCell).Append("\">\n");
        _sb.Append("              <a href=\"#\" style=\"").Append(S.CtaLink).Append("\">\n                ").Append(E(labels.Cta)).Append("&nbsp;&nbsp;→\n              </a>\n");
        _sb.Append("            </td>\n          </tr>\n        </table>\n");
        _sb.Append("        <div style=\"").Append(S.CtaHint).Append("\">\n          or simply reply to this email\n        </div>\n      </td>\n    </tr>\n\n");
    }

    private void Signature(BookingData d)
    {
        if (d.Signature.Count == 0) return;
        _sb.Append("    <!-- SIGNATURE -->\n    <tr>\n      <td class=\"px\" style=\"padding:26px 32px 0 32px;\">\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n          <tr>\n            <td style=\"border-top:1px solid #e2dcce; padding-top:20px;\">\n");

        int i = 0;
        if (TextRules.SignOff.IsMatch(d.Signature[0].Text))
        {
            _sb.Append("              <div style=\"").Append(S.SigSignOff).Append("\">").Append(LineWithLinks(d.Signature[0])).Append("</div>\n");
            i = 1;
        }
        if (i < d.Signature.Count)
        {
            _sb.Append("              <div style=\"").Append(S.SigName).Append("\">").Append(LineWithLinks(d.Signature[i])).Append("</div>\n");
            i++;
        }
        if (i < d.Signature.Count && d.Signature[i].Text.Length <= 60 && d.Signature[i].Links.Count == 0 && !Phone.IsMatch(d.Signature[i].Text))
        {
            _sb.Append("              <div style=\"").Append(S.SigRole).Append("\">").Append(LineWithLinks(d.Signature[i])).Append("</div>\n");
            i++;
        }

        // 506728 layout: one compact line of phone numbers (+ booking link), then one line of
        // address / website / marketing links. Lines keep their original order within each group.
        var rest = d.Signature.Skip(i).ToList();
        var phoneLines = rest.Where(l => Phone.IsMatch(l.Text)).ToList();
        var otherLines = rest.Where(l => !Phone.IsMatch(l.Text)).ToList();
        if (phoneLines.Count > 0)
            _sb.Append("              <div style=\"").Append(S.Sans).Append(" font-size:12px; line-height:19px; color:#6d6553; padding-top:8px;\">\n                ")
               .Append(string.Join(S.Dot, phoneLines.Select(l => LineWithLinks(l, "color:#3a362e; text-decoration:underline;")))).Append("\n              </div>\n");
        if (otherLines.Count > 0)
            _sb.Append("              <div style=\"").Append(S.Sans).Append(" font-size:12px; line-height:19px; color:#8a8172; padding-top:6px;\">\n                ")
               .Append(string.Join(S.Dot, otherLines.Select(l => LineWithLinks(l, "color:#6d6553; text-decoration:underline;")))).Append("\n              </div>\n");

        _sb.Append("            </td>\n          </tr>\n        </table>\n      </td>\n    </tr>\n\n");
    }

    private void Footer(BookingData d)
    {
        var parts = new List<string> { "[Your Company]" };
        if (d.BookingReference.Length > 0) parts.Add("Booking ref. " + E(d.BookingReference));
        parts.Add("Sent via booking system");
        if (d.Signature.Count > 0)
        {
            // After a signature (which carries the rule), the footer is a plain line — as in 506728.
            _sb.Append("    <!-- FOOTER -->\n    <tr>\n      <td class=\"px\" style=\"padding:22px 32px 30px 32px;\">\n");
            _sb.Append("        <div style=\"").Append(S.Mono).Append(" font-size:10px; letter-spacing:1.5px; text-transform:uppercase; color:#a39a86; text-align:center;\">\n          ")
               .Append(string.Join(S.Dot, parts)).Append("\n        </div>\n      </td>\n    </tr>\n\n");
            return;
        }
        _sb.Append("    <!-- FOOTER -->\n    <tr>\n      <td class=\"px\" style=\"padding:26px 32px 30px 32px;\">\n");
        _sb.Append("        <table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">\n          <tr>\n");
        _sb.Append("            <td style=\"").Append(S.Footer).Append("\">\n              ").Append(string.Join(S.Dot, parts)).Append("\n            </td>\n");
        _sb.Append("          </tr>\n        </table>\n      </td>\n    </tr>\n\n");
    }

    // ------------------------------------------------------------------ helpers

    private void SectionLabel(BookingData d, string key, string fallback)
    {
        // Fixed section labels of the target format (the legacy heading wording is not booking data).
        var label = fallback;
        _sb.Append("        <div style=\"").Append(S.SectionLabel).Append("\">\n          ").Append(E(label)).Append("\n        </div>\n");
    }

    /// <summary>"LABEL value" with the label styled as a column header; empty values stay visible as "—".</summary>
    private static string LabelledValue(Field f)
    {
        var value = f.HasValue ? E(f.Value) : "<span style=\"" + S.EmptyValue + "\">—</span>";
        if (f.Label.Length == 0) return value;
        return "<span style=\"" + S.InlineLabel + "\">" + E(f.Label) + "</span>&nbsp;" + value;
    }

    private static readonly Regex Phone = new(@"\+?\d[\d ()\-]{7,}\d", RegexOptions.Compiled);

    private static readonly Regex NeedsLabel = new(
        @"\b(flight|ref|reference|code|dep|departure|arr|arrival|time|luggage|baggage|supplier|units?|qty|quantity|nights?|rooms?|adults?|child(ren)?|infants?|age)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// A service meta value as in 506728: the value alone ("Mumbai", "2 AD", "Breakfast"), or with a short
    /// lower-case label when the bare value would be ambiguous ("flight AI 2595", "dep 14:25", "units 1").
    /// </summary>
    private static string MetaValue(Field f)
    {
        var value = f.Value.Trim();
        var label = f.Label.Trim();
        if (label.Length == 0) return E(value);
        bool noLetters = !value.Any(char.IsLetter);
        bool alreadyNamed = value.Contains(label, StringComparison.OrdinalIgnoreCase)
                            || label.Split(' ', '/').Any(w => w.Length > 3 && value.Contains(w.TrimEnd('s'), StringComparison.OrdinalIgnoreCase));
        // Label only when the bare value would be meaningless: a number ("units 1", "luggage 0") or a
        // flight/reference code ("flight AI 2595"). Values that read on their own are shown alone.
        bool code = System.Text.RegularExpressions.Regex.IsMatch(value, @"^[A-Z0-9][A-Z0-9\- ]{1,12}$") && value.Any(char.IsDigit);
        if (alreadyNamed || !(noLetters || (code && NeedsLabel.IsMatch(label)))) return E(value);
        return E(LowerLabel(label)) + " " + E(value);
    }

    /// <summary>"Date of birth" → "date of birth", but acronyms such as "DOB" stay as written.</summary>
    private static string LowerLabel(string label) =>
        string.Join(" ", label.Split(' ').Select(w => w.Length > 1 && w.All(c => !char.IsLetter(c) || char.IsUpper(c)) ? w : w.ToLowerInvariant()));

    private static readonly Regex HealthLabel = new(@"allerg|medical|dietary|diet\b|health|mobility|remarks?|notes?|special",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Passenger sub-lines in the 506728 format:
    ///   "DOB 1 Jan 1971 · British · passport 999995384 · issued 21 Oct 2019 · expires 21 Oct 2029"
    ///   "Allergies &amp; medical conditions: none declared"   (each health/remark field on its own line)
    ///   "Not provided: weight · height · place of birth"
    /// </summary>
    private static List<string> PassengerDetailLines(Passenger p)
    {
        var facts = new List<string>();
        var health = new List<string>();
        foreach (var f in p.Details.Where(f => f.HasValue))
        {
            var label = f.Label.Trim();
            var value = E(f.Value.Trim());
            if (label.Length == 0) { facts.Add(value); continue; }
            var l = label.ToLowerInvariant();
            if (HealthLabel.IsMatch(l)) health.Add(E(label) + ": " + value);
            else if (Regex.IsMatch(l, @"nationality|citizenship")) facts.Add(value);
            else if (Regex.IsMatch(l, @"^(dob|d\.o\.b\.?|date of birth|birth ?date|born)$")) facts.Add((label == "DOB" ? "DOB" : E(label)) + " " + value);
            else if (Regex.IsMatch(l, @"issue")) facts.Add("issued " + value + LabelHint(label, "issue"));
            else if (Regex.IsMatch(l, @"expir|valid")) facts.Add("expires " + value + LabelHint(label, "expir"));
            else if (Regex.IsMatch(l, @"passport")) facts.Add(E(LowerLabel(label)) + " " + value);
            else facts.Add(E(label) + " " + value);
        }

        var lines = new List<string>();
        if (facts.Count > 0) lines.Add(string.Join(" · ", facts));
        lines.AddRange(health.Select(h => "<span style=\"color:#6d6553;\">" + h + "</span>"));
        var missing = p.Details.Where(f => !f.HasValue && f.Label.Length > 0).Select(f => E(LowerLabel(f.Label.Trim()))).ToList();
        if (missing.Count > 0) lines.Add("<span style=\"" + S.NotProvided + "\">Not provided: " + string.Join(" · ", missing) + "</span>");
        return lines;
    }

    /// <summary>Keeps the legacy label visible when it says more than the generic word (e.g. "Passport issue date").</summary>
    private static string LabelHint(string label, string stem) =>
        Regex.IsMatch(label, $@"^{stem}\w*(\s+date)?$", RegexOptions.IgnoreCase) ? "" : " (" + E(LowerLabel(label)) + ")";

    private static string LineWithLinks(TextLine line) => LineWithLinks(line, S.SigLink);

    private static string LineWithLinks(TextLine line, string linkStyle)
    {
        var sb = new StringBuilder();
        int pos = 0;
        foreach (var link in line.Links)
        {
            int idx = line.Text.IndexOf(link.Text, pos, StringComparison.Ordinal);
            if (idx < 0) continue;
            sb.Append(E(line.Text[pos..idx]));
            sb.Append("<a href=\"").Append(E(link.Href)).Append("\" style=\"").Append(linkStyle).Append("\">").Append(E(link.Text)).Append("</a>");
            pos = idx + link.Text.Length;
        }
        sb.Append(E(line.Text[pos..]));
        return sb.ToString();
    }

    private static readonly Regex DayMonthYear = new(
        @"^(?<wd>(mon|tue|tues|wed|thu|thur|thurs|fri|sat|sun)[a-z]*\.?,?\s+)?(?<dm>\d{1,2}(st|nd|rd|th)?\s+[A-Za-z]{3,9}\.?),?\s+(?<y>\d{4})(?<rest>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Splits the legacy date for the three-line date column without changing its characters.</summary>
    private static (string weekday, string main, string year) DateParts(ServiceItem s)
    {
        var raw = s.DateRaw.Trim();
        string computed = s.Date?.ToString("ddd", Inv) ?? "";
        var m = DayMonthYear.Match(raw);
        if (m.Success)
        {
            var wd = m.Groups["wd"].Value.Trim().TrimEnd(',');
            return (wd.Length > 0 ? wd : computed, m.Groups["dm"].Value, (m.Groups["y"].Value + m.Groups["rest"].Value).Trim());
        }
        // Numeric dates ("24/01/2027", "2027-01-24") are shown in the 506728 style: "24 Jan" / "2027".
        if (s.Date.HasValue) return (computed, s.Date.Value.ToString("dd MMM", Inv), s.Date.Value.ToString("yyyy", Inv));
        return (computed, raw, "");
    }

    private static List<string> MetaParts(BookingData d)
    {
        var parts = new List<string>();
        var dates = d.Services.Where(s => s.Date.HasValue).Select(s => s.Date!.Value.Date).ToList();
        if (dates.Count > 0)
        {
            var a = dates.Min();
            var b = dates.Max();
            parts.Add(a == b ? a.ToString("dd MMM yyyy", Inv)
                : a.Year == b.Year && a.Month == b.Month ? $"{a:dd}–{b.ToString("dd MMM yyyy", Inv)}"
                : a.Year == b.Year ? $"{a.ToString("dd MMM", Inv)} – {b.ToString("dd MMM yyyy", Inv)}"
                : $"{a.ToString("dd MMM yyyy", Inv)} – {b.ToString("dd MMM yyyy", Inv)}");
        }
        if (d.Passengers.Count > 0) parts.Add(PartySize(d));
        if (d.Services.Count > 0) parts.Add(d.Services.Count == 1 ? "1 service" : $"{d.Services.Count} services");
        return parts;
    }

    private static string Preheader(BookingData d, RequestLabels labels)
    {
        var parts = MetaParts(d);
        var text = labels.Eyebrow.ToLowerInvariant() is var e && e.Length > 0 ? char.ToUpper(e[0]) + e[1..] : "";
        var sb = new StringBuilder(text);
        // 506728 style: "Booking request — India itinerary, 24 Jan – 02 Feb 2027, 2 adults, 18 services, …".
        var shown = CleanTitle(d.Title, d.BookingReference);
        var lead = new List<string>();
        if (shown.Length > 0) lead.Add(Regex.Replace(shown, @"\s+—.*$", ""));
        lead.AddRange(parts);
        if (lead.Count > 0) sb.Append(" — ").Append(string.Join(", ", lead));
        int notices = d.Services.Sum(s => s.Notices.Count);
        if (notices > 0) sb.Append(", incl. ").Append(notices).Append(notices == 1 ? " supplier safety notice" : " supplier safety notices");
        sb.Append('.');
        if (d.Total != null && d.Total.Amount.Length > 0)
            sb.Append(" Total ").Append(d.Total.Currency.Length > 0 ? d.Total.Currency + " " : "").Append(d.Total.Amount).Append('.');
        return sb.ToString();
    }

    /// <summary>"2 adults" / "2 adults + 1 child" from the services' pax column (e.g. "2 AD", "2 AD 1 CH"), else "N passengers".</summary>
    private static string PartySize(BookingData d)
    {
        int adults = 0, children = 0;
        foreach (var f in d.Services.SelectMany(s => s.Fields))
        {
            var m = System.Text.RegularExpressions.Regex.Match(f.Value, @"^(\d+)\s*AD\b(?:\s*[+,]?\s*(\d+)\s*(CH|CHD)\b)?", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            adults = Math.Max(adults, int.Parse(m.Groups[1].Value, Inv));
            if (m.Groups[2].Success) children = Math.Max(children, int.Parse(m.Groups[2].Value, Inv));
        }
        if (adults == 0 || adults + children != d.Passengers.Count)
            return d.Passengers.Count == 1 ? "1 passenger" : $"{d.Passengers.Count} passengers";
        var text = adults == 1 ? "1 adult" : $"{adults} adults";
        if (children > 0) text += children == 1 ? " + 1 child" : $" + {children} children";
        return text;
    }

    /// <summary>Drops a leading "Booking Request 506900 —" from the legacy title: the eyebrow already shows it.</summary>
    private static string CleanTitle(string title, string reference)
    {
        var t = System.Text.RegularExpressions.Regex.Replace(title,
            @"^\s*(supplier\s+)?(booking|quote|quotation|reservation)(\s+request)?\s*(ref\.?|no\.?|#)?\s*" + (reference.Length > 0 ? "(" + System.Text.RegularExpressions.Regex.Escape(reference) + ")?" : "") + @"\s*[—–\-:]?\s*",
            "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        return t.Length >= 3 ? t : title;
    }

    private static string Or(string value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value;

    /// <summary>Minimal HTML encoding: keeps non-ASCII characters (ø, é, …) readable and unchanged.</summary>
    public static string E(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length + 16);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                default: sb.Append(ch); break;
            }
        }
        return sb.ToString();
    }
}

/// <summary>Header, pill and CTA wording per request type (from the transformation prompt).</summary>
public sealed record RequestLabels(string Eyebrow, string Pill, string DefaultServicePill, string Cta, string CtaLinkHint)
{
    public static RequestLabels For(RequestType type) => type switch
    {
        RequestType.Booking => new("Booking Request", "Please book", "Book", "Confirm the booking", "booking-confirmation"),
        RequestType.Quote => new("Quote Request", "Awaiting quote", "Quote", "Send your quote", "quote-submission"),
        _ => new("Supplier Request", "Please review", "", "Reply to this request", "response"),
    };
}
