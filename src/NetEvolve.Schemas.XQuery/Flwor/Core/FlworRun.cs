namespace NetEvolve.Schemas.XQuery.Flwor.Core;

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
}
