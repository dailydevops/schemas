namespace NetEvolve.Schemas.Schematron.Xslt.Globals;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Reads a top-level <c>xsl:variable</c> or <c>xsl:param</c> (XSLT 2.0 section 9.5). The registry holds one entry per name, so the
/// entries of <c>xsl:variable</c> and <c>xsl:param</c> in the function folder are also the declarations, and they hand a top-level
/// element to <see cref="TryCompile"/>, which only reads and checks it: the value is compiled by the planner of the scopes, in the
/// scope of the whole schema level (design #150 EP-4), because a global may read another one that is declared after it. Every
/// problem is reported through the context and the compile continues after one.
/// </summary>
/// <remarks>
/// Content form (#1160): a sequence constructor in place of <see langword="select"/> is only recorded here; the body is compiled after the
/// functions (<see cref="TryCompileContent"/>), in slots above theirs, and run by the binder when the global is first used, with no focus.
/// Static declarations (#1524) are settled earlier by <c>XsltDeclarations</c>, which evaluates them for the
/// <c>use-when</c> conditions; here they compile as ordinary globals. Limitations: the <see langword="as"/> type is limited to the
/// types the scopes of the package check (#392). Without <see langword="select"/> and content a variable is the empty string whether
/// or not <see langword="as"/> is present, as for a local variable (#629); a parameter with <see langword="as"/> and without a default is
/// required, because the empty sequence that XSLT 2.0 section 9.3 gives it does not match any of those types. A global that is not
/// used is never evaluated, so XTDE0640 and a failing value are errors only when the global is used (XSLT 2.0 section 9.8).
/// </remarks>
internal static class XsltGlobalCompile
{
    private const string SchematronNamespace = "http://purl.oclc.org/dsdl/schematron";
    private const string UnboundPrefixConstraint = "XTSE0280";
    private const string RequiredWithDefaultConstraint = "XTSE0010";
    private static readonly string[] YesNo = ["yes", "no"];
    private static readonly string[] StaticTrue = ["yes", "true", "1"];
    private static readonly string[] StaticFalse = ["no", "false", "0"];

    /// <summary>
    /// Determines whether an element is a child of the root of a stylesheet module or of a schema, which makes a
    /// <c>variable</c> or <c>param</c> a global declaration. The compile context carries no position, so the parent decides.
    /// </summary>
    /// <param name="element">The <c>xsl:variable</c> or <c>xsl:param</c> element.</param>
    /// <returns><see langword="true"/> when the parent is <c>xsl:stylesheet</c>, <c>xsl:transform</c>, or a Schematron <c>schema</c> or <c>library</c>.</returns>
    internal static bool IsTopLevel(XPathNode element)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        var parent = element.Node.Parent;
        return XsltElementReader.IsXslt(parent, "stylesheet")
            || XsltElementReader.IsXslt(parent, "transform")
            || XsltElementReader.IsXslt(parent, "package")
            || XsltElementReader.IsXslt(parent, "override")
            // An xsl:with-param of an xsl:use-package is read as the declaration of the parameter it supplies (#2900).
            || XsltElementReader.IsXslt(parent, "use-package")
            || IsSchematron(parent, "schema")
            || IsSchematron(parent, "library");
    }

    /// <summary>Reads the declaration; every problem is reported through the context.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="isParameter"><see langword="true"/> for <c>xsl:param</c>, <see langword="false"/> for <c>xsl:variable</c>.</param>
    /// <param name="executable">The declaration when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the element is a valid declaration.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    internal static bool TryCompile(XsltCompileContext context, bool isParameter, out XsltExecutable executable)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        var element = context.Element;
        var kind = isParameter ? "xsl:param" : "xsl:variable";
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var select);
        var hasContent = !hasSelect && XsltVariableInstruction.HasContent(element);
        var ok = TryReadName(context, kind, out var written, out var name);

        // The value of a global is compiled by the planner from its text, outside the scope of the element, so a schema role cannot reach it (#2907).
        if (
            hasSelect
            && string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal)
            && XsltStandardScope.SchemaRoleOf(element) is { } role
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                $"The select attribute of the global {kind} '{written}' is in the scope of the schema role '{role}', which is not supported for the value of a global declaration.",
                element
            );
            ok = false;
        }
        string? declared = null;
        ok &= hasContent
            ? TryCheckContentType(context, written)
            : XsltVariableInstruction.TryReadDeclaredType(context, written, out declared, !isParameter);
        ok &= TryCheckStatic(context, kind, hasContent);
        var required = false;
        if (isParameter)
        {
            ok &= FlowCompile.TryReadChoice(context, element, "required", kind, YesNo, out var requiredText);
            required = string.Equals(requiredText, "yes", StringComparison.Ordinal);
        }

        ok &= hasContent || XsltVariableInstruction.CheckContent(context, hasSelect, kind);
        if (required && (hasSelect || hasContent))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The parameter '{written}' is required, so it has no select attribute.",
                element,
                RequiredWithDefaultConstraint
            );
            ok = false;
        }

        if (!ok)
        {
            return false;
        }

        // A typed parameter without a default is required: the empty sequence does not match the type (XSLT 2.0 section 9.3).
        required |= isParameter && !hasSelect && !hasContent && XsltElementReader.TryGetAttribute(element, "as", out _);
        var value =
            hasContent ? null
            : hasSelect ? select
            : required ? null
            : "''";
        executable = new XsltGlobalDeclaration(
            name,
            new GlobalDeclaration(
                VariableKey.Of(name.NamespaceName, name.LocalName),
                value,
                declared,
                isParameter,
                required,
                XsltElementResolver.LocationOf(element, null),
                hasContent ? element : null,
                context.Scope.BaseUri
            )
        );
        return true;
    }

    /// <summary>
    /// Compiles the sequence constructor of a content declaration (#1160), in the scope of the schema level whose names are padded up to
    /// the first slot the body may use, so its locals never share a slot with a function or another global.
    /// </summary>
    /// <param name="context">The compile context of the declaration element.</param>
    /// <param name="slot">The slot that the planner gave the global.</param>
    /// <param name="content">The compiled body when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when a problem was reported through the context.</returns>
    internal static bool TryCompileContent(XsltCompileContext context, int slot, out XsltGlobalContent content)
    {
        ArgumentNullException.ThrowIfNull(context);

        content = null!;
        _ = XsltElementReader.TryGetAttribute(context.Element, "name", out var written);
        if (!XsltVariableInstruction.TryCompileContent(context, written, slot, true, out var compiled))
        {
            return false;
        }

        var variable = (XsltVariableContentExecutable)compiled;
        var reads = new List<int>();
        foreach (var read in variable.ReferencedSlots)
        {
            if (read < context.Scope.VariableNames.Count)
            {
                reads.Add(read);
            }
        }

        content = new XsltGlobalContent(variable, reads.ToArray());
        return true;
    }

    // The as type of a content declaration is any sequence type of the function conversion rules, not only the four the scopes check.
    private static bool TryCheckContentType(XsltCompileContext context, string written)
    {
        var element = context.Element;
        if (
            !XsltElementReader.TryGetAttribute(element, "as", out var typeText)
            || XsltSequenceType.TryParse(typeText, XsltElementReader.StaticContext(element), out _, out var found)
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the variable '{written}' is not valid: {found.Message}",
            element,
            found.Code
        );
        return false;
    }

    // The name is a QName now; an unprefixed name of a variable is in no namespace.
    private static bool TryReadName(XsltCompileContext context, string kind, out string written, out XPathQName name)
    {
        name = default;
        var element = context.Element;
        if (!XsltElementReader.TryReadVariableName(context.Problems, element, kind, out written))
        {
            return false;
        }

        _ = XsltElementReader.TryParseQName(written, out var prefix, out var local);
        var namespaceName = string.Empty;
        if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{written}' of the {kind} element uses the prefix '{prefix}', which is not bound to a namespace.",
                element,
                UnboundPrefixConstraint
            );
            return false;
        }

        name = new XPathQName(namespaceName, local);
        return true;
    }

    /// <summary>
    /// Determines whether a declaration is a static parameter or variable (<see langword="static"/> is <c>yes</c>, XSLT 3.0 section 9.6, #1524), which
    /// the build settles before the <c>use-when</c> conditions are evaluated.
    /// </summary>
    /// <param name="element">The declaration element of a module.</param>
    /// <returns><see langword="true"/> for a top-level <c>xsl:variable</c> or <c>xsl:param</c> with a true <see langword="static"/>.</returns>
    internal static bool IsStaticGlobal(XPathNode element) =>
        (XsltElementReader.IsXslt(element.Node, "variable") || XsltElementReader.IsXslt(element.Node, "param"))
        && IsTopLevel(element)
        && XsltElementReader.TryGetAttribute(element, "static", out var text)
        && Array.IndexOf(StaticTrue, text.Trim()) >= 0;

    // The attribute is an xs:boolean; a static declaration has a select attribute or no content, because the build evaluates it before any body compiles.
    private static bool TryCheckStatic(XsltCompileContext context, string kind, bool hasContent)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, "static", out var text))
        {
            return true;
        }

        var value = text.Trim();
        if (Array.IndexOf(StaticTrue, value) < 0 && Array.IndexOf(StaticFalse, value) < 0)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The static attribute of {kind} is '{text}'; the allowed values are yes, no, true, false, 1, and 0.",
                context.Element,
                "XTSE0020"
            );
            return false;
        }

        if (Array.IndexOf(StaticTrue, value) >= 0 && hasContent)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                $"A static {kind} takes its value from the select attribute; a sequence constructor is not supported (#1524).",
                context.Element
            );
            return false;
        }

        return true;
    }

    private static bool IsSchematron(XmlNode node, string local)
    {
        if (node.Kind != XmlNodeKind.Element)
        {
            return false;
        }

        var names = node.Tree!.Names;
        var name = node.Name;
        return !name.NamespaceUri.IsEmpty
            && string.Equals(names.GetString(name.NamespaceUri), SchematronNamespace, StringComparison.Ordinal)
            && string.Equals(names.GetString(name.Local), local, StringComparison.Ordinal);
    }
}
