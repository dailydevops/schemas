namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The <see langword="return"/> stage (XQuery 1.0, section 3.8.4): the value of the expression is appended to the result for each tuple that reaches it, in tuple order.</summary>
internal sealed class ReturnStage : FlworStage
{
    private readonly ExecutableNode _expression;

    /// <summary>Initializes a new instance of the <see cref="ReturnStage"/> class.</summary>
    /// <param name="expression">The return expression.</param>
    /// <param name="location">The location reported when the result exceeds the sequence size limit.</param>
    public ReturnStage(ExecutableNode expression, SourceSpan location)
        : base(location) => _expression = expression;

    /// <inheritdoc />
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer) => _expression.MarkTailCalls(canDefer);

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run) =>
        run.Items.AddRange(_expression.Evaluate(context));
}
