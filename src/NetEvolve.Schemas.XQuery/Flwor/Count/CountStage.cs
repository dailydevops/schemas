namespace NetEvolve.Schemas.XQuery.Flwor.Count;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The <c>count</c> stage (XQuery 3.0, section 3.12.5): the variable takes the one-based position of each tuple that reaches the stage, and the stages after run
/// once for each. The counter lives in the state of the evaluation, not in the stage, so every evaluation starts at one.
/// </summary>
internal sealed class CountStage : FlworStage
{
    private readonly XPathQName _name;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="CountStage"/> class.</summary>
    /// <param name="name">The expanded name of the variable.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="location">The location of the clause.</param>
    public CountStage(XPathQName name, FlworStage next, SourceSpan location)
        : base(location)
    {
        _name = name;
        _next = next;
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        context.Charge(1);
        var variables = context.Variables;
        var shadowed = variables.TryGet(_name, out var previous);
        variables.Set(_name, XdmItem.FromInteger(run.NextCount(this)));
        try
        {
            _next.Run(context, run);
        }
        finally
        {
            Restore(variables, _name, shadowed, previous);
        }
    }
}
