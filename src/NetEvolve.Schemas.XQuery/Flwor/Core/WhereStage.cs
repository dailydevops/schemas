namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The <see langword="where"/> stage (XQuery 1.0, section 3.8.2): a tuple goes on when the effective boolean value of the condition is true; a value without one is the error FORG0006.</summary>
internal sealed class WhereStage : FlworStage
{
    private readonly ExecutableNode _condition;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="WhereStage"/> class.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="next">The stage after this one.</param>
    public WhereStage(ExecutableNode condition, FlworStage next)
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
    }
}
