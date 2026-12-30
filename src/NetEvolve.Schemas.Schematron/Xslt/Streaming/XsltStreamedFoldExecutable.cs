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
internal sealed class XsltStreamedFoldExecutable : XsltExecutable, IXsltStreamedLoop, IXsltStreamedPush, IXsltLocalSlots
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

    /// <summary>Whether the instruction is the fold of a path of child elements: its function, its path, and the depth of its bursts.</summary>
    /// <param name="instruction">The <c>xsl:sequence</c> or <c>xsl:value-of</c> element.</param>
    /// <param name="isValueOf">Whether the instruction is <c>xsl:value-of</c>.</param>
    /// <param name="name">The local name of the function.</param>
    /// <param name="path">The argument of the function.</param>
    /// <param name="depth">The depth of the elements of a burst.</param>
    internal static bool TryParse(
        XPathNode instruction,
        out bool isValueOf,
        out string name,
        out string path,
        out int depth
    )
    {
        depth = 0;
        name = path = string.Empty;
        isValueOf = XsltElementReader.IsXslt(instruction.Node, "value-of");
        return (isValueOf || XsltElementReader.IsXslt(instruction.Node, "sequence"))
            && XsltElementReader.TryGetAttribute(instruction, "select", out var select)
            // Any further attribute could change what the select means. An instruction without any attribute has no first one.
            && instruction.Node.FirstAttribute.NextAttribute.IsEmpty
            && StreamabilityAnalyzer.TryGetFold(select, out name, out path)
            && StreamabilityAnalyzer.TryGetBurstDepth(path, out depth, allowAttribute: true);
    }

    /// <summary>Compiles the fold of the only instruction of a streamed source, when it is one.</summary>
    /// <param name="context">The compile context of the <c>xsl:source-document</c> element.</param>
    /// <param name="instruction">The <c>xsl:sequence</c> or <c>xsl:value-of</c> element.</param>
    /// <param name="depth">The depth of the elements of a burst.</param>
    /// <param name="firstFreeSlot">The first slot that the fold may bind, when its siblings bind slots as well.</param>
    /// <returns>The fold, or <see langword="null"/>.</returns>
    internal static XsltStreamedFoldExecutable? TryCreate(
        XsltCompileContext context,
        XPathNode instruction,
        out int depth,
        int firstFreeSlot = 0
    )
    {
        if (!TryParse(instruction, out var isValueOf, out var name, out var path, out depth))
        {
            return null;
        }

        // The slots of the folds of one xsl:fork are live at the same time, and the bodies of its groups bind slots in between.
        var names = new List<string>(context.Scope.VariableNames);
        while (names.Count < firstFreeSlot)
        {
            names.Add("streamed-fold.skipped");
        }

        var slot = names.Count;
        names.Add("streamed-fold.a");
        names.Add("streamed-fold.n");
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
    public int PushSlotEnd => SlotEnd;

    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document) =>
        XsltStreamedPush.Drive(this, frame, sink, document);

    /// <inheritdoc />
    public QueryStatus Start(XsltFrame frame, ISequenceSink sink, out IXsltStreamedPass pass)
    {
        pass = new Pass(this, frame, sink);
        foreach (var (slot, initial, _) in _accumulators)
        {
            if (frame.Run.TryBindVariable(slot, initial, frame.Focus) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    private sealed class Pass(XsltStreamedFoldExecutable fold, XsltFrame frame, ISequenceSink sink) : IXsltStreamedPass
    {
        public bool IsDone { get; private set; }

        public QueryStatus Accept(in QueryFocus burst)
        {
            foreach (var (slot, _, step) in fold._accumulators)
            {
                if (frame.Run.TryBindVariable(slot, step, burst) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            if (fold._done is null)
            {
                return QueryStatus.Ok;
            }

            var status = frame.Run.TryEvaluateBoolean(fold._done, burst, out var done);
            IsDone = done;
            return status;
        }

        public QueryStatus Finish() => fold._result.TryExecute(frame, sink);
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink) =>
        throw new InvalidOperationException("A streamed fold runs over a streamed document only.");
}
