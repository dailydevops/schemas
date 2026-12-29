namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:result-document</c> (XSLT 3.0 section 19.1) for <c>fn:transform</c>: the content becomes a secondary result document that the
/// runner delivers under the resolved <c>href</c>. The shared catalog does not know the element, because a validation run has no output.
/// </summary>
/// <remarks>
/// Limitation: <c>type</c> and <c>validation</c> are the unsupported construct error (#23); the serialization attributes other than the
/// ones below are not applied. <c>format</c> selects the named <c>xsl:output</c> declaration (the unnamed one without it), and
/// <c>method</c>, <c>indent</c>, <c>omit-xml-declaration</c>, <c>item-separator</c>, <c>version</c>, <c>standalone</c>, <c>doctype-public</c>, <c>doctype-system</c>, <c>json-node-output-method</c>, <c>allow-duplicate-names</c>, and <c>use-character-maps</c> override or supplement
/// it, all for the delivery format <c>serialized</c>.
/// </remarks>
internal sealed class XsltResultDocumentInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "result-document");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    private static readonly string[] Names4 =
    [
        .. XsltResultDocumentExecutable.SerializationAttributes,
        .. XsltResultDocumentExecutable.SerializationAttributes4,
    ];

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ConstructionCompile.CheckUnsupported(context, element, "xsl:result-document", "validation", "type");
        ok &= FlowCompile.TryReadTemplate(context, element, "href", out var href, out var template);
        var serialization = new List<(string Name, string? Constant, AttributeValueTemplate? Template)>();
        var xslt4 = string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal);
        foreach (var name in xslt4 ? Names4 : XsltResultDocumentExecutable.SerializationAttributes)
        {
            ok &= FlowCompile.TryReadTemplate(context, element, name, out var constant, out var attribute);
            if (constant is not null || attribute is not null)
            {
                serialization.Add((name, constant, attribute));
            }
        }

        ok &= FlowCompile.TryReadTemplate(context, element, "format", out var format, out var formatTemplate);
        string[]? characterMaps = null;
        if (XsltElementReader.TryGetAttribute(element, "use-character-maps", out var maps))
        {
            ok &= XsltSerializationReader.CheckQNames(context, "xsl:result-document", "use-character-maps");
            var tokens = maps.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            characterMaps = new string[tokens.Length];
            for (var i = 0; i < tokens.Length; i++)
            {
                characterMaps[i] = XsltOutputDefinitions.ExpandName(element, tokens[i]) ?? tokens[i];
            }
        }

        // select is new in XSLT 4.0; under another binding the content stays the result.
        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        var slotEnd = 0;
        if (
            string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal)
            && XsltElementReader.TryGetAttribute(element, "select", out var selectText)
        )
        {
            if (XsltMapInstruction.HasContent(element.Node.FirstChild))
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:result-document element has either a select attribute or a sequence constructor, not both.",
                    element,
                    "XTSE3185"
                );
                return false;
            }

            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }
        else
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltResultDocumentExecutable(
            href,
            template,
            body,
            select,
            serialization,
            new XsltResultDocumentExecutable.Selection(element, format, formatTemplate, characterMaps, context.Owner),
            XsltElementResolver.LocationOf(element, null),
            slotEnd
        );
        return true;
    }
}
