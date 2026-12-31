namespace NetEvolve.Schemas.XQuery.Compilation;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>A compiled main module: immutable, compiled once, evaluated many times. Internal; the public API follows in its own work package.</summary>
internal sealed class XQueryProgram
{
    private readonly XPathExpression _expression;
    private readonly GlobalVariables _globals;
    private readonly UserFunctions? _hostScope;
    private readonly DynamicModuleSettings? _dynamic;

    internal XQueryProgram(
        XQueryMainModule module,
        string source,
        XPathExpression expression,
        GlobalVariables globals,
        UserFunctions? hostScope,
        DynamicModuleSettings? dynamic = null
    )
    {
        _hostScope = hostScope;
        _dynamic = dynamic;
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

        if (Module.Settings.DecimalFormats is { } formats)
        {
            context.ThrowIfDisposed();
            using var scope = DecimalFormatScope.Enter(context, formats);
            return EvaluateCore(context);
        }

        return EvaluateCore(context);
    }

    private XdmSequence EvaluateCore(XPathEvaluationContext context)
    {
        using var loading = EnterModuleLoading(context);
        using var language = new SchemaImportScope(context);
        if (_globals.IsEmpty && _hostScope is null)
        {
            return _expression.Evaluate(context);
        }

        context.ThrowIfDisposed();
        using var hosts = EnterHostVariables(context);
        if (_globals.IsEmpty)
        {
            return _expression.Evaluate(context);
        }

        var run = new GlobalVariableRun(_globals, context);
        using var scope = run.Enter();
        return _expression.Evaluate(context);
    }

    // A program compiled with a resolver lets fn:load-xquery-module reach it for the span of the evaluation; the loader is the state of this evaluation only, and
    // the provider that the context had before is put back, so a context never keeps the resolver of a program that ran on it.
    private ModuleLoadingScope EnterModuleLoading(XPathEvaluationContext context) =>
        _dynamic is { } settings
            ? new ModuleLoadingScope(context, new XQueryModuleLoader(settings, _globals.Variables.Count))
            : default;

    // The functions of the modules read the variables of the host as they were when the evaluation started; all modules of a program share one list of them.
    private HostVariableSnapshot.Scope EnterHostVariables(XPathEvaluationContext context) =>
        _hostScope is { } functions ? functions.EnterHostVariables(context) : default;

    // An XQuery query cannot import a schema, which fn:system-properties reports; the context gets its own value back afterwards.
    private readonly struct SchemaImportScope : IDisposable
    {
        private readonly XPathEvaluationContext _context;
        private readonly bool _previous;

        public SchemaImportScope(XPathEvaluationContext context)
        {
            _context = context;
            _previous = context.SchemaImportRejected;
            context.SchemaImportRejected = true;
        }

        public void Dispose() => _context.SchemaImportRejected = _previous;
    }

    /// <summary>Evaluates the query; never throws for dynamic errors.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public XPathResult TryEvaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Module.Settings.DecimalFormats is { } formats)
        {
            context.ThrowIfDisposed();
            using var scope = DecimalFormatScope.Enter(context, formats);
            return TryEvaluateCore(context);
        }

        return TryEvaluateCore(context);
    }

    private XPathResult TryEvaluateCore(XPathEvaluationContext context)
    {
        using var loading = EnterModuleLoading(context);
        using var language = new SchemaImportScope(context);
        if (_globals.IsEmpty && _hostScope is null)
        {
            return _expression.TryEvaluate(context);
        }

        context.ThrowIfDisposed();
        using var hosts = EnterHostVariables(context);
        if (_globals.IsEmpty)
        {
            return _expression.TryEvaluate(context);
        }

        var run = new GlobalVariableRun(_globals, context);

        // Entering the run computes the initial context item, which can fail like any evaluation.
        GlobalVariableRun.Scope scope;
        try
        {
            scope = run.Enter();
        }
        catch (XPathException failure)
        {
            return new XPathResult(XPathEvaluationStatus.Error, XdmSequence.Empty, failure.Diagnostic);
        }

        using (scope)
        {
            return _expression.TryEvaluate(context);
        }
    }
}
