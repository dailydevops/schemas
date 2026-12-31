namespace NetEvolve.Schemas.XQuery.Api;

using System.Threading;

/// <summary>
/// Finds the text of the schema document of an <c>import schema</c> declaration. It is the only way the compiler reaches schema text: the engine never reads a
/// file or a network resource itself. Schema awareness is off, and <c>import schema</c> stays the static error <c>XQST0009</c>, until a host supplies a resolver
/// with <see cref="XQueryStaticContext.Builder.WithSchemaResolver"/>.
/// </summary>
public interface IXQuerySchemaResolver
{
    /// <summary>Finds a schema document.</summary>
    /// <param name="targetNamespace">The target namespace of the import; empty for a schema without a target namespace.</param>
    /// <param name="locationHint">The location hint as written, <see langword="null"/> when the import has none.</param>
    /// <param name="cancellationToken">The token of the compilation.</param>
    /// <param name="schemaSource">The text of the schema document.</param>
    /// <returns><see langword="true"/> when a schema document was found.</returns>
    /// <remarks>An import with several hints asks once per hint, in the order they are written, and fails (<c>XQST0059</c>) when no hint yields a document.</remarks>
    bool TryResolve(
        string targetNamespace,
        string? locationHint,
        CancellationToken cancellationToken,
        out string? schemaSource
    );
}
