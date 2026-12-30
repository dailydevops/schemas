namespace NetEvolve.Schemas.XQuery.Flwor.Trace;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flow.TryCatch;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The <c>trace</c> stage (XQuery 4.0, "Trace Clause"): for each tuple it evaluates the expression and passes the value, with an empty label as <c>fn:trace#1</c> does, to the trace hook of the host
/// (<see cref="NetEvolve.Schemas.XPath.Abstractions.XPathHostSlots.Trace"/>) when one is set; the tuple goes on unchanged. A dynamic error of the expression does not fail the FLWOR expression: it goes to the same hook, with the code and the message of the error as
/// the label and the empty sequence as the value, and the tuple goes on. An error of the engine (a limit) and an exception of the hook are not caught.
/// </summary>
internal sealed class TraceStage : FlworStage
{
    private readonly ExecutableNode _value;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="TraceStage"/> class.</summary>
    /// <param name="value">The expression whose value is traced.</param>
    /// <param name="next">The stage after this one.</param>
    public TraceStage(ExecutableNode value, FlworStage next)
        : base(default(SourceSpan))
    {
        _value = value;
        _next = next;
    }

    /// <inheritdoc />
    /// <remarks>Only the stages after this one are marked: a deferred call in the traced expression would run outside the guard of its errors.</remarks>
    public override void MarkTailCalls(Predicate<XPathFunction> canDefer) => _next.MarkTailCalls(canDefer);

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        var focus = context.Focus;
        var value = default(XdmSequence);
        string? failure = null;
        try
        {
            value = _value.Evaluate(context);
        }
        catch (XPathException exception) when (TryCatchNode.IsCaught(exception))
        {
            failure = exception.Diagnostic.Code + ": " + exception.Diagnostic.Message;
        }

        // The report is outside the guard, so an exception of the hook is not taken for an error of the expression.
        if (failure is null)
        {
            context.Host.Trace?.Invoke(string.Empty, value);
        }
        else
        {
            context.RestoreFocus(in focus);
            context.Host.Trace?.Invoke(failure, XdmSequence.Empty);
        }

        _next.Run(context, run);
    }
}
