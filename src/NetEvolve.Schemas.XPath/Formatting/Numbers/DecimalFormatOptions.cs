namespace NetEvolve.Schemas.XPath.Formatting.Numbers;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Uris;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The option map of <c>fn:format-number</c> under XPath 4.0: the name of a decimal format and the properties that replace its ones.
/// The option parameter conventions apply.
/// </summary>
internal sealed class DecimalFormatOptions
{
    private readonly Dictionary<string, string> _properties = new(System.StringComparer.Ordinal);

    private DecimalFormatOptions() { }

    /// <summary>Gets the expanded name of the option <c>format-name</c>, <see langword="null"/> for the unnamed format.</summary>
    internal XPathQName? FormatName { get; private set; }

    /// <summary>Gets a value indicating whether the map replaces a property of the decimal format.</summary>
    internal bool HasProperties => _properties.Count > 0;

    /// <summary>Reads the option map.</summary>
    /// <param name="map">The map.</param>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option is unknown or has the wrong type (XPTY0004), or the format name is no name (FODF1290).</exception>
    internal static DecimalFormatOptions Read(XdmMap map, XPathEvaluationContext context)
    {
        var options = new DecimalFormatOptions();
        var entries = map.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            // A key that is an xs:QName in a namespace is an option of the implementation, which this one ignores.
            if (entries[i].Key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(entries[i].Key, out var key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            switch (key)
            {
                case "format-name":
                    options.FormatName = Name(entries[i].Value, context);
                    break;
                case "decimal-separator"
                or "grouping-separator"
                or "exponent-separator"
                or "infinity"
                or "minus-sign"
                or "NaN"
                or "percent"
                or "per-mille"
                or "zero-digit"
                or "digit"
                or "pattern-separator":
                    options._properties[key] = Text(entries[i].Value, context);
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        return options;
    }

    /// <summary>Converts a value to one <c>xs:string</c> by the coercion rules.</summary>
    /// <param name="value">The value.</param>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The string.</returns>
    /// <exception cref="XPathException">The value is not one string (XPTY0004).</exception>
    internal static string Text(in XdmSequence value, XPathEvaluationContext context)
    {
        var converted = FunctionConversion.Convert(
            value,
            new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne),
            context.Annotations,
            context.Limits,
            context
        );
        _ = converted[0].TryGetString(out var text);
        return text!;
    }

    /// <summary>Creates a copy of a decimal format with the properties of the map; the format of the host does not change.</summary>
    /// <param name="format">The base format.</param>
    /// <returns>The copy.</returns>
    internal XPathDecimalFormat ApplyTo(XPathDecimalFormat format) =>
        new()
        {
            DecimalSeparator = Property("decimal-separator", format.DecimalSeparator),
            GroupingSeparator = Property("grouping-separator", format.GroupingSeparator),
            ExponentSeparator = Property("exponent-separator", format.ExponentSeparator),
            Infinity = Property("infinity", format.Infinity),
            MinusSign = Property("minus-sign", format.MinusSign),
            NaN = Property("NaN", format.NaN),
            Percent = Property("percent", format.Percent),
            PerMille = Property("per-mille", format.PerMille),
            ZeroDigit = Property("zero-digit", format.ZeroDigit),
            Digit = Property("digit", format.Digit),
            PatternSeparator = Property("pattern-separator", format.PatternSeparator),
        };

    private string Property(string key, string fallback) =>
        _properties.TryGetValue(key, out var value) ? value : fallback;

    // (xs:NCName | xs:QName)?: a string is a local name in no namespace.
    private static XPathQName? Name(in XdmSequence value, XPathEvaluationContext context)
    {
        if (value.IsEmpty)
        {
            return null;
        }

        if (value.Count == 1 && value[0].TryGetQName(out var qname))
        {
            return new XPathQName(qname!.Name.NamespaceName ?? string.Empty, qname.Name.LocalName);
        }

        var local = Text(value, context);
        return
            local.Length > 0
            && local.AsSpan().IndexOf(':') < 0
            && XmlCharClass.NameLength(local.AsSpan()) == local.Length
            ? new XPathQName(string.Empty, local)
            : throw FormatNumberErrors.InvalidProperty($"The format name '{local}' is not an NCName.");
    }
}
