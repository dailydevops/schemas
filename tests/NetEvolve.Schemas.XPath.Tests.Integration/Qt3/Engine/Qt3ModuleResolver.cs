namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The module resolver of one case: it serves the <c>module</c> entries of the case and of its environment, and nothing else. A request
/// without a location hint gets the first module of the target namespace; a request with one gets the module of the namespace whose file
/// the hint names, relative to the directory of the test set. The text of a module is read by the runner, never by the engine.
/// </summary>
internal sealed class Qt3ModuleResolver(IReadOnlyList<Qt3Module> modules, string directory) : IXQueryModuleResolver
{
    /// <inheritdoc />
    public bool TryResolve(
        string targetNamespace,
        string? locationHint,
        CancellationToken cancellationToken,
        out string? moduleSource
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var module in modules)
        {
            if (
                string.Equals(module.Uri, targetNamespace, StringComparison.Ordinal)
                && (locationHint is null || Names(module, locationHint))
            )
            {
                moduleSource = File.ReadAllText(module.File);
                return true;
            }
        }

        moduleSource = null;
        return false;
    }

    private bool Names(Qt3Module module, string hint)
    {
        var path =
            Uri.TryCreate(hint, UriKind.Absolute, out var absolute) && absolute.IsFile
                ? absolute.LocalPath
                : Path.Combine(directory, hint);
        return string.Equals(Path.GetFullPath(path), module.File, StringComparison.Ordinal);
    }
}
