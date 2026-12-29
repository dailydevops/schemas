namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// A fold over a streamed selection (#2509): <c>count</c>, <c>sum</c>, <c>avg</c>, <c>min</c>, <c>max</c>, <c>exists</c>,
/// <c>empty</c>, or <c>head</c> as the whole select of <c>xsl:sequence</c> or <c>xsl:value-of</c>. Local variables hold the
/// intermediate values; XPath expressions fold each burst into them, so types and errors are those of the functions themselves.
/// <c>exists</c>, <c>empty</c>, and <c>head</c> stop reading at the first item.
/// </summary>
internal sealed class XsltStreamedFoldExecutable : XsltExecutable, IXsltStreamedLoop, IXsltLocalSlots
{
    private readonly (int Slot, QueryExpression Initial, QueryExpression Step)[] _accumulators;
    private readonly QueryExpression? _done;
    private readonly XsltExecutable _result;

    private XsltStreamedFoldExecutable(
        (int Slot, QueryExpression Initial, QueryExpression Step)[] accumulators,
        QueryExpression? done,
        XsltExecutable result,
        int slotEnd
    )
    {
        _accumulators = accumulators;
        _done = done;
        _result = result;
        SlotEnd = slotEnd;
    }

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <summary>Compiles the fold of the only instruction of a streamed source, when it is one.</summary>
    /// <param name="context">The compile context of the <c>xsl:source-document</c> element.</param>
    /// <param name="instruction">The <c>xsl:sequence</c> or <c>xsl:value-of</c> element.</param>
    /// <param name="depth">The depth of the elements of a burst.</param>
    /// <returns>The fold, or <see langword="null"/>.</returns>
    internal static XsltStreamedFoldExecutable? TryCreate(
        XsltCompileContext context,
        XPathNode instruction,
        out int depth
    )
    {
        depth = 0;
        var isValueOf = XsltElementReader.IsXslt(instruction.Node, "value-of");
        if (
            !(isValueOf || XsltElementReader.IsXslt(instruction.Node, "sequence"))
            || !XsltElementReader.TryGetAttribute(instruction, "select", out var select)
            // Any further attribute could change what the select means. An instruction without any attribute has no first one.
            || !instruction.Node.FirstAttribute.NextAttribute.IsEmpty
            || !StreamabilityAnalyzer.TryGetFold(select, out var name, out var path)
            || !StreamabilityAnalyzer.TryGetBurstDepth(path, out depth, allowAttribute: true)
        )
        {
            return null;
        }

        var slot = context.Scope.VariableNames.Count;
        var names = new List<string>(context.Scope.VariableNames) { "streamed-fold.a", "streamed-fold.n" };
        var outer = context.Scope;
        var scope = new QueryStaticScope(
            outer.Namespaces,
            names,
            outer.BaseUri,
            outer.Edition,
            defaultElementNamespace: outer.DefaultElementNamespace,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        const string A = "$streamed-fold.a";
        const string N = "$streamed-fold.n";
        var (initial, step, result) = name switch
        {
            "count" => ("0", $"{A} + count(({path}))", A),
            // The empty second argument keeps the sum of no items empty until the end, whose default is 0.
            "sum" => ("()", $"sum(({A}, ({path})), ())", $"sum({A})"),
            "avg" => ("()", $"sum(({A}, ({path})), ())", $"{A} div {N}"),
            "min" or "max" => ("()", $"{name}(({A}, ({path})))", A),
            "head" => ("()", $"subsequence(({A}, ({path})), 1, 1)", A),
            _ => ("()", $"subsequence(({A}, ({path})), 1, 1)", $"{name}({A})"),
        };

        var ok = true;
        var accumulators = new List<(int, QueryExpression, QueryExpression)>
        {
            (slot, Compile(initial), Compile(step)),
        };
        if (name == "avg")
        {
            accumulators.Add((slot + 1, Compile("0"), Compile($"{N} + count(({path}))")));
        }

        var done = name is "exists" or "empty" or "head" ? Compile($"exists({A})") : null;
        var value = Compile(result);
        if (!ok)
        {
            return null;
        }

        var location = XsltElementResolver.LocationOf(instruction, null);
        return new XsltStreamedFoldExecutable(
            [.. accumulators],
            done,
            isValueOf
                ? new XsltValueOfExecutable(value, null, " ", null, location, slot + 2)
                : new XsltSequenceExecutable(value),
            slot + 2
        );

        QueryExpression Compile(string text)
        {
            // A failure is not a problem of the stylesheet: the tree evaluation stays.
            ok &= context.Binding!.TryCompile(text, QueryExpressionKind.Value, scope, out var expression, out _);
            return expression;
        }
    }

    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document)
    {
        foreach (var (slot, initial, _) in _accumulators)
        {
            if (frame.Run.TryBindVariable(slot, initial, frame.Focus) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        while (document.MoveNext(out var burst))
        {
            foreach (var (slot, _, step) in _accumulators)
            {
                if (frame.Run.TryBindVariable(slot, step, burst) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            if (_done is null)
            {
                continue;
            }

            if (frame.Run.TryEvaluateBoolean(_done, burst, out var done) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (done)
            {
                break;
            }
        }

        return document.Failed ? QueryStatus.Problem : _result.TryExecute(frame, sink);
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink) =>
        throw new InvalidOperationException("A streamed fold runs over a streamed document only.");
}
