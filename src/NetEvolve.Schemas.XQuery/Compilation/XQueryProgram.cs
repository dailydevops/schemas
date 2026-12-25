namespace NetEvolve.Schemas.XQuery.Compilation;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>A compiled main module: immutable, compiled once, evaluated many times. Internal; the public API follows in its own work package.</summary>
internal sealed class XQueryProgram
{
    private readonly XPathExpression _expression;
    private readonly GlobalVariables _globals;

    internal XQueryProgram(XQueryMainModule module, string source, XPathExpression expression, GlobalVariables globals)
    {
        Module = module;
        Source = source;
        _expression = expression;
        _globals = globals;
    }

    /// <summary>Gets the parsed module.</summary>
    public XQueryMainModule Module { get; }

    /// <summary>Gets the query text.</summary>
    public string Source { get; }

    /// <summary>Evaluates the query.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The value, valid until the next evaluation on, or disposal of, the context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">The evaluation fails.</exception>
    public XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_globals.IsEmpty)
        {
            return _expression.Evaluate(context);
        }

        context.ThrowIfDisposed();
        var run = new GlobalVariableRun(_globals, context);
        using var scope = run.Enter();
        return _expression.Evaluate(context);
    }

    /// <summary>Evaluates the query; never throws for dynamic errors.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public XPathResult TryEvaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_globals.IsEmpty)
        {
            return _expression.TryEvaluate(context);
        }

        context.ThrowIfDisposed();
        var run = new GlobalVariableRun(_globals, context);
        using var scope = run.Enter();
        return _expression.TryEvaluate(context);
    }
}
