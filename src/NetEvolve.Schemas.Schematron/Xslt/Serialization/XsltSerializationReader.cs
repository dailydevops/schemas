namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>Reads the attribute values that <c>xsl:output</c> and <c>xsl:character-map</c> share; every problem is reported.</summary>
internal static class XsltSerializationReader
{
    internal const string InvalidValueConstraint = "XTSE0020";
    internal const string ContentConstraint = "XTSE0010";
    private const string UnboundPrefixConstraint = "XTSE0280";

    /// <summary>Checks that an optional attribute is a QName whose prefix is bound.</summary>
    internal static bool CheckQName(XsltCompileContext context, string display, string attribute) =>
        !XsltElementReader.TryGetAttribute(context.Element, attribute, out var value)
        || CheckQName(context, display, attribute, value.Trim());

    /// <summary>Checks that an optional attribute is a whitespace-separated list of QNames whose prefixes are bound.</summary>
    internal static bool CheckQNames(XsltCompileContext context, string display, string attribute)
    {
        var ok = true;
        if (XsltElementReader.TryGetAttribute(context.Element, attribute, out var value))
        {
            foreach (var token in value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                ok &= CheckQName(context, display, attribute, token);
            }
        }

        return ok;
    }

    /// <summary>Checks that an optional attribute is a boolean: yes, no, true, false, 1, or 0.</summary>
    internal static bool CheckBoolean(XsltCompileContext context, string display, string attribute, bool allowOmit)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, attribute, out var value))
        {
            return true;
        }

        var text = value.Trim();
        if (text is "yes" or "no" or "true" or "false" or "1" or "0" || (allowOmit && text == "omit"))
        {
            return true;
        }

        Report(context, display, $"The value '{value}' of {attribute} is not a boolean.", InvalidValueConstraint);
        return false;
    }

    internal static void Report(XsltCompileContext context, string display, string message, string constraint) =>
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The {display} element: {message}",
            context.Element,
            constraint
        );

    private static bool CheckQName(XsltCompileContext context, string display, string attribute, string value)
    {
        if (!XsltElementReader.TryParseQName(value, out var prefix, out _))
        {
            Report(context, display, $"The value '{value}' of {attribute} is not a QName.", InvalidValueConstraint);
            return false;
        }

        if (prefix is not null && !XsltElementReader.TryResolvePrefix(context.Element, prefix, out _))
        {
            Report(
                context,
                display,
                $"The prefix of '{value}' in {attribute} is not bound to a namespace.",
                UnboundPrefixConstraint
            );
            return false;
        }

        return true;
    }
}
