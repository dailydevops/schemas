namespace NetEvolve.Schemas.Schematron.Xslt.Library.Formatting;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Xslt;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The decimal formats of a compiled schema by expanded name, merged and checked: the provider that a run puts into the decimal format
/// slot of the XPath host (<see cref="XPathHostSlots.DecimalFormats"/>), which <c>format-number</c> reads. The unnamed format has the
/// default name of <see cref="XPathQName"/>; a schema without a declaration of it has no entry, and the XPath package applies the
/// default format. Immutable and thread-safe as long as nobody changes the formats, which the function does not do: it copies them.
/// </summary>
internal sealed class XsltDecimalFormatTable : IXPathDecimalFormatProvider
{
    private readonly Dictionary<XPathQName, XPathDecimalFormat> _formats;
    private readonly XsltCallDepth? _scope;

    internal XsltDecimalFormatTable(Dictionary<XPathQName, XPathDecimalFormat> formats)
    {
        ArgumentNullException.ThrowIfNull(formats);

        _formats = formats;
    }

    private XsltDecimalFormatTable(Dictionary<XPathQName, XPathDecimalFormat> formats, XsltCallDepth scope)
        : this(formats) => _scope = scope;

    /// <summary>Gets the number of formats, the unnamed one included.</summary>
    internal int Count => _formats.Count;

    /// <summary>Gives a format name the name space of its package: the decimal formats of a package are private to it (#2344).</summary>
    /// <param name="owner">The package, empty for the stylesheet.</param>
    /// <param name="name">The expanded name, <see langword="default"/> for the unnamed format.</param>
    /// <returns>The name under the owner.</returns>
    internal static XPathQName OwnerName(string owner, XPathQName name) =>
        owner.Length == 0
            ? name
            : new XPathQName(
                owner + "\u0001" + name.NamespaceName,
                name.LocalName.Length == 0 ? "\u0001" : name.LocalName
            );

    /// <summary>Creates a view that looks a name up in the package whose component runs now.</summary>
    /// <param name="scope">The counter that holds that package.</param>
    /// <returns>The view over the same formats.</returns>
    internal XsltDecimalFormatTable ScopedBy(XsltCallDepth scope) => new(_formats, scope);

    /// <inheritdoc />
    public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format) =>
        _formats.TryGetValue(OwnerName(_scope?.Owner ?? string.Empty, name), out format);
}
