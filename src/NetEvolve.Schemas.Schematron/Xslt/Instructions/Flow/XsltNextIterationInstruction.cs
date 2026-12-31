namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:next-iteration</c> (XSLT 3.0 section 8.1): supplies new values for parameters of the enclosing <c>xsl:iterate</c> through its
/// <c>xsl:with-param</c> children, each naming a parameter of the loop (XTSE3130 otherwise). It must be in tail position of the body
/// (XTSE3120). A parameter without an <c>xsl:with-param</c> keeps its value.
/// </summary>
/// <remarks>
/// Limitation: an <c>xsl:with-param</c> takes its value from <see langword="select"/> only, and <see langword="tunnel"/> is not supported.
/// </remarks>
internal sealed class XsltNextIterationInstruction : IXsltInstruction
{
    private const string Misplaced = "An xsl:next-iteration element has xsl:with-param children only.";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "next-iteration");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        var element = context.Element;
        if (!XsltIterateRules.TryFindIterate(context, "xsl:next-iteration", out var iterate))
        {
            return false;
        }

        var keys = new List<string>();
        var types = new List<string?>();
        var checks = new List<XsltSequenceType?>();
        for (var child = iterate.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "param"))
            {
                var parameter = new XPathNode(child);
                keys.Add(XsltSequenceConstructor.VariableKeyOf(parameter, context.Scope.Namespaces));
                string? declared = null;
                _ =
                    XsltElementReader.TryGetAttribute(parameter, "as", out var typeText)
                    && ConstantValue.TryGetSupportedType(typeText, context.Scope.Namespaces, out declared);
                types.Add(declared);
                XsltSequenceType? check = null;
                _ =
                    XsltElementReader.TryGetAttribute(parameter, "as", out var checkText)
                    && XsltSequenceType.TryParse(
                        checkText,
                        XsltElementReader.StaticContext(parameter),
                        out check,
                        out _
                    );
                checks.Add(check);
            }
        }

        var indexes = new List<int>();
        var values = new List<QueryExpression>();
        var valueTypes = new List<XsltSequenceType?>();
        var ok = true;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    Misplaced,
                    element,
                    FlowCompile.MisplacedConstraint
                );
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Element && !XsltElementReader.IsXslt(child, "fallback"))
            {
                ok &= TryReadWithParam(context, new XPathNode(child), keys, types, checks, indexes, values, valueTypes);
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltNextIterationExecutable(
            indexes.ToArray(),
            values.ToArray(),
            valueTypes.ToArray(),
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool TryReadWithParam(
        XsltCompileContext context,
        XPathNode element,
        List<string> keys,
        List<string?> types,
        List<XsltSequenceType?> checks,
        List<int> indexes,
        List<QueryExpression> values,
        List<XsltSequenceType?> valueTypes
    )
    {
        if (!XsltElementReader.IsXslt(element.Node, "with-param"))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                Misplaced,
                element,
                FlowCompile.MisplacedConstraint
            );
            return false;
        }

        if (!XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:with-param", out var name))
        {
            return false;
        }

        var index = keys.IndexOf(XsltSequenceConstructor.VariableKeyOf(element, context.Scope.Namespaces));
        if (index < 0)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The xsl:with-param '{name}' names no xsl:param of the enclosing xsl:iterate.",
                element,
                XsltIterateRules.NoParameterConstraint
            );
            return false;
        }

        if (indexes.Contains(index))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The parameter '{name}' is supplied twice by the xsl:next-iteration element.",
                element,
                "XTSE0670"
            );
            return false;
        }

        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var select);
        if (!hasSelect && XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:with-param' with a sequence constructor is not supported; use the select attribute.",
                element
            );
            return false;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var scope = context.InRoleOf(element).Scope;
        var valueScope = new QueryStaticScope(
            scope.Namespaces,
            scope.VariableNames,
            scope.BaseUri,
            scope.Edition,
            types[index],
            defaultCollation: scope.DefaultCollation,
            schemaRole: scope.SchemaRole
        );
        var text = hasSelect ? select : "''";
        if (!binding.TryCompile(text, QueryExpressionKind.Value, valueScope, out var value, out var found))
        {
            context.Problems.Add(in found);
            return false;
        }

        indexes.Add(index);
        values.Add(value);
        valueTypes.Add(checks[index]);
        return true;
    }
}
