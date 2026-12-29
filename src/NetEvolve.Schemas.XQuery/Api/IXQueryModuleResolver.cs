namespace NetEvolve.Schemas.XQuery.Api;

using System.Threading;

/// <summary>
/// Finds the text of the library module of an <c>import module</c>. It is the only way the compiler reaches module text: the engine never reads a file
/// or a network resource itself, and a static context without a resolver denies every import (<c>XQST0059</c>).
/// </summary>
public interface IXQueryModuleResolver
{
    /// <summary>Finds a library module.</summary>
    /// <param name="targetNamespace">The target namespace of the import; never empty.</param>
    /// <param name="locationHint">The location hint as written, <see langword="null"/> when the import has none.</param>
    /// <param name="cancellationToken">The token of the compilation.</param>
    /// <param name="moduleSource">The text of the library module of the target namespace.</param>
    /// <returns><see langword="true"/> when a module was found; the next location hint is asked otherwise.</returns>
    /// <remarks>An import with several hints asks once per hint, in the order they are written, until one is found.</remarks>
    bool TryResolve(
        string targetNamespace,
        string? locationHint,
        CancellationToken cancellationToken,
        out string? moduleSource
    );
}
