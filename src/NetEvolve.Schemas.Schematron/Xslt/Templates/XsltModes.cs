namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The mode names of XSLT 2.0 section 6.5 and XSLT 3.0 section 6.6: a mode is identified by a key, the token <see cref="Default"/> for the
/// mode without a name, or the expanded name as <c>{uri}local</c>. The tokens <see cref="All"/> and <see cref="Current"/> are not modes.
/// </summary>
internal static class XsltModes
{
    /// <summary>The unnamed mode, written <c>#default</c> (and <c>#unnamed</c> under the xslt3 binding).</summary>
    internal const string Default = "#default";

    /// <summary>The token of a template that belongs to every mode.</summary>
    internal const string All = "#all";

    /// <summary>The token of an <c>xsl:apply-templates</c> that stays in the current mode.</summary>
    internal const string Current = "#current";

    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    /// <summary>Gets the key of a named mode.</summary>
    /// <param name="name">The expanded name.</param>
    /// <returns>The key.</returns>
    internal static string KeyOf(XPathQName name) =>
        name.NamespaceName.Length == 0 ? name.LocalName : $"{{{name.NamespaceName}}}{name.LocalName}";

    /// <summary>Reads one mode token.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="token">The token.</param>
    /// <param name="allowed">The special token that is valid here, <see cref="All"/> or <see cref="Current"/>.</param>
    /// <param name="key">The key when the result is <see langword="true"/>.</param>
    /// <param name="constraint">The error code when the result is <see langword="false"/>.</param>
    /// <param name="reason">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the token is valid.</returns>
    internal static bool TryReadToken(
        XsltCompileContext context,
        string token,
        string allowed,
        out string key,
        out string? constraint,
        out string? reason
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(allowed);

        key = Default;
        constraint = null;
        reason = null;
        if (token == Default)
        {
            return true;
        }

        if (token == "#unnamed")
        {
            if (string.Equals(context.Binding?.Name, "xslt3", StringComparison.Ordinal))
            {
                return true;
            }

            constraint = "XTSE0020";
            reason = "is an XSLT 3.0 token and needs the xslt3 query binding";
            return false;
        }

        if (token.Length > 0 && token[0] == '#')
        {
            if (token == allowed)
            {
                key = token;
                return true;
            }

            constraint = token is All or Current ? "XTSE0550" : "XTSE0020";
            reason = "is not allowed here";
            return false;
        }

        if (
            XsltTemplateNames.TryExpand(
                context.Element,
                token,
                context.Scope.Namespaces,
                out var name,
                out constraint,
                out reason
            )
        )
        {
            key = KeyOf(name);
            return true;
        }

        return false;
    }

    /// <summary>Reads the <c>mode</c> attribute of <c>xsl:template</c>: a list of names and <c>#default</c>, or the single token <c>#all</c>.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="modes">The keys, or <see langword="null"/> for a template of the unnamed mode only.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryReadTemplateModes(XsltCompileContext context, out string[]? modes)
    {
        ArgumentNullException.ThrowIfNull(context);

        modes = null;
        if (!XsltElementReader.TryGetAttribute(context.Element, "mode", out var text))
        {
            return true;
        }

        var tokens = text.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return Report(context, "The mode attribute of the template is an empty list.", "XTSE0550");
        }

        var keys = new List<string>(tokens.Length);
        foreach (var token in tokens)
        {
            if (!TryReadToken(context, token, All, out var key, out var constraint, out var reason))
            {
                return Report(context, $"The mode '{token}' of the template {reason}.", constraint!);
            }

            if (!keys.Contains(key))
            {
                keys.Add(key);
            }
        }

        if (keys.Contains(All) && keys.Count > 1)
        {
            return Report(
                context,
                "The token #all of the mode attribute of the template cannot be combined with another token.",
                "XTSE0550"
            );
        }

        modes = keys.Count == 1 && keys[0] == Default ? null : keys.ToArray();
        return true;
    }

    /// <summary>Reads the <c>mode</c> attribute of <c>xsl:apply-templates</c>: one name, <c>#default</c>, or <c>#current</c>.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="mode">The key, <see cref="Default"/> without the attribute.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryReadApplyMode(XsltCompileContext context, out string mode)
    {
        ArgumentNullException.ThrowIfNull(context);

        mode = Default;
        if (!XsltElementReader.TryGetAttribute(context.Element, "mode", out var text))
        {
            return true;
        }

        if (TryReadToken(context, text.Trim(), Current, out mode, out _, out var reason))
        {
            return true;
        }

        mode = Default;
        return Report(context, $"The mode '{text}' of xsl:apply-templates {reason}.", "XTSE0020");
    }

    private static bool Report(XsltCompileContext context, string message, string constraint)
    {
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            message,
            context.Element,
            constraint
        );
        return false;
    }
}
