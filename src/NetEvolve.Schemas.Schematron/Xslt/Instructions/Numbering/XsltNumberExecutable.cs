namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Numbering;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:number</c>: builds the list of numbers, from the <see langword="value"/> expression or by counting at the level of the instruction, and
/// writes it formatted as text. An empty list writes nothing. Matching of <c>count</c> and <see langword="from"/> is done by the shared pattern
/// matcher (design #193); without <c>count</c> a node matches when it has the kind and, for an element, attribute, or processing
/// instruction, the expanded name of the node that is numbered.
/// </summary>
internal sealed class XsltNumberExecutable : XsltExecutable, IXsltSlotReader
{
    private readonly QueryExpression? _value;
    private readonly QueryExpression? _select;
    private readonly NumberLevel _level;
    private readonly CompiledPattern? _count;
    private readonly CompiledPattern? _from;
    private readonly IPatternMatcher? _matcher;
    private readonly NumberFormat _format;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltNumberExecutable(
        QueryExpression? value,
        QueryExpression? select,
        NumberLevel level,
        CompiledPattern? count,
        CompiledPattern? from,
        IPatternMatcher? matcher,
        NumberFormat format,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(format);

        _value = value;
        _select = select;
        _level = level;
        _count = count;
        _from = from;
        _matcher = matcher;
        _format = format;
        _location = location;
        _slots = new SlotSet()
            .Add(value)
            .Add(select)
            .Add(count is null ? default : count.ReferencedSlots)
            .Add(from is null ? default : from.ReferencedSlots)
            .ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        var numbers = new List<BigInteger>();
        var status = _value is not null ? TryReadValues(frame, numbers) : TryCount(frame, numbers);
        if (status == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (numbers.Count > 0)
        {
            sink.Text(_format.Format(numbers).AsSpan());
        }

        return QueryStatus.Ok;
    }

    private QueryStatus Fail(XsltFrame frame, string message, string constraint) =>
        frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, message, _location, constraint));

    // The value expression: every item is converted to a number and rounded; it must be a non-negative integer (XTDE0980).
    private QueryStatus TryReadValues(XsltFrame frame, List<BigInteger> numbers)
    {
        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_value!, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The value of xsl:number has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        for (var i = 0; i < items.Count; i++)
        {
            var number = ToDouble(items.Get(i));
            var rounded = Math.Floor(number + 0.5);
            if (double.IsNaN(rounded) || double.IsInfinity(rounded) || rounded < 0)
            {
                return Fail(
                    frame,
                    "The value of xsl:number is not a non-negative integer after rounding (XTDE0980).",
                    "XTDE0980"
                );
            }

            numbers.Add(new BigInteger(rounded));
        }

        return QueryStatus.Ok;
    }

    private static double ToDouble(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            return Parse(node.Node.StringValue);
        }

        if (NumericPromotion.TryToDouble(in item, out var number))
        {
            return number;
        }

        return item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) ? Parse(text!) : double.NaN;
    }

    private static double Parse(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : double.NaN;

    private QueryStatus TryCount(XsltFrame frame, List<BigInteger> numbers)
    {
        if (!TryFindTarget(frame, out var target, out var status))
        {
            return status;
        }

        switch (_level)
        {
            case NumberLevel.Any:
                return TryCountAny(frame, target, numbers);
            case NumberLevel.Multiple:
                return TryCountAncestors(frame, target, multiple: true, numbers);
            default:
                return TryCountAncestors(frame, target, multiple: false, numbers);
        }
    }

    // The node to number: the one node of select, or the context item (XTDE0990, XTTE0990, XTTE1000).
    private bool TryFindTarget(XsltFrame frame, out XmlNode target, out QueryStatus status)
    {
        target = default;
        status = QueryStatus.Ok;
        if (_select is null)
        {
            var item = frame.Focus.Item;
            if (item.Kind == XdmItemKind.None)
            {
                status = Fail(
                    frame,
                    "xsl:number has no value and no select, and the context item is absent (XTDE0990).",
                    "XTDE0990"
                );
                return false;
            }

            if (!item.TryGetNode(out var contextNode))
            {
                status = Fail(
                    frame,
                    "xsl:number has no value and no select, and the context item is not a node (XTTE0990).",
                    "XTTE0990"
                );
                return false;
            }

            target = contextNode.Node;
            return true;
        }

        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_select, frame.Focus, items) == QueryStatus.Problem)
        {
            status = QueryStatus.Problem;
            return false;
        }

        if (items.Overflow || items.Count != 1 || !items.Get(0).TryGetNode(out var selected))
        {
            status = Fail(frame, "The select of xsl:number is not one node (XTTE1000).", "XTTE1000");
            return false;
        }

        target = selected.Node;
        return true;
    }

    // Level single and multiple: the counted ancestors-or-self below the boundary of from, each with its position among its siblings.
    private QueryStatus TryCountAncestors(XsltFrame frame, XmlNode target, bool multiple, List<BigInteger> numbers)
    {
        var boundary = default(XmlNode);
        if (_from is not null)
        {
            for (var ancestor = target.Parent; ; ancestor = ancestor.Parent)
            {
                if (ancestor.IsEmpty)
                {
                    return QueryStatus.Ok;
                }

                if (Matches(frame, _from, ancestor, target, out var isFrom) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                if (isFrom)
                {
                    boundary = ancestor;
                    break;
                }
            }
        }

        for (var node = target; !node.IsEmpty && node != boundary; node = node.Parent)
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            if (Matches(frame, _count, node, target, out var counted) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (!counted)
            {
                continue;
            }

            if (TryCountPosition(frame, node, target, out var position) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            numbers.Add(position);
            if (!multiple)
            {
                return QueryStatus.Ok;
            }
        }

        numbers.Reverse();
        return QueryStatus.Ok;
    }

    // One plus the number of preceding siblings of the node that are counted.
    private QueryStatus TryCountPosition(XsltFrame frame, XmlNode node, XmlNode target, out BigInteger position)
    {
        position = BigInteger.One;
        var parent = node.Parent;
        if (parent.IsEmpty)
        {
            return QueryStatus.Ok;
        }

        var first = node.Kind switch
        {
            XmlNodeKind.Attribute => parent.FirstAttribute,
            XmlNodeKind.Namespace => parent.FirstNamespace,
            _ => parent.FirstChild,
        };
        for (var sibling = first; !sibling.IsEmpty && sibling != node; sibling = Next(sibling))
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            if (frame.TryCharge(1, _location) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (Matches(frame, _count, sibling, target, out var counted) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (counted)
            {
                position += BigInteger.One;
            }
        }

        return QueryStatus.Ok;
    }

    private static XmlNode Next(XmlNode node) =>
        node.Kind switch
        {
            XmlNodeKind.Attribute => node.NextAttribute,
            XmlNodeKind.Namespace => node.NextNamespace,
            _ => node.NextSibling,
        };

    // Level any: one pass in document order over the ancestors-or-self and the preceding nodes; a node that matches from restarts the count.
    private QueryStatus TryCountAny(XsltFrame frame, XmlNode target, List<BigInteger> numbers)
    {
        var owner = target.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace ? target.Parent : target;
        var root = owner;
        while (!root.Parent.IsEmpty)
        {
            root = root.Parent;
        }

        var count = 0;
        var restarted = _from is null;
        var node = root;
        while (true)
        {
            frame.CancellationToken.ThrowIfCancellationRequested();
            if (Visit(frame, node, target, ref count, ref restarted) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (node == owner)
            {
                break;
            }

            node = NextInDocumentOrder(node);
        }

        if (owner != target && Visit(frame, target, target, ref count, ref restarted) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (restarted && count > 0)
        {
            numbers.Add(count);
        }

        return QueryStatus.Ok;
    }

    private QueryStatus Visit(XsltFrame frame, XmlNode node, XmlNode target, ref int count, ref bool restarted)
    {
        if (frame.TryCharge(1, _location) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (_from is not null)
        {
            if (Matches(frame, _from, node, target, out var isFrom) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (isFrom)
            {
                restarted = true;
                count = 0;
            }
        }

        if (Matches(frame, _count, node, target, out var counted) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (counted)
        {
            count++;
        }

        return QueryStatus.Ok;
    }

    private static XmlNode NextInDocumentOrder(XmlNode node)
    {
        var child = node.FirstChild;
        if (!child.IsEmpty)
        {
            return child;
        }

        for (var current = node; !current.IsEmpty; current = current.Parent)
        {
            var next = current.NextSibling;
            if (!next.IsEmpty)
            {
                return next;
            }
        }

        return default;
    }

    // A pattern is matched by the shared matcher; without a count pattern, a node matches when it is of the kind and name of the target.
    private QueryStatus Matches(
        XsltFrame frame,
        CompiledPattern? pattern,
        XmlNode node,
        XmlNode target,
        out bool matched
    )
    {
        if (pattern is not null)
        {
            return _matcher!.Matches(pattern, frame.Run, new XPathNode(node), out matched);
        }

        matched = node.Kind == target.Kind && (!HasName(node.Kind) || SameName(node, target));
        return QueryStatus.Ok;
    }

    private static bool HasName(XmlNodeKind kind) =>
        kind
            is XmlNodeKind.Element
                or XmlNodeKind.Attribute
                or XmlNodeKind.ProcessingInstruction
                or XmlNodeKind.Namespace;

    private static bool SameName(XmlNode left, XmlNode right)
    {
        var a = left.Name;
        var b = right.Name;
        return a.Local == b.Local && a.NamespaceUri == b.NamespaceUri;
    }
}
