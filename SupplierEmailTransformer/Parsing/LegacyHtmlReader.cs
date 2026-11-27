using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using SupplierEmail.Models;

namespace SupplierEmail.Parsing;

/// <summary>A unit of legacy content, in document order.</summary>
public abstract record ContentBlock;

/// <summary>A line of free text. IsHeading is true for h1–h6 or a line that is entirely bold.</summary>
public sealed record TextBlock(string Text, IReadOnlyList<LinkInfo> Links, bool IsHeading) : ContentBlock;

/// <summary>A table that carries data (it has no nested tables and at least one row with 2+ cells).</summary>
public sealed record TableBlock(RawTable Table) : ContentBlock;

public sealed class RawCell
{
    public string Text { get; init; } = "";
    public bool IsHeader { get; init; }
    public int ColSpan { get; init; } = 1;
    public IReadOnlyList<LinkInfo> Links { get; init; } = Array.Empty<LinkInfo>();
}

public sealed class RawTable
{
    public List<List<RawCell>> Rows { get; } = new();
    public string Caption { get; set; } = "";
}

/// <summary>
/// Reads any legacy HTML into a flat, ordered list of text lines and data tables.
/// It makes no assumption about the legacy layout: layout tables, divs, paragraphs
/// and font tags are all flattened, and only "data" tables are kept as tables.
/// </summary>
public static class LegacyHtmlReader
{
    private static readonly HashSet<string> SkippedTags = new(StringComparer.OrdinalIgnoreCase)
    { "script", "style", "head", "title", "meta", "link", "noscript", "template" };

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "tr", "td", "th", "li", "ul", "ol", "dl", "dt", "dd", "h1", "h2", "h3", "h4", "h5", "h6",
        "table", "tbody", "thead", "tfoot", "section", "article", "header", "footer", "blockquote",
        "center", "hr", "pre", "address", "caption", "body", "html", "form", "fieldset", "main", "nav"
    };

    private static readonly Regex Whitespace = new(@"[ \t\r\n\f\v ​]+", RegexOptions.Compiled);

    public static HtmlDocument Load(string html)
    {
        var doc = new HtmlDocument
        {
            OptionFixNestedTags = true,
            OptionAutoCloseOnEnd = true,
        };
        doc.LoadHtml(html);
        return doc;
    }

    /// <summary>The legacy &lt;title&gt;, if any.</summary>
    public static string ReadDocumentTitle(HtmlDocument doc)
    {
        var node = doc.DocumentNode.SelectSingleNode("//title");
        return node == null ? "" : Clean(node.InnerText);
    }

    public static List<ContentBlock> Read(HtmlDocument doc)
    {
        var root = doc.DocumentNode.SelectSingleNode("//body") ?? doc.DocumentNode;
        var walker = new Walker();
        walker.Walk(root);
        walker.Flush();
        return walker.Blocks;
    }

    /// <summary>Decodes entities and collapses whitespace (including &amp;nbsp;) to single spaces.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var decoded = HtmlEntity.DeEntitize(text);
        return Whitespace.Replace(decoded, " ").Trim();
    }

    /// <summary>A data table has no nested tables and at least one row with two or more cells.</summary>
    private static bool IsDataTable(HtmlNode table)
    {
        if (table.SelectSingleNode(".//table") != null) return false;
        var rows = table.SelectNodes(".//tr");
        if (rows == null) return false;
        return rows.Any(r => r.ChildNodes.Count(c => c.Name is "td" or "th") >= 2);
    }

    private static RawTable BuildTable(HtmlNode table)
    {
        var raw = new RawTable();
        var caption = table.SelectSingleNode("./caption");
        if (caption != null) raw.Caption = Clean(caption.InnerText);

        foreach (var tr in table.SelectNodes(".//tr") ?? Enumerable.Empty<HtmlNode>())
        {
            var row = new List<RawCell>();
            foreach (var cell in tr.ChildNodes.Where(c => c.Name is "td" or "th"))
            {
                var cellWalker = new Walker();
                cellWalker.Walk(cell);
                cellWalker.Flush();
                var lines = cellWalker.Blocks.OfType<TextBlock>().ToList();
                row.Add(new RawCell
                {
                    Text = string.Join("\n", lines.Select(l => l.Text)),
                    IsHeader = cell.Name == "th" || IsBold(cell),
                    ColSpan = Math.Max(1, cell.GetAttributeValue("colspan", 1)),
                    Links = lines.SelectMany(l => l.Links).ToList(),
                });
            }
            if (row.Count > 0) raw.Rows.Add(row);
        }
        return raw;
    }

    /// <summary>True when all visible text of the node sits inside bold markup.</summary>
    private static bool IsBold(HtmlNode node)
    {
        var all = Clean(node.InnerText);
        if (all.Length == 0) return false;
        var style = node.GetAttributeValue("style", "");
        if (Regex.IsMatch(style, @"font-weight\s*:\s*(bold|[6-9]00)", RegexOptions.IgnoreCase)) return true;
        var boldText = string.Concat(node.SelectNodes(".//b|.//strong")?.Select(b => Clean(b.InnerText)) ?? Array.Empty<string>());
        return boldText.Replace(" ", "").Length >= all.Replace(" ", "").Length;
    }

    private sealed class Walker
    {
        public List<ContentBlock> Blocks { get; } = new();
        private readonly StringBuilder _buffer = new();
        private readonly List<LinkInfo> _links = new();
        private bool _heading;

        public void Walk(HtmlNode node)
        {
            switch (node.NodeType)
            {
                case HtmlNodeType.Comment:
                    return;
                case HtmlNodeType.Text:
                    _buffer.Append(((HtmlTextNode)node).Text);
                    return;
                case HtmlNodeType.Document:
                    foreach (var child in node.ChildNodes) Walk(child);
                    return;
            }

            var name = node.Name;
            if (SkippedTags.Contains(name)) return;
            // Hidden elements (e.g. an email preheader) are not visible content.
            if (Regex.IsMatch(node.GetAttributeValue("style", ""), @"display\s*:\s*none", RegexOptions.IgnoreCase)) return;

            if (name == "table" && IsDataTable(node))
            {
                Flush();
                Blocks.Add(new TableBlock(BuildTable(node)));
                return;
            }

            if (name == "br") { Flush(); return; }

            if (name == "img")
            {
                // Images are not rendered (no external assets). Alt text that is real content is kept.
                var alt = Clean(node.GetAttributeValue("alt", ""));
                if (alt.Length > 0 && node.Ancestors("a").FirstOrDefault() == null) _buffer.Append(' ').Append(alt).Append(' ');
                return;
            }

            if (name == "a")
            {
                var href = HtmlEntity.DeEntitize(node.GetAttributeValue("href", "")).Trim();
                var text = Clean(node.InnerText);
                if (text.Length == 0)
                {
                    // Image-only link (e.g. signature banner): keep the destination as a text link.
                    var alt = Clean(node.SelectSingleNode(".//img")?.GetAttributeValue("alt", "") ?? "");
                    text = alt.Length > 0 ? alt : href;
                }
                if (text.Length == 0) return;
                _buffer.Append(' ').Append(text).Append(' ');
                if (href.Length > 0 && !href.StartsWith("#") && !href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
                    _links.Add(new LinkInfo(text, href));
                return;
            }

            bool isBlock = BlockTags.Contains(name);
            bool isHeading = name.Length == 2 && name[0] == 'h' && char.IsDigit(name[1]);
            if (isBlock) Flush();
            if (isHeading || (isBlock && name is "p" or "div" or "td" && IsBold(node) && !HasBlockChildren(node)))
                _heading = true;

            foreach (var child in node.ChildNodes) Walk(child);

            if (isBlock) Flush();
        }

        private static bool HasBlockChildren(HtmlNode node) =>
            node.Descendants().Any(d => d.NodeType == HtmlNodeType.Element && BlockTags.Contains(d.Name));

        public void Flush()
        {
            var text = Clean(_buffer.ToString());
            if (text.Length > 0)
                Blocks.Add(new TextBlock(text, _links.ToList(), _heading));
            _buffer.Clear();
            _links.Clear();
            _heading = false;
        }
    }
}
