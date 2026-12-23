namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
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

    /// <summary>The state of the stage that defers work to the end of the stream.</summary>
    public object? StageState;
}
