namespace SupplierEmail.Rendering;

/// <summary>
/// Design tokens and inline style strings copied verbatim from supplier-email-template.html
/// (plus the errata notice and signature styles used by the approved sample outputs).
/// Keeping them in one place guarantees every generated row matches the template.
/// </summary>
public static class TemplateStyles
{
    public const string Mono = "font-family:'SFMono-Regular',Consolas,Menlo,'Courier New',monospace;";
    public const string Sans = "font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;";

    public const string HeadStyleBlock = """
<style type="text/css">
  /* Client resets */
  html, body { margin:0 !important; padding:0 !important; height:100% !important; width:100% !important; }
  * { -ms-text-size-adjust:100%; -webkit-text-size-adjust:100%; }
  table, td { mso-table-lspace:0pt !important; mso-table-rspace:0pt !important; border-collapse:collapse !important; }
  img { -ms-interpolation-mode:bicubic; border:0; height:auto; line-height:100%; outline:none; text-decoration:none; }
  a { text-decoration:none; }

  @media only screen and (max-width:560px) {
    .container { width:100% !important; }
    .px { padding-left:20px !important; padding-right:20px !important; }
    .stack { display:block !important; width:100% !important; }
    .stack-pad { padding-left:0 !important; padding-top:14px !important; }
    .title { font-size:22px !important; line-height:28px !important; }
    .total-amount { font-size:24px !important; }
  }
</style>
""";

    public const string Body = "margin:0; padding:0; background-color:#efeae1;";
    public const string Preheader = "display:none; font-size:1px; line-height:1px; max-height:0; max-width:0; opacity:0; overflow:hidden; mso-hide:all;";
    public const string Container = "width:600px; max-width:600px; background-color:#faf7f0; border:1px solid #e2dcce; border-radius:14px; overflow:hidden;";

    public const string Eyebrow = Mono + " font-size:11px; letter-spacing:2px; color:#8a8172; text-transform:uppercase;";
    public const string StatusPill = "display:inline-block; background-color:#f2e297; color:#3d3826; " + Mono + " font-size:11px; letter-spacing:1.5px; text-transform:uppercase; padding:5px 12px; border-radius:999px;";
    public const string Title = "padding-top:18px; " + Sans + " font-size:26px; line-height:32px; font-weight:600; letter-spacing:-0.3px; color:#1a1813;";
    public const string MetaLine = "padding-top:10px; " + Mono + " font-size:12px; letter-spacing:1px; color:#8a8172; text-transform:uppercase;";
    public const string Intro = "padding:22px 32px 0 32px; " + Sans + " font-size:15px; line-height:24px; color:#3a362e;";
    public const string SectionLabel = Mono + " font-size:11px; letter-spacing:2px; color:#8a8172; text-transform:uppercase; padding-bottom:12px;";

    // Service rows
    public const string DayName = Mono + " font-size:10px; letter-spacing:1.5px; color:#8a8172; text-transform:uppercase; padding-bottom:3px;";
    public const string DayDate = Mono + " font-size:16px; font-weight:700; color:#1a1813; letter-spacing:0.5px;";
    public const string DayYear = Mono + " font-size:11px; color:#8a8172; letter-spacing:1px; padding-top:3px;";
    public const string ServiceTitle = Sans + " font-size:15px; font-weight:600; color:#1a1813; line-height:22px;";
    public const string ServicePill = "display:inline-block; border:1px solid #c9c0ac; color:#6d6553; " + Mono + " font-size:10px; letter-spacing:1.5px; text-transform:uppercase; padding:4px 10px; border-radius:999px;";
    public const string ServiceMeta = Sans + " font-size:13px; line-height:20px; color:#6d6553; padding-top:4px;";
    public const string ServiceDescription = Sans + " font-size:13px; line-height:21px; color:#3a362e; padding-top:10px;";
    public const string NoticeBox = "margin-top:12px; background-color:#f7edd2; border-radius:8px; padding:12px 14px;";
    public const string NoticeTitle = Mono + " font-size:10px; letter-spacing:1.5px; color:#7a5c00; text-transform:uppercase; padding-bottom:5px;";
    public const string NoticeText = Sans + " font-size:12px; line-height:18px; color:#5c5320;";

    // Header/value distinction inside compact meta lines
    public const string InlineLabel = Mono + " font-size:10px; letter-spacing:1px; text-transform:uppercase; color:#a39a86;";
    public const string EmptyValue = "color:#b3a98f;";

    // Tables (passengers, notes, extra tables)
    public const string TableHead = "border-top:1px solid #e2dcce; border-bottom:1px solid #e2dcce; padding:9px 0; " + Mono + " font-size:10px; letter-spacing:1.5px; text-transform:uppercase; color:#8a8172;";
    public const string PaxCell = "border-bottom:1px solid #ece6d9; padding:11px 0; " + Sans + " font-size:14px; color:#6d6553;";
    public const string PaxName = "border-bottom:1px solid #ece6d9; padding:11px 0; " + Sans + " font-size:14px; font-weight:500; color:#1a1813;";
    public const string PaxSubSpacer = "border-bottom:1px solid #ece6d9; padding:0;";
    public const string PaxSub = "border-bottom:1px solid #ece6d9; padding:0 0 10px 0; " + Sans + " font-size:12px; line-height:18px; color:#8a8172;";
    public const string NotProvided = "color:#b3a98f;";
    public const string SmallCell = "border-bottom:1px solid #ece6d9; padding:8px 8px 8px 0; " + Sans + " font-size:12px; line-height:18px; color:#3a362e; vertical-align:top;";
    public const string SmallHead = "border-top:1px solid #e2dcce; border-bottom:1px solid #e2dcce; padding:8px 8px 8px 0; " + Mono + " font-size:10px; letter-spacing:1px; text-transform:uppercase; color:#8a8172; vertical-align:bottom;";

    public const string NoteWhoFirst = "border-top:1px solid #e2dcce; padding:11px 0; " + Sans + " font-size:14px; color:#1a1813; vertical-align:top;";
    public const string NoteWho = "border-top:1px solid #ece6d9; padding:11px 0; " + Sans + " font-size:14px; color:#1a1813; vertical-align:top;";
    public const string NoteTextFirst = "border-top:1px solid #e2dcce; padding:11px 0; " + Sans + " font-size:14px; line-height:21px; color:#3a362e; vertical-align:top;";
    public const string NoteText = "border-top:1px solid #ece6d9; padding:11px 0; " + Sans + " font-size:14px; line-height:21px; color:#3a362e; vertical-align:top;";
    public const string NoteEmpty = "color:#8a8172;";

    // Total band
    public const string TotalBand = "background-color:#f2e297; border-radius:10px;";
    public const string TotalLabel = "padding:18px 22px; " + Mono + " font-size:11px; letter-spacing:2px; text-transform:uppercase; color:#3d3826;";
    public const string TotalAmount = Sans + " font-size:28px; font-weight:700; letter-spacing:-0.5px; color:#1a1813;";
    public const string TotalCurrency = Mono + " font-size:12px; letter-spacing:1px; color:#3d3826;";

    // Additional info
    public const string AdditionalBody = Sans + " font-size:14px; line-height:22px; color:#3a362e; border-top:1px solid #e2dcce; padding-top:14px;";

    // CTA
    public const string CtaCell = "background-color:#1a1813; border-radius:8px;";
    public const string CtaLink = "display:inline-block; padding:14px 34px; " + Sans + " font-size:14px; font-weight:600; letter-spacing:0.2px; color:#faf7f0;";
    public const string CtaHint = "padding-top:14px; " + Sans + " font-size:12px; color:#8a8172;";

    // Signature
    public const string SigName = Sans + " font-size:14px; font-weight:600; color:#1a1813;";
    public const string SigRole = Sans + " font-size:12px; color:#8a8172; padding-top:2px;";
    public const string SigLine = Sans + " font-size:12px; line-height:19px; color:#6d6553; padding-top:4px;";
    public const string SigSignOff = Sans + " font-size:14px; color:#3a362e; padding-bottom:8px;";
    public const string SigLink = "color:#3a362e; text-decoration:underline;";

    // Footer
    public const string Footer = "border-top:1px solid #e2dcce; padding-top:18px; " + Mono + " font-size:10px; letter-spacing:1.5px; text-transform:uppercase; color:#a39a86; text-align:center;";

    public const string Dot = "&nbsp;&nbsp;·&nbsp;&nbsp;";
}
