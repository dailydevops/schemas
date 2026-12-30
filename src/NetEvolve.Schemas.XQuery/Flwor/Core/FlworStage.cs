namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One stage of the tuple stream of a FLWOR expression (XQuery 1.0, section 3.8): a clause that, for each tuple it receives, passes zero or
/// more tuples on to the stage after it, the last stage being the return clause. A tuple is the variables bound in the evaluation context
/// while the stages after run; a binding stage puts back what it shadowed when it ends, by completion or by an error.
/// </summary>
/// <remarks>
/// The first stage of an expression is the executable node of the whole expression: its <see cref="Evaluate"/> runs the stream and returns
/// what the return clauses produced, in tuple order. The result is collected eagerly, bounded by the sequence size limit of the evaluation.
/// </remarks>
internal abstract class FlworStage : ExecutableNode
{
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="FlworStage"/> class.</summary>
    /// <param name="location">The location reported when the result exceeds the sequence size limit.</param>
    protected FlworStage(SourceSpan location) => _location = location;

    /// <inheritdoc />
    /// <exception cref="XPathException">The result has more items than the sequence size limit, the work budget is spent, or an expression raises an error.</exception>
    /// <exception cref="OperationCanceledException">The cancellation token of the context is cancelled.</exception>
    public sealed override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var run = new FlworRun(new XdmItemList(context.Limits.MaxSequenceSize, _location));
        try
        {
            Run(context, run);

            // A stage that sorts passes its tuples on from here, and a sort after it defers its own work in turn, so the loop runs until none is left.
            while (run.EndOfStream is { } endOfStream)
            {
                run.EndOfStream = null;
                run.StageState = null;

                // A `while` clause ends the stream that fed it; the tuples that a later stage buffered are a stream of their own.
                run.Stopped = false;
                endOfStream(context);
            }

            return run.Items.ToSequence();
        }
        finally
        {
            // A stage that buffers tuples hands its state over to the work it defers; one that fails before still owns pooled memory.
            (run.StageState as IDisposable)?.Dispose();
            run.Items.Dispose();
        }
    }

    /// <summary>Runs this stage and, for each tuple it passes on, the stages after it.</summary>
    /// <param name="context">The evaluation context, with the variables of the tuple bound.</param>
    /// <param name="run">The state of the evaluation.</param>
    internal abstract void Run(XPathEvaluationContext context, FlworRun run);

    /// <summary>Puts a variable back to the value it had before a stage bound it.</summary>
    /// <param name="variables">The variables of the evaluation.</param>
    /// <param name="name">The variable name.</param>
    /// <param name="shadowed">Whether the variable was bound before.</param>
    /// <param name="previous">The value it had.</param>
    protected static void Restore(XPathVariables variables, XPathQName name, bool shadowed, XdmSequence previous)
    {
        if (shadowed)
        {
            variables.Set(name, previous);
        }
        else
        {
            variables.Remove(name);
        }
    }
}
