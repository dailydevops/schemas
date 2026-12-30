#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Flwor.While;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The <see langword="while"/> stage (XQuery 4.0, "While Clause"): a tuple goes on when the effective boolean value of the condition is true; a value without one is the error FORG0006.
/// The first tuple for which it is false sets <see cref="FlworRun.Stopped"/>, which ends the loops of the stages before this one, so the tuples after it are neither produced nor charged to the
/// work budget. The stage holds no state, so a compiled query stays safe for concurrent evaluation.
/// </summary>
internal sealed class WhileStage : FlworStage
{
    private readonly ExecutableNode _condition;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="WhileStage"/> class.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="next">The stage after this one.</param>
    public WhileStage(ExecutableNode condition, FlworStage next)
        : base(default(SourceSpan))
    {
        _condition = condition;
        _next = next;
    }

    /// <inheritdoc />
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer) => _next.MarkTailCalls(canDefer);

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        if (_condition.EvaluateBoolean(context))
        {
            _next.Run(context, run);
        }
        else
        {
            run.Stopped = true;
        }
    }
}
