namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Compiles the value of an <c>xsl:param</c> default or an <c>xsl:with-param</c> (XSLT 2.0 sections 9.3 and 9.5): a
/// <see langword="select"/> expression, a sequence constructor, or neither, which is the empty string, or the empty sequence converted
/// to <see langword="as"/> when that is present. The value takes the next slot of the names and the locals of its content take the
/// slots above, so the existing variable executables evaluate it.
/// </summary>
internal static class XsltValueCompiler
{
    /// <summary>Reads the <see langword="as"/> attribute of a parameter; an invalid type is reported.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="element">The <c>xsl:param</c> or <c>xsl:with-param</c> element.</param>
    /// <param name="written">The name as written, for the message.</param>
    /// <param name="type">The type, or <see langword="null"/> when there is none.</param>
    /// <returns><see langword="false"/> when the type is invalid.</returns>
    internal static bool TryReadType(
        XsltCompileContext context,
        XPathNode element,
        string written,
        out XsltSequenceType? type
    )
    {
        type = null;
        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            return true;
        }

        if (
            XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out type,
                out var diagnostic
            )
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the parameter '{written}' is not valid: {diagnostic.Message}",
            element,
            diagnostic.Code
        );
        return false;
    }

    /// <summary>Compiles the value of a parameter element; every problem is reported through the context.</summary>
    /// <param name="context">The compile context of the instruction that holds the element.</param>
    /// <param name="element">The <c>xsl:param</c> or <c>xsl:with-param</c> element.</param>
    /// <param name="written">The name as written.</param>
    /// <param name="names">The visible names; one entry is added for the slot of the value, and more for the locals of its content.</param>
    /// <param name="type">The <see langword="as"/> type that <see cref="TryReadType"/> read.</param>
    /// <param name="value">The value when the result is <see langword="true"/>.</param>
    /// <param name="selectOverride">The expression to use instead of the <see langword="select"/> attribute and the content, for the attribute of an extension instruction.</param>
    /// <returns><see langword="true"/> when the value compiled.</returns>
    internal static bool TryCompile(
        XsltCompileContext context,
        XPathNode element,
        string written,
        List<string> names,
        XsltSequenceType? type,
        out XsltBoundValue value,
        string? selectOverride = null
    )
    {
        context = context.InRoleOf(element);
        value = null!;
        var slot = names.Count;
        var outer = context.Scope;
        var scope = new QueryStaticScope(
            outer.Namespaces,
            names.ToArray(),
            outer.BaseUri,
            outer.Edition,
            defaultElementNamespace: outer.DefaultElementNamespace,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );

        // A failed value still takes its slot, so the slots of the later ones stay where the compile expects them.
        names.Add(string.Empty);
        var select = selectOverride;
        var hasSelect = selectOverride is not null || XsltElementReader.TryGetAttribute(element, "select", out select);
        var hasContent = selectOverride is null && XsltVariableInstruction.HasContent(element);
        if (hasSelect && hasContent)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                $"The parameter '{written}' has either a select attribute or content, not both.",
                element,
                "XTSE0620"
            );
            return false;
        }

        XsltExecutable executable;
        var slotEnd = slot + 1;
        if (!hasSelect && (hasContent || type is not null))
        {
            // The content form converts to the type itself, so the bound value does not convert again.
            var inner = new XsltCompileContext(
                element,
                scope,
                context.CompileChild,
                context.Problems,
                context.Binding,
                (child, childScope) => context.CompileChildIn(child, childScope),
                context.AttributeSets,
                context.NamespaceAliases,
                context.Templates
            );
            if (!XsltVariableInstruction.TryCompileContent(inner, written, slot, true, out executable))
            {
                return false;
            }

            slotEnd = Math.Max(slotEnd, ((IXsltLocalSlots)executable).SlotEnd);
            type = null;
        }
        else
        {
            var binding = context.Binding
                ?? throw new InvalidOperationException(
                    "The compiler of the context gave no query binding for an expression."
                );
            if (
                !binding.TryCompile(
                    (hasSelect ? select! : "''"),
                    QueryExpressionKind.Value,
                    scope,
                    out var expression,
                    out var found
                )
            )
            {
                context.Problems.Add(in found);
                return false;
            }

            executable = new XsltVariableExecutable(written, slot, expression);
        }

        while (names.Count < slotEnd)
        {
            names.Add(string.Empty);
        }

        value = new XsltBoundValue(
            written,
            slot,
            executable,
            type,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }
}
