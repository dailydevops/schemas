namespace NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>A loader that records the token of every load and reports a problem for each reference.</summary>
internal sealed class TokenRecordingModuleLoader : IModuleLoader
{
    internal List<CancellationToken> Tokens { get; } = [];

    public bool TryLoad(
        in ModuleReference reference,
        CancellationToken cancellationToken,
        out LoadedModule module,
        out SchematronProblem problem
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        Tokens.Add(cancellationToken);
        module = default;
        problem = new SchematronProblem(CoreDiagnosticCodes.ResourceNotFound, "not found", reference.Location);
        return false;
    }
}
