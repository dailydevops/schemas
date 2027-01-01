namespace NetEvolve.Schemas.XQuery.Api;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;

/// <summary>A compiled query: immutable, and safe to evaluate from many threads at once, each with a context of its own.</summary>
public sealed class XQueryExpression
{
    private readonly XQueryProgram _program;

    private XQueryExpression(XQueryProgram program, XQueryVersion version)
    {
        _program = program;
        Version = version;
    }

    /// <summary>Gets the query text.</summary>
    public string Source => _program.Source;

    /// <summary>Gets the language version.</summary>
    public XQueryVersion Version { get; }

    /// <summary>Compiles a query.</summary>
    /// <param name="query">The query text, a main module.</param>
    /// <param name="context">The static context, <see langword="null"/> for <see cref="XQueryStaticContext.Default"/>.</param>
    /// <param name="cancellationToken">Cancels the resolution of the modules.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException">The token is canceled.</exception>
    /// <exception cref="XQueryException">The query does not compile.</exception>
    public static XQueryExpression Compile(
        string query,
        XQueryStaticContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = TryCompile(query, context, cancellationToken);
        return result.Expression ?? throw new XQueryException(result.Diagnostic);
    }

    /// <summary>Compiles a query; never throws for errors of the query or its modules.</summary>
    /// <param name="query">The query text, a main module.</param>
    /// <param name="context">The static context, <see langword="null"/> for <see cref="XQueryStaticContext.Default"/>.</param>
    /// <param name="cancellationToken">Cancels the resolution of the modules.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException">The token is canceled.</exception>
    public static XQueryCompileResult TryCompile(
        string query,
        XQueryStaticContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        context ??= XQueryStaticContext.Default;
        var result = XQueryCompiler.TryCompile(
            query,
            context.Inner,
            context.ModuleResolver is { } resolver ? new TextModuleResolver(resolver, cancellationToken) : null,
            new XQueryModuleOptions(maxModuleCount: context.MaxModuleCount),
            context.Version,
            context.ModuleResolver,
            context.SchemaResolver is { } schemas
                ? new BoundSchemaResolver(schemas, cancellationToken, context.SchemaTypeValidator)
                : null
        );

        return result.Success
            ? new XQueryCompileResult(new XQueryExpression(result.Program!, context.Version), default)
            : new XQueryCompileResult(null, result.Diagnostic);
    }

    /// <summary>Evaluates the query.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The value, valid until the next evaluation on, or disposal of, the context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    /// <exception cref="OperationCanceledException">The token of the context is canceled.</exception>
    /// <exception cref="XQueryException">The evaluation fails.</exception>
    public XdmSequence Evaluate(XQueryEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            return _program.Evaluate(context.Inner);
        }
        catch (XPathException exception)
        {
            throw new XQueryException(exception);
        }
    }

    /// <summary>Evaluates the query; never throws for dynamic errors.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    /// <exception cref="OperationCanceledException">The token of the context is canceled.</exception>
    public XQueryResult TryEvaluate(XQueryEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            return new XQueryResult(XPathEvaluationStatus.Ok, _program.Evaluate(context.Inner), default);
        }
        catch (XPathException exception)
        {
            return new XQueryResult(XPathEvaluationStatus.Error, XdmSequence.Empty, exception.Diagnostic);
        }
    }
}
