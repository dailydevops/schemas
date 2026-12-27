namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

using System;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Construction.Core;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The evaluation of a direct comment or processing instruction constructor. Every evaluation creates a parentless node with a new identity, so the
/// optimizer cannot fold it; inside a direct element the node is emitted into the tree of the parent. A parentless comment or processing instruction
/// has no base URI.
/// </summary>
internal sealed class DirectOtherNode : DirectNestedNode
{
    private readonly DirectOtherKind _kind;
    private readonly string? _target;
    private readonly string _content;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="DirectOtherNode"/> class.</summary>
    /// <param name="kind">The kind of the constructor.</param>
    /// <param name="target">The target of a processing instruction, or <see langword="null"/>.</param>
    /// <param name="content">The literal content.</param>
    /// <param name="location">The location reported for an error.</param>
    public DirectOtherNode(DirectOtherKind kind, string? target, string content, SourceSpan location)
    {
        _kind = kind;
        _target = target;
        _content = content;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var names = new SpanInterningNameTable(100_000);
        try
        {
            using var sink = new XQueryConstructionSink(
                names,
                XQueryConstructionOptions.Default,
                context.WorkBudget,
                context.Limits.MaxSequenceSize,
                null
            );
            Emit(sink, context);
            return XdmSequence.Create(XdmItem.FromNode(new XPathNode(sink.Complete())));
        }
        catch (XQueryConstructionException failure)
        {
            throw Translate(failure, context);
        }
    }

    /// <inheritdoc />
    internal override void Emit(XQueryConstructionSink sink, XPathEvaluationContext context)
    {
        if (_kind == DirectOtherKind.Comment)
        {
            sink.Comment(_content);
        }
        else
        {
            sink.ProcessingInstruction(_target!, _content);
        }
    }

    // The scanner has checked the content, so only the limits of the sink can fail.
    private XPathException Translate(XQueryConstructionException failure, XPathEvaluationContext context) =>
        failure.Code switch
        {
            XQueryConstructionException.WorkBudgetExceeded => XPathLimitErrors.WorkBudget(
                context.WorkBudget?.Limit ?? 0
            ),
            XQueryConstructionException.NodeCountExceeded => XPathLimitErrors.SequenceSize(
                context.Limits.MaxSequenceSize,
                _location
            ),
            _ => XQueryErrors.CreateException(failure.Code, failure.Message, _location.Offset, _location.Length),
        };
}
