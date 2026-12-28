namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Regexp;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>regexp:match</c> of the EXSLT Regular Expressions module: the matches as a node set of <c>match</c> elements in a new tree.
/// Without the flag <c>g</c> the first match gives its whole text and then one element per parenthesized group (an empty element for a
/// group that did not take part), with the flag every match gives one element with its whole text. No match is the empty node set.
/// </summary>
/// <remarks>Limitations: see <see cref="ExsltRegexpPattern"/>. The elements are returned as nodes of a fresh document, not as a result tree fragment.</remarks>
internal sealed class ExsltRegexpMatchFunction : XPathFunction
{
    private static readonly XPathParameterType Argument = new(XPathItemType.String, Occurrence.ZeroOrOne);

    private ExsltRegexpMatchFunction()
        : base(ExsltRegexp.Name("match"), 2, 3, [Argument, Argument, Argument]) { }

    internal static ExsltRegexpMatchFunction[] Create() => [new()];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments.ToArray();
        var input = ExsltRegexpPattern.Text(arguments, 0);
        var operations = ExsltRegexpPattern.Compile(
            ExsltRegexpPattern.Text(arguments, 1),
            ExsltRegexpPattern.Text(arguments, 2),
            out var global
        );

        using var builder = new XmlTreeBuilder();
        builder.StartDocument(default);
        var name = builder.Names.Intern(ReadOnlySpan<char>.Empty, "match".AsSpan(), ReadOnlySpan<char>.Empty);
        var count = 0;
        var matches = operations.EnumerateMatches(input.AsSpan());
        try
        {
            while (matches.MoveNext())
            {
                var match = matches.Current;
                var last = global ? 0 : match.GroupCount;
                for (var group = 0; group <= last; group++)
                {
                    Emit(builder, name, match.TryGetGroup(group, out _) ? match.GetGroupText(group) : default);
                    count++;
                }

                if (!global)
                {
                    break;
                }
            }

            if (matches.IsAborted)
            {
                throw RegexErrors.StepCeiling();
            }
        }
        finally
        {
            matches.Dispose();
        }

        if (count == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        builder.EndDocument();
        var items = new List<XdmItem>(count);
        for (var child = builder.Complete().Document.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            items.Add(XdmItem.FromNode(new XPathNode(child)));
        }

        invocation.Result = XdmSequence.FromOwnedArray(items.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    private static void Emit(XmlTreeBuilder builder, XmlName name, ReadOnlySpan<char> text)
    {
        builder.StartElement(name, default);
        builder.EndAttributes();
        if (!text.IsEmpty)
        {
            builder.Text(text, XmlTextKind.Text);
        }

        builder.EndElement(name);
    }
}
