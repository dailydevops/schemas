namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The document load options that <c>xsl:source-document</c> and <c>xsl:merge-source</c> take as attributes under <c>xslt4</c> (XSLT 4.0;
/// #2903, #2986): <c>dtd-validation</c>, <c>retain-location</c>, <c>strip-space</c>, <c>trust-external</c>, <c>use-xsi-schema-location</c>
/// and <c>xinclude</c>. Each has the meaning of the option of the same name of <c>document()</c>, so the attributes are written as the
/// option map of that function and the instruction loads through it, which keeps one loader, one set of limits, and the rule that an
/// option never widens what the resolver serves.
/// </summary>
/// <remarks>
/// A value is a constant (an attribute value template is the invalid value error, as for the other choice attributes of the instructions).
/// Under any other binding the attributes are ignored as before.
/// </remarks>
internal static class XsltLoadOptions
{
    private static readonly string[] Flags =
    [
        "dtd-validation",
        "retain-location",
        "trust-external",
        "use-xsi-schema-location",
        "xinclude",
    ];

    private static readonly string[] StripSpaceValues = ["all", "none", "conditional"];

    /// <summary>Reads the load option attributes of an element into the option map argument of <c>document()</c>.</summary>
    /// <param name="context">The compile context; it gives the binding and receives the problem.</param>
    /// <param name="element">The element.</param>
    /// <param name="elementName">The element as written in a message.</param>
    /// <param name="options">The text of a <c>map{...}</c> expression, or <see langword="null"/> when no option is set or the binding is not <c>xslt4</c>.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryRead(XsltCompileContext context, XPathNode element, string elementName, out string? options)
    {
        ArgumentNullException.ThrowIfNull(context);

        options = null;
        if (!QueryBindingNames.IsXslt4(context.Binding?.Name))
        {
            return true;
        }

        var ok = true;
        var map = new StringBuilder();
        for (var i = 0; i < Flags.Length; i++)
        {
            if (
                !FlowCompile.TryReadChoice(context, element, Flags[i], elementName, FlowCompile.Booleans, out var value)
            )
            {
                ok = false;
            }
            else if (value is not null)
            {
                Append(map, Flags[i], value is "yes" or "true" or "1" ? "true()" : "false()");
            }
        }

        if (!FlowCompile.TryReadChoice(context, element, "strip-space", elementName, StripSpaceValues, out var strip))
        {
            ok = false;
        }
        else if (strip is not null)
        {
            Append(map, "strip-space", $"'{strip}'");
        }

        if (ok && map.Length > 0)
        {
            options = $"map{{{map}}}";
        }

        return ok;
    }

    private static void Append(StringBuilder map, string key, string value)
    {
        if (map.Length > 0)
        {
            _ = map.Append(", ");
        }

        _ = map.Append('\'').Append(key).Append("': ").Append(value);
    }
}
