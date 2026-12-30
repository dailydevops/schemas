namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Paths;

/// <summary>
/// The state of one evaluation of a FLWOR expression, which the stages share: the items of the return clauses so far. The stages hold no
/// state, so a compiled query is safe for concurrent evaluation; a later stage that needs the whole tuple stream (<c>order by</c>) adds its buffer here.
/// </summary>
internal sealed class FlworRun
{
    /// <summary>Initializes a new instance of the <see cref="FlworRun"/> class.</summary>
    /// <param name="items">The list that collects the result; the owner disposes it.</param>
    public FlworRun(XdmItemList items) => Items = items;

    /// <summary>The items collected so far.</summary>
    public XdmItemList Items;

    /// <summary>The work that a stage defers to the end of the tuple stream (<c>order by</c> buffers the tuples and sorts them), or <see langword="null"/>; the first stage runs it once the stream has ended.</summary>
    public Action<XPathEvaluationContext>? EndOfStream;

    /// <summary>The state of the stage that defers work to the end of the stream; the evaluation clears it before it runs the deferred work, so the stages after that stage start with none.</summary>
    public object? StageState;

    /// <summary>Whether a <see langword="while"/> clause has ended the tuple stream: the stages that loop over tuples stop when it is set, and the evaluation clears it before it runs work that a stage deferred to the end of the stream.</summary>
    public bool Stopped;

    private Dictionary<FlworStage, long>? _counters;

    /// <summary>Counts one more tuple for a stage (<c>count</c>), so the stage itself holds no state and a compiled query stays safe for concurrent evaluation.</summary>
    /// <param name="stage">The stage that counts.</param>
    /// <returns>The number of tuples the stage has seen in this evaluation, this one included.</returns>
    public long NextCount(FlworStage stage)
    {
        _counters ??= [];
        _ = _counters.TryGetValue(stage, out var count);
        _counters[stage] = ++count;
        return count;
    }
}
