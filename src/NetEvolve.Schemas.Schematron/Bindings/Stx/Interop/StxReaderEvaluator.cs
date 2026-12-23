namespace NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;

using System;
using System.Collections.Generic;
using System.Xml;
using NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>Drives rules from <see cref="XmlReader"/> events; memory is bounded by the nesting depth and the attributes of one element.</summary>
internal static class StxReaderEvaluator
{
    private const int KindCount = 6;

    /// <summary>Streams the reader and reports every node matched by a rule, in document order, rules in list order.</summary>
    /// <param name="reader">The reader, positioned before the content. The caller owns it.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="maxDepth">The deepest element nesting allowed.</param>
    /// <param name="maxAttributes">The most attributes (without namespace declarations) of one element allowed.</param>
    /// <param name="withPaths">Whether each hit carries the location path of its node, in the form of the document path.</param>
    /// <returns>The hits, produced lazily while the reader advances.</returns>
    /// <exception cref="StxLimitException">The instance exceeds <paramref name="maxDepth"/> or <paramref name="maxAttributes"/>, thrown while the hits are enumerated.</exception>
    internal static IEnumerable<StxRuleHit> Evaluate(
        XmlReader reader,
        IReadOnlyList<StxRule> rules,
        int maxDepth = int.MaxValue,
        int maxAttributes = int.MaxValue,
        bool withPaths = false
    )
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(rules);
        return EvaluateCore(reader, rules, maxDepth, maxAttributes, withPaths);
    }

    // ponytail: the string value of an element is not known at its start tag, so it is empty; position counts preceding siblings of the same kind. Buffer on demand once a test needs it.
    private static IEnumerable<StxRuleHit> EvaluateCore(
        XmlReader reader,
        IReadOnlyList<StxRule> rules,
        int maxDepth,
        int maxAttributes,
        bool withPaths
    )
    {
        var levels = new List<PathLevel> { new(string.Empty) };
        var chain = new List<StxNodeEvent>();
        var counters = new List<int[]> { new int[KindCount] };
        var lineInfo = reader as IXmlLineInfo;
        var noAttributes = new Dictionary<string, string>();
        var ordinal = 0;

        while (reader.Read())
        {
            var line = lineInfo?.LineNumber ?? 0;
            var column = lineInfo?.LinePosition ?? 0;
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    if (chain.Count >= maxDepth)
                    {
                        throw new StxLimitException(
                            CoreDiagnosticCodes.DepthLimitExceeded,
                            $"The element nesting exceeds {maxDepth}.",
                            line,
                            column
                        );
                    }

                    // The element keeps its attributes while it is open, so a predicate of an ancestor step can read them: bounded by the depth and the attribute limit.
                    var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
                    chain.Add(
                        new StxNodeEvent(
                            StxNodeKind.Element,
                            Prefix(reader),
                            reader.LocalName,
                            reader.NamespaceURI,
                            attributes
                        )
                    );
                    var attributeNodes =
                        new List<(StxNodeEvent Node, string Name, string Value, int Line, int Column, string Path)>();
                    var elementName = reader.Name;
                    var elementPath = withPaths
                        ? levels[levels.Count - 1].Element(reader.LocalName, reader.NamespaceURI)
                        : string.Empty;
                    var isEmpty = reader.IsEmptyElement;
                    if (reader.MoveToFirstAttribute())
                    {
                        do
                        {
                            // Namespace declarations are not attribute nodes.
                            if (reader.Prefix == "xmlns" || reader.Name == "xmlns")
                            {
                                continue;
                            }

                            if (attributeNodes.Count >= maxAttributes)
                            {
                                throw new StxLimitException(
                                    CoreDiagnosticCodes.AttributeLimitExceeded,
                                    $"An element has more than {maxAttributes} attributes.",
                                    line,
                                    column
                                );
                            }

                            attributes[StxAttributeKey.Of(reader.NamespaceURI, reader.LocalName)] = reader.Value;
                            attributeNodes.Add(
                                (
                                    new StxNodeEvent(
                                        StxNodeKind.Attribute,
                                        Prefix(reader),
                                        reader.LocalName,
                                        reader.NamespaceURI,
                                        value: reader.Value
                                    ),
                                    reader.Name,
                                    reader.Value,
                                    lineInfo?.LineNumber ?? 0,
                                    lineInfo?.LinePosition ?? 0,
                                    withPaths
                                        ? elementPath + PathLevel.Attribute(reader.LocalName, reader.NamespaceURI)
                                        : string.Empty
                                )
                            );
                        } while (reader.MoveToNextAttribute());

                        _ = reader.MoveToElement();
                    }

                    var position = Next(counters, StxNodeKind.Element);
                    foreach (
                        var hit in Fire(
                            rules,
                            ++ordinal,
                            chain,
                            StxNodeKind.Element,
                            elementName,
                            line,
                            column,
                            position,
                            string.Empty,
                            attributes,
                            elementPath
                        )
                    )
                    {
                        yield return hit;
                    }

                    var attributePosition = 0;
                    foreach (var (node, name, value, attributeLine, attributeColumn, attributePath) in attributeNodes)
                    {
                        chain.Add(node);
                        attributePosition++;
                        foreach (
                            var hit in Fire(
                                rules,
                                ++ordinal,
                                chain,
                                StxNodeKind.Attribute,
                                name,
                                attributeLine,
                                attributeColumn,
                                attributePosition,
                                value,
                                attributes,
                                attributePath
                            )
                        )
                        {
                            yield return hit;
                        }

                        chain.RemoveAt(chain.Count - 1);
                    }

                    if (isEmpty)
                    {
                        chain.RemoveAt(chain.Count - 1);
                    }
                    else
                    {
                        counters.Add(new int[KindCount]);
                        levels.Add(new PathLevel(elementPath));
                    }

                    break;
                case XmlNodeType.EndElement:
                    chain.RemoveAt(chain.Count - 1);
                    counters.RemoveAt(counters.Count - 1);
                    levels.RemoveAt(levels.Count - 1);
                    levels[levels.Count - 1].EndRun();
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Comment:
                case XmlNodeType.ProcessingInstruction:
                    var kind = reader.NodeType switch
                    {
                        XmlNodeType.Text => StxNodeKind.Text,
                        XmlNodeType.CDATA => StxNodeKind.Cdata,
                        XmlNodeType.Comment => StxNodeKind.Comment,
                        _ => StxNodeKind.ProcessingInstruction,
                    };
                    var target = kind == StxNodeKind.ProcessingInstruction ? reader.Name : string.Empty;
                    var nodePath = withPaths ? levels[levels.Count - 1].Leaf(kind, target) : string.Empty;
                    chain.Add(new StxNodeEvent(kind, localName: target.Length == 0 ? null : target));
                    foreach (
                        var hit in Fire(
                            rules,
                            ++ordinal,
                            chain,
                            kind,
                            target,
                            line,
                            column,
                            Next(counters, kind),
                            reader.Value,
                            noAttributes,
                            nodePath
                        )
                    )
                    {
                        yield return hit;
                    }

                    chain.RemoveAt(chain.Count - 1);
                    break;
                default:
                    // Whitespace, declarations and document types are not nodes of the streamed model; whitespace still belongs to the text node of the document path.
                    if (withPaths && reader.NodeType is XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace)
                    {
                        _ = levels[levels.Count - 1].Leaf(StxNodeKind.Text, string.Empty);
                    }

                    break;
            }
        }
    }

    // The open element as the document path counts its children: same-name siblings by expanded name, text runs, comments.
    private sealed class PathLevel(string path)
    {
        private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);
        private bool _inText;

        internal static string Attribute(string local, string ns) =>
            "/@*[local-name()=" + Literal(local) + " and namespace-uri()=" + Literal(ns) + "]";

        internal string Element(string local, string ns)
        {
            _inText = false;
            return path
                + "/*[local-name()="
                + Literal(local)
                + " and namespace-uri()="
                + Literal(ns)
                + "]["
                + Count("e" + ns + "\0" + local)
                + "]";
        }

        // Text, CDATA and whitespace in a row are one text node, as in the document model; the other kinds end the run.
        internal string Leaf(StxNodeKind kind, string target)
        {
            if (kind is StxNodeKind.Text or StxNodeKind.Cdata)
            {
                if (_inText)
                {
                    return path + "/text()[" + _counts["t"] + "]";
                }

                _inText = true;
                return path + "/text()[" + Count("t") + "]";
            }

            _inText = false;
            return kind == StxNodeKind.Comment
                ? path + "/comment()[" + Count("c") + "]"
                : path + "/processing-instruction(" + Literal(target) + ")[" + Count("p" + target) + "]";
        }

        internal void EndRun() => _inText = false;

        private int Count(string key)
        {
            _ = _counts.TryGetValue(key, out var count);
            _counts[key] = ++count;
            return count;
        }

        // A literal uses the quote that its text does not contain; XPath 1.0 has no escape.
        private static string Literal(string text) =>
            text.AsSpan().IndexOf('\'') >= 0 ? "\"" + text + "\"" : "'" + text + "'";
    }

    private static string? Prefix(XmlReader reader) => reader.Prefix.Length == 0 ? null : reader.Prefix;

    private static int Next(List<int[]> counters, StxNodeKind kind) => ++counters[counters.Count - 1][(int)kind];

    private static IEnumerable<StxRuleHit> Fire(
        IReadOnlyList<StxRule> rules,
        int node,
        List<StxNodeEvent> chain,
        StxNodeKind kind,
        string name,
        int line,
        int column,
        int position,
        string value,
        IReadOnlyDictionary<string, string> attributes,
        string path
    )
    {
        StxEvaluationContext? context = null;
        for (var i = 0; i < rules.Count; i++)
        {
            if (!StxPatternMatcher.IsMatch(rules[i].Context, chain))
            {
                continue;
            }

            bool? result = null;
            if (rules[i].Test is { } test)
            {
                context ??= new StxEvaluationContext(position, value, attributes);
                result = test.EvaluateBoolean(context);
            }

            yield return new StxRuleHit(i, kind, name, line, column, result, node, path);
        }
    }
}
