namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// Reads the one derivation that <see cref="IxmlEarley"/> kept and writes it as XML text: elements for the marked nonterminals, attributes
/// collected before the content, and the text of the characters that are not hidden. The walk and the write use explicit stacks, so the depth of the
/// derivation costs memory but no call stack; the depth of the elements is bounded by <see cref="MaxDepth"/>.
/// </summary>
internal sealed class IxmlResultBuilder
{
    /// <summary>The deepest nesting of elements that a result may have.</summary>
    internal const int MaxDepth = 250;

    /// <summary>The most nonterminal nodes that one result may unfold to. The chart shares completed items, so a small chart can stand for a derivation that is exponentially large; the count stops the unfolding.</summary>
    internal const int MaxNodes = 500_000;

    /// <summary>The most steps that one walk over the derivation may take.</summary>
    internal const long MaxSteps = 5_000_000;

    private const int ChargeBatch = 1024;

    private readonly IxmlProgram _program;
    private readonly IxmlEarley _chart;
    private readonly int[] _input;
    private readonly XPathEvaluationContext _context;
    private readonly long _maxCharacters;
    private readonly Stack<Frame> _frames = new();
    private int _nodes;
    private long _steps;
    private long _uncharged;
    private long _characters;

    private IxmlResultBuilder(IxmlProgram program, IxmlEarley chart, int[] input, XPathEvaluationContext context)
    {
        _program = program;
        _chart = chart;
        _input = input;
        _context = context;
        _maxCharacters = context.Limits.MaxStringLength;
    }

    /// <summary>Writes the derivation as an XML document text.</summary>
    /// <param name="program">The program.</param>
    /// <param name="chart">The chart of a successful recognition.</param>
    /// <param name="input">The input code points.</param>
    /// <param name="root">The completed item of the start nonterminal.</param>
    /// <param name="context">The evaluation context, which supplies the string limit.</param>
    /// <returns>The XML text.</returns>
    /// <exception cref="IxmlOutputException">The derivation is not well-formed XML: an attribute is duplicated, a name or a character is not allowed, or the result is not one element.</exception>
    /// <exception cref="Errors.XPathException">The result is deeper or longer than the limits allow.</exception>
    internal static string Build(
        IxmlProgram program,
        IxmlEarley chart,
        int[] input,
        int root,
        XPathEvaluationContext context
    )
    {
        var builder = new IxmlResultBuilder(program, chart, input, context);
        var holder = new Element(null);
        var ambiguous = false;
        try
        {
            builder.Push(root, program.Roles[0], holder, null, 0, ref ambiguous);
            builder.Walk(ref ambiguous);
        }
        finally
        {
            if (builder._uncharged > 0)
            {
                context.Charge(builder._uncharged);
            }
        }

        return Write(holder, ambiguous, context.Limits.MaxStringLength);
    }

    private void Walk(ref bool ambiguous)
    {
        while (_frames.Count > 0)
        {
            var frame = _frames.Peek();
            if (frame.Next == frame.Rhs.Length)
            {
                _ = _frames.Pop();
                continue;
            }

            Step();
            var index = frame.Next++;
            var symbol = frame.Rhs[index];
            if (symbol.IsTerminal)
            {
                if (symbol.Role == IxmlRole.Show)
                {
                    var point = _input[frame.Positions[index]];
                    if (point is >= 0xD800 and <= 0xDFFF)
                    {
                        throw new IxmlOutputException("The input holds an unpaired surrogate");
                    }

                    Emit(frame, char.ConvertFromUtf32(point));
                }
            }
            else if (symbol.Role == IxmlRole.Insertion)
            {
                Emit(frame, _program.Insertions[symbol.Id]!);
            }
            else
            {
                Push(
                    frame.Children[index],
                    symbol.Role,
                    frame.Target,
                    frame.AttributeValue,
                    frame.Depth,
                    ref ambiguous
                );
            }
        }
    }

    // Every step of the walk is charged to the work budget and counted, because the walk can be far longer than the chart that it reads.
    private void Step()
    {
        if (++_steps > MaxSteps)
        {
            throw IxmlErrors.Limit("result work of " + MaxSteps.ToString(CultureInfo.InvariantCulture) + " steps");
        }

        if (++_uncharged >= ChargeBatch)
        {
            _context.Charge(_uncharged);
            _uncharged = 0;
        }
    }

    // The output is counted as it is produced, so insertions cannot build text that is longer than a string may be.
    private void Emit(Frame frame, string text)
    {
        _characters += text.Length;
        if (_characters > _maxCharacters)
        {
            throw IxmlErrors.Limit("result length of " + _maxCharacters.ToString(CultureInfo.InvariantCulture));
        }

        frame.AppendText(text);
    }

    private void Push(int item, IxmlRole role, Element target, StringBuilder? attribute, int depth, ref bool ambiguous)
    {
        if (++_nodes > MaxNodes)
        {
            throw IxmlErrors.Limit("result size of " + MaxNodes.ToString(CultureInfo.InvariantCulture) + " nodes");
        }

        Step();
        var program = _program;
        ambiguous |= _chart.IsAmbiguous(item);
        var production = _chart.ProductionOf(item);
        var rhs = program.Rhs[production];
        var children = new int[rhs.Length];
        var positions = new int[rhs.Length];
        var current = item;
        for (var j = rhs.Length - 1; j >= 0; j--)
        {
            ambiguous |= _chart.IsAmbiguous(current);
            children[j] = _chart.ChildOf(current);
            positions[j] = _chart.PositionOf(current) - 1;
            current = _chart.PreviousOf(current);
        }

        // Inside an attribute only the text counts; elements and attributes there are flattened.
        if (attribute is not null && role is IxmlRole.Element or IxmlRole.Attribute)
        {
            role = IxmlRole.Hidden;
        }

        var name = program.Names[program.Lhs[production]];
        switch (role)
        {
            case IxmlRole.Element:
                if (depth + 1 > MaxDepth)
                {
                    throw IxmlErrors.Limit("result depth of " + MaxDepth.ToString(CultureInfo.InvariantCulture));
                }

                var element = new Element(name);
                target.Content.Add(element);
                _frames.Push(new Frame(rhs, children, positions, element, null, depth + 1));
                break;
            case IxmlRole.Attribute:
                var value = new StringBuilder();
                target.Attributes.Add((name, value));
                _frames.Push(new Frame(rhs, children, positions, target, value, depth));
                break;
            default:
                _frames.Push(new Frame(rhs, children, positions, target, attribute, depth));
                break;
        }
    }

    private static string Write(Element holder, bool ambiguous, long maxLength)
    {
        // The document holds exactly one element and nothing else.
        Element? root = null;
        foreach (var content in holder.Content)
        {
            if (content is Element element && root is null)
            {
                root = element;
            }
            else
            {
                throw new IxmlOutputException(
                    content is StringBuilder
                        ? "The result holds text outside of an element"
                        : "The result holds more than one element"
                );
            }
        }

        if (holder.Attributes.Count > 0)
        {
            throw new IxmlOutputException("The start rule is an attribute");
        }

        if (root is null)
        {
            throw new IxmlOutputException("The result holds no element");
        }

        var xml = new StringBuilder();
        var verified = new HashSet<string>(System.StringComparer.Ordinal);
        var open = new Stack<(Element Element, int Next)>();
        StartElement(xml, root, ambiguous, verified);
        open.Push((root, 0));
        while (open.Count > 0)
        {
            var (element, next) = open.Pop();
            if (xml.Length > maxLength)
            {
                throw IxmlErrors.Limit("result length of " + maxLength.ToString(CultureInfo.InvariantCulture));
            }

            if (next == element.Content.Count)
            {
                if (element.Content.Count > 0)
                {
                    _ = xml.Append("</").Append(element.Name).Append('>');
                }

                continue;
            }

            open.Push((element, next + 1));
            if (element.Content[next] is Element child)
            {
                StartElement(xml, child, false, verified);
                open.Push((child, 0));
            }
            else
            {
                IxmlXmlText.Escape(xml, ((StringBuilder)element.Content[next]).ToString(), attribute: false);
            }
        }

        return xml.ToString();
    }

    private static void StartElement(StringBuilder xml, Element element, bool ambiguous, HashSet<string> verified)
    {
        Verify(element.Name!, verified);
        _ = xml.Append('<').Append(element.Name);
        if (ambiguous)
        {
            _ = xml.Append(" xmlns:ixml=\"").Append(IxmlXmlText.Namespace).Append("\" ixml:state=\"ambiguous\"");
        }

        var seen = element.Attributes.Count > 1 ? new HashSet<string>(System.StringComparer.Ordinal) : null;
        foreach (var (name, value) in element.Attributes)
        {
            Verify(name, verified);
            if (string.Equals(name, "xmlns", StringComparison.Ordinal))
            {
                throw new IxmlOutputException("An attribute named xmlns is not allowed");
            }

            if (seen is not null && !seen.Add(name))
            {
                throw new IxmlOutputException("The attribute '" + name + "' occurs twice on one element");
            }

            _ = xml.Append(' ').Append(name).Append("=\"");
            IxmlXmlText.Escape(xml, value.ToString(), attribute: true);
            _ = xml.Append('"');
        }

        _ = xml.Append(element.Content.Count == 0 ? "/>" : ">");
    }

    private static void Verify(string name, HashSet<string> verified)
    {
        if (!verified.Contains(name))
        {
            _ = IxmlXmlText.CheckName(name);
            _ = verified.Add(name);
        }
    }

    private sealed class Element(string? name)
    {
        internal string? Name { get; } = name;

        internal List<(string Name, StringBuilder Value)> Attributes { get; } = [];

        // Elements and runs of text, in order.
        internal List<object> Content { get; } = [];

        internal void AppendText(string text)
        {
            if (text.Length == 0)
            {
                return;
            }

            if (Content.Count > 0 && Content[Content.Count - 1] is StringBuilder last)
            {
                _ = last.Append(text);
            }
            else
            {
                Content.Add(new StringBuilder(text));
            }
        }
    }

    private sealed class Frame(
        IxmlSymbol[] rhs,
        int[] children,
        int[] positions,
        Element target,
        StringBuilder? attributeValue,
        int depth
    )
    {
        internal IxmlSymbol[] Rhs { get; } = rhs;

        internal int[] Children { get; } = children;

        internal int[] Positions { get; } = positions;

        internal Element Target { get; } = target;

        internal StringBuilder? AttributeValue { get; } = attributeValue;

        internal int Depth { get; } = depth;

        internal int Next { get; set; }

        internal void AppendText(string text)
        {
            if (AttributeValue is not null)
            {
                _ = AttributeValue.Append(text);
            }
            else
            {
                Target.AppendText(text);
            }
        }
    }
}
