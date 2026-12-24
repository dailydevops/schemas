namespace NetEvolve.Schemas.Schematron.Xslt.Library.Formatting;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Formatting.Numbers;

/// <summary>
/// <c>xsl:decimal-format</c> (XSLT 2.0 section 16.4.1): a top-level declaration with an optional <c>name</c> and the attributes that set
/// the characters and strings of a decimal format. The element is read here; the format is merged and checked by
/// <see cref="XsltDecimalFormatTableBuilder"/>, and the picture string is read by the picture engine of the XPath package, which this
/// folder does not repeat. Every problem is reported through the context and the compile continues after one; a failed compile returns
/// <see langword="false"/> with a default problem, which means that the problems are already reported.
/// </summary>
/// <remarks>
/// XSLT 4.0 (qtspecs issue 1048): under <c>xslt4</c> the decimal separator, grouping separator, exponent separator, percent sign, and
/// per-mille sign are a character or <c>m:r</c>, a one-character marker for the picture string and a rendition for the result, and the
/// minus sign is any string that is not empty. The XPath package reads the form at a call.
/// <br/>
/// Limitations: the XSLT 3.0 attribute <c>exponent-separator</c> is accepted under the
/// <c>xslt3</c> binding only, which evaluates <c>format-number</c> with the 3.1 picture rules that read it; every other binding reports it as
/// not supported.
/// </remarks>
internal sealed class XsltDecimalFormatInstruction : IXsltInstruction
{
    private const string InvalidValueConstraint = "XTSE0020";
    private const string UnboundPrefixConstraint = "XTSE0280";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "decimal-format");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var ok = TryReadName(context, out var name, out var written);
        var xslt3 = QueryBindingNames.IsXslt3OrLater(context.Binding?.Name);
        var xslt4 = string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal);
        ok &= xslt3 || TryRejectExponentSeparator(context);
        var values = new string?[XsltDecimalFormatDeclaration.Attributes.Count];
        for (var attribute = 0; attribute < values.Length; attribute++)
        {
            if (attribute == XsltDecimalFormatDeclaration.ExponentSeparatorAttribute && !xslt3)
            {
                continue;
            }

            ok &= TryReadAttribute(context, attribute, values, xslt4);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltDecimalFormatDeclaration(
            name,
            written,
            values,
            XsltElementResolver.LocationOf(context.Element, null)
        );
        return true;
    }

    // The name is optional: no name is the unnamed format, which the XPath package asks for with the default name.
    private static bool TryReadName(XsltCompileContext context, out XPathQName name, out string written)
    {
        name = default;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "name", out written))
        {
            return true;
        }

        if (!XsltElementReader.TryParseQName(written, out var prefix, out var local))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{written}' of the xsl:decimal-format element is not a QName.",
                element,
                InvalidValueConstraint
            );
            return false;
        }

        // An unprefixed format name is in no namespace, as the name of a variable is.
        var namespaceName = string.Empty;
        if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{written}' of the decimal format uses the prefix '{prefix}', which is not bound to a namespace.",
                element,
                UnboundPrefixConstraint
            );
            return false;
        }

        name = new XPathQName(namespaceName, local);
        return true;
    }

    private static bool TryRejectExponentSeparator(XsltCompileContext context)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, "exponent-separator", out _))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.XsltUnsupported,
            "The exponent-separator attribute of xsl:decimal-format is an XSLT 3.0 feature and needs the xslt3 query binding; the XSLT 2.0 rules of format-number do not read it.",
            context.Element
        );
        return false;
    }

    private static bool TryReadAttribute(XsltCompileContext context, int attribute, string?[] values, bool xslt4)
    {
        var name = XsltDecimalFormatDeclaration.Attributes[attribute];
        if (!XsltElementReader.TryGetAttribute(context.Element, name, out var value))
        {
            return true;
        }

        // infinity and NaN are strings; under xslt4 so is minus-sign, and a decimal separator, grouping separator, exponent separator,
        // percent sign, and per-mille sign is a character or m:r (a marker and a rendition); every other attribute is exactly one
        // character (XTSE0020).
        var valid =
            attribute
                is >= XsltDecimalFormatDeclaration.FirstStringAttribute
                    and < XsltDecimalFormatDeclaration.ExponentSeparatorAttribute
            || IsOneCharacter(value)
            || (xslt4 && IsMarkerOrString(attribute, value));
        if (valid)
        {
            values[attribute] = value;
            return true;
        }

        var expected =
            xslt4 && IsMarkerAttribute(attribute) ? "one character or of the form m:r" : "exactly one character";
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value '{value}' of the attribute '{name}' of the xsl:decimal-format element is not {expected}.",
            context.Element,
            InvalidValueConstraint
        );
        return false;
    }

    private static bool IsMarkerAttribute(int attribute) =>
        attribute
            is XsltDecimalFormatDeclaration.DecimalSeparatorAttribute
                or XsltDecimalFormatDeclaration.GroupingSeparatorAttribute
                or XsltDecimalFormatDeclaration.PercentAttribute
                or XsltDecimalFormatDeclaration.PerMilleAttribute
                or XsltDecimalFormatDeclaration.ExponentSeparatorAttribute;

    // The XSLT 4.0 forms beyond one character: m:r for the marker attributes, any string that is not empty for the minus sign.
    private static bool IsMarkerOrString(int attribute, string value) =>
        attribute == XsltDecimalFormatDeclaration.MinusSignAttribute
            ? value.Length > 0
            : IsMarkerAttribute(attribute) && DecimalFormatModel.IsMarkerForm(value);

    // One character is one code point: a single code unit, or a surrogate pair of a character beyond the Basic Multilingual Plane.
    private static bool IsOneCharacter(string value) =>
        (value.Length == 1 && !char.IsSurrogate(value[0]))
        || (value.Length == 2 && char.IsHighSurrogate(value[0]) && char.IsLowSurrogate(value[1]));
}
