namespace NetEvolve.Schemas.XQuery.Api;

using System.Threading;

/// <summary>An <see cref="IXQuerySchemaResolver"/> bound to the token of one compilation, so that the compiler passes a single value.</summary>
internal sealed class BoundSchemaResolver
{
    private readonly IXQuerySchemaResolver _resolver;
    private readonly CancellationToken _cancellationToken;

    /// <summary>Initializes a new instance of the <see cref="BoundSchemaResolver"/> class.</summary>
    /// <param name="resolver">The resolver of the host.</param>
    /// <param name="cancellationToken">The token of the compilation.</param>
    public BoundSchemaResolver(IXQuerySchemaResolver resolver, CancellationToken cancellationToken)
    {
        _resolver = resolver;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Asks the resolver for one schema document.</summary>
    /// <param name="targetNamespace">The target namespace, empty for none.</param>
    /// <param name="locationHint">The hint as written, <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the host found a document.</returns>
    /// <exception cref="System.OperationCanceledException">The compilation is canceled.</exception>
    public bool TryResolve(string targetNamespace, string? locationHint)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _resolver.TryResolve(targetNamespace, locationHint, _cancellationToken, out _);
    }
}
