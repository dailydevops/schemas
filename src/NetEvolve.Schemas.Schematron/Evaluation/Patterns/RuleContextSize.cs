namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The size of the context of a fired rule (#1600): the number of siblings of the node, on the same axis (children or attributes of
/// the parent), that the rule context matches. It is the size of the sequence the context pattern selects for the parent step, so
/// <c>last()</c> in an assertion of the rule is that count. It is counted only when <c>last()</c> asks, and once per parent and rule.
/// </summary>
/// <remarks>One instance serves every firing of an evaluator, which never fires rules in a nested way: <see cref="Begin"/> rebinds it.</remarks>
internal sealed class RuleContextSize(IPatternMatcher matcher, IQueryRun run) : IFocusSizeSource
{
    private CompiledPattern? _context;
    private XPathNode _node;
    private XPathNode _countedParent;
    private CompiledPattern? _countedContext;
    private bool _countedAttributes;
    private bool _hasCount;
    private int _count;
    private Func<int>? _sizeProvider;

    /// <inheritdoc />
    public Func<int> SizeProvider => _sizeProvider ??= GetSize;

    /// <summary>Binds the source to the node a rule fires for.</summary>
    /// <param name="context">The compiled context of the rule.</param>
    /// <param name="node">The node the rule fires for.</param>
    internal void Begin(CompiledPattern context, in XPathNode node)
    {
        _context = context;
        _node = node;
    }

    /// <inheritdoc />
    public int GetSize()
    {
        var parent = _node.Parent();
        if (parent.IsEmpty() || _node.Kind == XdmNodeKind.Namespace)
        {
            return 1;
        }

        var attributes = _node.Kind == XdmNodeKind.Attribute;
        if (
            _hasCount
            && attributes == _countedAttributes
            && ReferenceEquals(_countedContext, _context)
            && _countedParent.IsSameNode(in parent)
        )
        {
            return _count;
        }

        var sibling = attributes ? parent.FirstAttribute() : parent.FirstChild();
        var count = 0;
        while (!sibling.IsEmpty())
        {
            // A sibling whose match fails is not selected by the context.
            if (matcher.Matches(_context!, run, in sibling, out var matched) == QueryStatus.Ok && matched)
            {
                count++;
            }

            sibling = attributes ? sibling.NextAttribute() : sibling.NextSibling();
        }

        _countedParent = parent;
        _countedContext = _context;
        _countedAttributes = attributes;
        _count = count;
        _hasCount = true;

        return count;
    }
}
