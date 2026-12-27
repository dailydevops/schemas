namespace NetEvolve.Schemas.Schematron;

using System.Threading;

/// <summary>Stores the secondary result documents that <c>xsl:result-document</c> produces in a validation run.</summary>
/// <remarks>
/// The documents are handed over only after a run completed without a dynamic error, a limit breach, or cancellation; a validation
/// with findings is a completed run. Register with <see cref="SchematronValidatorBuilder.WithResultDocumentWriter"/>. An
/// implementation must be thread-safe when one validator validates concurrently.
/// </remarks>
public interface ISchematronResultDocumentWriter
{
    /// <summary>Stores one document. A failure is reported as an error issue and the remaining documents are not written.</summary>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    void Write(in SchematronResultDocument document, CancellationToken cancellationToken);
}
