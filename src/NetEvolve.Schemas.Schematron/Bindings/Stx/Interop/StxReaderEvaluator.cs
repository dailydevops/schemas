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
    /// <returns>The hits, produced lazily while the reader advances.</returns>
    /// <exception cref="StxLimitException">The instance exceeds <paramref name="maxDepth"/> or <paramref name="maxAttributes"/>, thrown while the hits are enumerated.</exception>
    internal static IEnumerable<StxRuleHit> Evaluate(
        XmlReader reader,
        IReadOnlyList<StxRule> rules,
        int maxDepth = int.MaxValue,
        int maxAttributes = int.MaxValue
    )
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(rules);
        return EvaluateCore(reader, rules, maxDepth, maxAttributes);
    }

    // ponytail: the string value of an element is not known at its start tag, so it is empty; position counts preceding siblings of the same kind. Buffer on demand once a test needs it.
    private static IEnumerable<StxRuleHit> EvaluateCore(
        XmlReader reader,
        IReadOnlyList<StxRule> rules,
        int maxDepth,
        int maxAttributes
    )
    {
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

                    chain.Add(new StxNodeEvent(StxNodeKind.Element, Prefix(reader), reader.LocalName));
                    var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
                    var attributeNodes =
                        new List<(StxNodeEvent Node, string Name, string Value, int Line, int Column)>();
                    var elementName = reader.Name;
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

                            attributes[reader.Name] = reader.Value;
                            attributeNodes.Add(
                                (
                                    new StxNodeEvent(StxNodeKind.Attribute, Prefix(reader), reader.LocalName),
                                    reader.Name,
                                    reader.Value,
                                    lineInfo?.LineNumber ?? 0,
                                    lineInfo?.LinePosition ?? 0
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
                            attributes
                        )
                    )
                    {
                        yield return hit;
                    }

                    var attributePosition = 0;
                    foreach (var (node, name, value, attributeLine, attributeColumn) in attributeNodes)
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
                                attributes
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
                    }

                    break;
                case XmlNodeType.EndElement:
                    chain.RemoveAt(chain.Count - 1);
                    counters.RemoveAt(counters.Count - 1);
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
                            noAttributes
                        )
                    )
                    {
                        yield return hit;
                    }

                    chain.RemoveAt(chain.Count - 1);
                    break;
                default:
                    // Whitespace, declarations and document types are not nodes of the streamed model.
                    break;
            }
        }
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
        IReadOnlyDictionary<string, string> attributes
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

            yield return new StxRuleHit(i, kind, name, line, column, result, node);
        }
    }
}
