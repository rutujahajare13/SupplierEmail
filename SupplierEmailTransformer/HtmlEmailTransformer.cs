using SupplierEmail.Extraction;
using SupplierEmail.Models;
using SupplierEmail.Parsing;
using SupplierEmail.Rendering;
using SupplierEmail.Validation;

namespace SupplierEmail;

public sealed class TransformResult
{
    public required string Html { get; init; }
    public BookingData? Data { get; init; }
    public ValidationResult? Validation { get; init; }

    /// <summary>True when the transformation failed and the original HTML was returned unchanged.</summary>
    public bool UsedFallback { get; init; }
    public Exception? Error { get; init; }
}

/// <summary>
/// Converts a legacy supplier booking email into the supplier-email-template.html design.
/// Pure C#: no external services, API keys or network access.
/// </summary>
public sealed class HtmlEmailTransformer
{
    /// <summary>
    /// Transforms legacy booking HTML and returns the complete new HTML document.
    /// If the transformation fails, the original HTML is returned so an email always goes out.
    /// </summary>
    public string TransformHtml(string legacyHtml) => Transform(legacyHtml).Html;

    /// <summary>Same as <see cref="TransformHtml"/>, with the extracted data and the validation report.</summary>
    public TransformResult Transform(string legacyHtml)
    {
        ArgumentNullException.ThrowIfNull(legacyHtml);
        if (string.IsNullOrWhiteSpace(legacyHtml))
            throw new ArgumentException("Legacy HTML content is empty.", nameof(legacyHtml));

        try
        {
            var doc = LegacyHtmlReader.Load(legacyHtml);
            var data = BookingExtractor.Extract(doc);
            var html = EmailTemplateRenderer.Render(data);
            var validation = OutputValidator.Validate(legacyHtml, html, data.AllLabels(), data.OmittedLabels().Concat(data.DerivedTexts));
            return new TransformResult { Html = html, Data = data, Validation = validation };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Fallback required by the transformation spec: never block the email.
            return new TransformResult { Html = legacyHtml, UsedFallback = true, Error = ex };
        }
    }
}
