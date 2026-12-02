namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:message</c> (XSLT 2.0 section 17): an optional <see langword="select"/> and a sequence constructor, which together make
/// the message, and an optional <c>terminate</c>. The message goes to the diagnostic channel of the frame; with
/// <c>terminate="yes"</c> the instruction then fails with the coded error XTMM9000.
/// </summary>
/// <remarks>
/// Content that holds a literal result element, <c>xsl:element</c>, <c>xsl:comment</c>, <c>xsl:processing-instruction</c>,
/// <c>xsl:document</c>, <c>xsl:copy</c>, <c>xsl:namespace</c>, <c>xsl:apply-templates</c>, or <c>xsl:call-template</c> is built as a temporary tree, and the message is its string value
/// (#820); any other content stays in the pooled text sink, which keeps the allocation budget of a message that does not construct nodes.
/// <para>The choice is made at compile time from the content of the message itself. A template body is unknown at that point and
/// may construct nodes, so the two template instructions select the tree path; a function body builds its nodes in its own item
/// sink and needs no tree for the message.</para>
/// <para>Limitations: the structure of a message is not kept, the message is the string value of the constructed content; the
/// <c>terminate</c> value is an attribute value template (#681); where the messages of a validation run go is #683.</para>
/// </remarks>
internal sealed class XsltMessageInstruction : IXsltInstruction
{
    internal static readonly string[] YesNo = ["yes", "no"];
    private static readonly string[] Constructors =
    [
        "element",
        "comment",
        "processing-instruction",
        "document",
        "copy",
        "namespace",
        // Templates build nodes outside the lexical content of the message (#1571).
        "apply-templates",
        "call-template",
    ];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "message");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = FlowCompile.TryReadChoiceTemplate(
            context,
            element,
            "terminate",
            "xsl:message",
            YesNo,
            out var terminate,
            out var terminateTemplate
        );
        QueryExpression? select = null;
        if (XsltElementReader.TryGetAttribute(element, "select", out var text))
        {
            ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        }

        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltMessageExecutable(
            select,
            body,
            string.Equals(terminate, "yes", StringComparison.Ordinal),
            ConstructsNodes(element),
            terminateTemplate,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    // Anything below the message that builds nodes: a literal result element (outside the XSLT namespace) or one of the instructions.
    internal static bool ConstructsNodes(XPathNode element)
    {
        var names = element.Tree!.Names;
        return Scan(element.Node.FirstChild);

        bool Scan(XmlNode node)
        {
            for (; !node.IsEmpty; node = node.NextSibling)
            {
                if (node.Kind != XmlNodeKind.Element)
                {
                    continue;
                }

                var name = node.Name;
                if (
                    name.NamespaceUri.IsEmpty
                    || !string.Equals(
                        names.GetString(name.NamespaceUri),
                        XsltInstructionRegistry.Namespace,
                        StringComparison.Ordinal
                    )
                    || Array.IndexOf(Constructors, names.GetString(name.Local)) >= 0
                    || Scan(node.FirstChild)
                )
                {
                    return true;
                }
            }

            return false;
        }
    }
}
