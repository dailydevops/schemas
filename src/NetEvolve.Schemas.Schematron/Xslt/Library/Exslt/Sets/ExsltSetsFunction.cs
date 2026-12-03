namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Sets;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Sets module (<c>http://exslt.org/sets</c>): <c>difference</c>, <c>intersection</c>, <c>distinct</c>,
/// <c>has-same-node</c>, <c>leading</c>, and <c>trailing</c>.
/// </summary>
/// <remarks>
/// Both arguments are node sequences; a value that is not a node is a type error. Results are in document order without duplicates, as a
/// node set is. <c>set:distinct</c> keeps the first node in document order of each string value. <c>set:leading</c> and
/// <c>set:trailing</c> return the first argument unchanged (as a node set) when the second one is empty.
/// </remarks>
internal sealed class ExsltSetsFunction : XPathFunction
{
    private static readonly XPathParameterType Nodes = new(XPathItemType.Node, Occurrence.ZeroOrMore);

    private readonly Func<List<XPathNode>, List<XPathNode>, XdmSequence> _body;

    private ExsltSetsFunction(
        string name,
        XPathParameterType[] parameters,
        Func<List<XPathNode>, List<XPathNode>, XdmSequence> body
    )
        : base(ExsltSets.Name(name), parameters.Length, parameters.Length, parameters) => _body = body;

    internal static ExsltSetsFunction[] Create() =>
        [
            new("difference", [Nodes, Nodes], Difference),
            new("intersection", [Nodes, Nodes], Intersection),
            new("distinct", [Nodes], (first, _) => Result(Distinct(first))),
            new("has-same-node", [Nodes, Nodes], (first, second) =>
                XdmSequence.Create(XdmItem.FromBoolean(Contains(first, second)))
            ),
            new("leading", [Nodes, Nodes], Leading),
            new("trailing", [Nodes, Nodes], Trailing),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var first = NodeSet(arguments[0]);
        var second = arguments.Length > 1 ? NodeSet(arguments[1]) : [];
        invocation.Result = _body(first, second);
        return XPathEvaluationStatus.Ok;
    }

    private static List<XPathNode> NodeSet(XdmSequence sequence)
    {
        var list = new List<XPathNode>(sequence.Count);
        for (var i = 0; i < sequence.Count; i++)
        {
            if (sequence[i].TryGetNode(out var node))
            {
                list.Add(node);
            }
        }

        // A node set is in document order without duplicates.
        list.Sort((x, y) => x.CompareDocumentOrder(in y));
        var kept = 0;
        for (var i = 0; i < list.Count; i++)
        {
            if (kept == 0 || !list[i].IsSameNode(list[kept - 1]))
            {
                list[kept++] = list[i];
            }
        }

        list.RemoveRange(kept, list.Count - kept);
        return list;
    }

    private static XdmSequence Result(List<XPathNode> nodes)
    {
        var items = new XdmItem[nodes.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromNode(nodes[i]);
        }

        return XdmSequence.Create(items);
    }

    private static XdmSequence Difference(List<XPathNode> first, List<XPathNode> second)
    {
        var exclude = new HashSet<XPathNode>(second);
        return Result(first.FindAll(n => !exclude.Contains(n)));
    }

    private static XdmSequence Intersection(List<XPathNode> first, List<XPathNode> second)
    {
        var include = new HashSet<XPathNode>(second);
        return Result(first.FindAll(include.Contains));
    }

    private static List<XPathNode> Distinct(List<XPathNode> nodes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return nodes.FindAll(n => seen.Add(n.StringValue()));
    }

    private static bool Contains(List<XPathNode> first, List<XPathNode> second)
    {
        var other = new HashSet<XPathNode>(second);
        return first.Exists(other.Contains);
    }

    private static XdmSequence Leading(List<XPathNode> first, List<XPathNode> second)
    {
        if (second.Count == 0)
        {
            return Result(first);
        }

        var pivot = second[0];
        return Result(first.FindAll(n => n.CompareDocumentOrder(in pivot) < 0));
    }

    private static XdmSequence Trailing(List<XPathNode> first, List<XPathNode> second)
    {
        if (second.Count == 0)
        {
            return Result(first);
        }

        var pivot = second[0];
        return Result(first.FindAll(n => n.CompareDocumentOrder(in pivot) > 0));
    }
}
