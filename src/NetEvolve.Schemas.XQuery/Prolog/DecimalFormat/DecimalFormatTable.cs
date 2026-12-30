namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Text.Unicode;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Formatting.Numbers;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Namespaces;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The decimal formats a module declares (XQuery 3.0, "Decimal Format Declaration"), keyed by expanded name, the unnamed format by
/// <see langword="default"/> of <see cref="XPathQName"/>. It is the <see cref="IXPathDecimalFormatProvider"/> that <c>fn:format-number</c> asks.
/// </summary>
internal sealed class DecimalFormatTable : IXPathDecimalFormatProvider
{
    private const int DigitFamilySize = 10;

    private readonly Dictionary<XPathQName, XPathDecimalFormat> _formats;

    private DecimalFormatTable(
        Dictionary<XPathQName, XPathDecimalFormat> formats,
        DecimalFormatTable? origin,
        IXPathDecimalFormatProvider? fallback
    )
    {
        _formats = formats;
        Origin = origin ?? this;
        Fallback = fallback;
    }

    /// <summary>Gets the table of a module that this one was made from: the table itself unless it came from <see cref="WithFallback"/>.</summary>
    public DecimalFormatTable Origin { get; }

    /// <summary>Gets the provider that answers a name this table does not know, <see langword="null"/> for none.</summary>
    public IXPathDecimalFormatProvider? Fallback { get; }

    /// <summary>Checks the decimal format declarations of a prolog and collects them.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="builder">The static context that holds the namespace bindings of the prolog.</param>
    /// <returns>The table, <see langword="null"/> when the prolog declares no decimal format.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">A declaration is not valid (XPST0081, XQST0097, XQST0098, XQST0111, XQST0114).</exception>
    public static DecimalFormatTable? Create(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext.Builder builder
    )
    {
        Dictionary<XPathQName, XPathDecimalFormat>? formats = null;
        foreach (var declaration in prolog)
        {
            if (declaration is not DecimalFormatDeclaration format)
            {
                continue;
            }

            formats ??= [];
            var name = ResolveName(format, builder);
            var properties = Check(format);
            if (formats.ContainsKey(name))
            {
                throw Failure(
                    DecimalFormatErrorCodes.DuplicateFormat,
                    format.IsDefault
                        ? "The default decimal format is declared twice."
                        : $"The decimal format '{format.Prefix}{(format.Prefix.Length == 0 ? string.Empty : ":")}{format.LocalName}' is declared twice.",
                    format.Location.Offset,
                    format.Location.Length
                );
            }

            formats[name] = properties;
        }

        return formats is null ? null : new DecimalFormatTable(formats, null, null);
    }

    /// <summary>Gives the functions and variables of a module the formats of that module, so that they run with them wherever they are called from.</summary>
    /// <param name="table">The formats of the module, <see langword="null"/> when it declares none.</param>
    /// <param name="variables">The global variables of the module.</param>
    /// <param name="functions">The functions of the module, <see langword="null"/> when it declares none.</param>
    public static void Assign(
        DecimalFormatTable? table,
        IReadOnlyList<GlobalVariable> variables,
        UserFunctions? functions
    )
    {
        if (table is null)
        {
            return;
        }

        foreach (var variable in variables)
        {
            variable.Formats = table;
        }

        if (functions is null)
        {
            return;
        }

        foreach (var function in functions.Functions)
        {
            function.Body.Formats = table;
        }
    }

    /// <summary>Creates a table that answers a name it does not know from another provider.</summary>
    /// <param name="fallback">The other provider, <see langword="null"/> for none.</param>
    /// <returns>The table.</returns>
    public DecimalFormatTable WithFallback(IXPathDecimalFormatProvider? fallback) => new(_formats, Origin, fallback);

    /// <inheritdoc/>
    public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
    {
        if (_formats.TryGetValue(name, out format))
        {
            return true;
        }

        if (Fallback is not null)
        {
            return Fallback.TryGetDecimalFormat(name, out format);
        }

        format = null;
        return false;
    }

    // An unprefixed name is in no namespace: the default element namespace does not apply to it.
    private static XPathQName ResolveName(DecimalFormatDeclaration format, XPathStaticContext.Builder builder)
    {
        if (format.IsDefault)
        {
            return default;
        }

        if (format.NamespaceName is { } explicitName)
        {
            return new XPathQName(explicitName, format.LocalName);
        }

        if (format.Prefix.Length == 0)
        {
            return new XPathQName(string.Empty, format.LocalName);
        }

        return builder.Namespaces.TryGetValue(format.Prefix, out var namespaceName)
            ? new XPathQName(namespaceName, format.LocalName)
            : throw Failure(
                PrologErrorCodes.UnboundPrefix,
                $"The prefix '{format.Prefix}' of the decimal format name is not declared.",
                format.NameSpan.Offset,
                format.NameSpan.Length
            );
    }

    // The checks of one declaration, in the order of the specification: a property given twice, a value that is not valid, then the characters that must differ.
    private static XPathDecimalFormat Check(DecimalFormatDeclaration declaration)
    {
        var result = new XPathDecimalFormat();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in declaration.Properties)
        {
            if (!seen.Add(property.Name))
            {
                throw Failure(
                    DecimalFormatErrorCodes.DuplicateProperty,
                    $"The property '{property.Name}' is specified twice.",
                    property.Span.Offset,
                    property.Span.Length
                );
            }
        }

        foreach (var property in declaration.Properties)
        {
            Apply(result, property, declaration.AllowsRenditions);
        }

        CheckDistinct(result, declaration);
        return result;
    }

    private static void Apply(XPathDecimalFormat format, DecimalFormatProperty property, bool allowsRenditions)
    {
        var value = property.Value;
        if (!IsValidValue(property.Name, value, allowsRenditions))
        {
            throw Failure(
                DecimalFormatErrorCodes.InvalidValue,
                allowsRenditions
                    ? $"The value of '{property.Name}' is not valid."
                    : $"The value of '{property.Name}' is not a single character.",
                property.Span.Offset,
                property.Span.Length
            );
        }

        switch (property.Name)
        {
            case "decimal-separator":
                format.DecimalSeparator = value;
                break;
            case "grouping-separator":
                format.GroupingSeparator = value;
                break;
            case "infinity":
                format.Infinity = value;
                break;
            case "minus-sign":
                format.MinusSign = value;
                break;
            case "NaN":
                format.NaN = value;
                break;
            case "percent":
                format.Percent = value;
                break;
            case "per-mille":
                format.PerMille = value;
                break;
            case "zero-digit":
                if (!IsZeroDigit(char.ConvertToUtf32(value, 0)))
                {
                    throw Failure(
                        DecimalFormatErrorCodes.InvalidValue,
                        "The value of 'zero-digit' is not a Unicode digit with the value zero.",
                        property.Span.Offset,
                        property.Span.Length
                    );
                }

                format.ZeroDigit = value;
                break;
            case "exponent-separator":
                format.ExponentSeparator = value;
                break;
            case "digit":
                format.Digit = value;
                break;
            default:
                format.PatternSeparator = value;
                break;
        }
    }

    // The first digit of a family of ten Unicode digits, by the pinned Unicode tables only (never the digit value that the running .NET knows), like the
    // decimal format that fn:format-number builds, so the check gives the same result on every target framework.
    private static bool IsZeroDigit(int candidate) =>
        UnicodeTables.GetCategory(candidate) == UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate - 1) != UnicodeGeneralCategory.Nd
        && UnicodeTables.GetCategory(candidate + DigitFamilySize - 1) == UnicodeGeneralCategory.Nd;

    // XQuery 4.0: the separators, percent and per-mille may be "marker:rendition", and the minus sign any string that is not empty.
    private static bool IsValidValue(string name, string value, bool allowsRenditions) =>
        name switch
        {
            "infinity" or "NaN" => true,
            "minus-sign" when allowsRenditions => value.Length > 0,
            "zero-digit" or "digit" or "pattern-separator" => IsSingleCharacter(value),
            _ when allowsRenditions => DecimalFormatModel.IsMarkerForm(value),
            _ => IsSingleCharacter(value),
        };

    // One Unicode code point: a single UTF-16 code unit that is no surrogate, or a surrogate pair.
    private static bool IsSingleCharacter(string value) =>
        value.Length == 1
            ? !char.IsSurrogate(value[0])
            : value.Length == 2 && char.IsHighSurrogate(value[0]) && char.IsLowSurrogate(value[1]);

    // The decimal separator, grouping separator, percent, per-mille, digit, pattern separator (and, from XQuery 3.1, the exponent separator) differ from each other and from every character of the
    // digit family of the zero digit. The minus sign is free. Unspecified properties count with their defaults.
    private static void CheckDistinct(XPathDecimalFormat format, DecimalFormatDeclaration declaration)
    {
        var zero = char.ConvertToUtf32(format.ZeroDigit, 0);
        var names = new List<string>
        {
            "decimal-separator",
            "grouping-separator",
            "percent",
            "per-mille",
            "digit",
            "pattern-separator",
        };
        var codePoints = new List<int>
        {
            char.ConvertToUtf32(format.DecimalSeparator, 0),
            char.ConvertToUtf32(format.GroupingSeparator, 0),
            char.ConvertToUtf32(format.Percent, 0),
            char.ConvertToUtf32(format.PerMille, 0),
            char.ConvertToUtf32(format.Digit, 0),
            char.ConvertToUtf32(format.PatternSeparator, 0),
        };
        if (declaration.HasExponentSeparator)
        {
            names.Add("exponent-separator");
            codePoints.Add(char.ConvertToUtf32(format.ExponentSeparator, 0));
        }

        for (var i = 0; i < codePoints.Count; i++)
        {
            if (codePoints[i] >= zero && codePoints[i] < zero + DigitFamilySize)
            {
                throw Distinct($"The value of '{names[i]}' is a digit of the family of 'zero-digit'.", declaration);
            }

            for (var j = i + 1; j < codePoints.Count; j++)
            {
                if (codePoints[i] == codePoints[j])
                {
                    throw Distinct(
                        $"The properties '{names[i]}' and '{names[j]}' have the same character.",
                        declaration
                    );
                }
            }
        }
    }

    private static NetEvolve.Schemas.XPath.Errors.XPathException Distinct(
        string message,
        DecimalFormatDeclaration declaration
    ) =>
        Failure(
            DecimalFormatErrorCodes.IndistinctCharacters,
            message,
            declaration.Location.Offset,
            declaration.Location.Length
        );

    private static NetEvolve.Schemas.XPath.Errors.XPathException Failure(
        string code,
        string message,
        int offset,
        int length
    ) => XQueryErrors.CreateException(code, message, offset, length);
}
