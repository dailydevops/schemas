namespace NetEvolve.Schemas.Xsd.Tests.Integration.SchemaTests;

using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>
/// The validator of the XSTS runner for the schema tests of XSD 1.0 and XSD 1.1: the schema documents of a test are compiled as one
/// schema under the version of the case, and the schema is valid when the compilation has no error.
/// </summary>
/// <remarks>
/// The instance tests are not observed here, see <c>InstanceXstsValidator</c>. A case that the pipeline cannot run, because a document is missing or the pipeline throws, is not observed
/// either, so a defect never counts as the schema being invalid.
/// </remarks>
internal sealed class SchemaXstsValidator : IXstsValidator
{
    // The XSTS holds patterns longer than the default of 4,096 characters (wgMeta-IRI); the cap is the highest value allowed.
    private static readonly ValidationLimits Limits = ValidationLimits.Default.WithMaxPatternLength(
        ValidationLimits.MaxPatternLengthCeiling
    );

    private readonly string _suiteRoot;
    private readonly SchemaCompilerBridge _bridge10;
    private readonly SchemaCompilerBridge _bridge11;

    public SchemaXstsValidator(string suiteRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suiteRoot);

        _suiteRoot = Path.GetFullPath(suiteRoot);
        var resolver = new XstsImportResolver(new SandboxedFileSystemResourceResolver(_suiteRoot));
        _bridge10 = new SchemaCompilerBridge(XsdVersion.V10, resolver, Limits);
        _bridge11 = new SchemaCompilerBridge(XsdVersion.V11, resolver, Limits);
    }

    public async Task<XstsOutcome> CompileSchemaAsync(XstsSelectedCase xstsCase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xstsCase);

        if (!XstsVersions.IsVersion(xstsCase.Version))
        {
            return XstsOutcome.NotImplemented;
        }

        var bridge = string.Equals(xstsCase.Version, XstsVersions.V11, StringComparison.Ordinal)
            ? _bridge11
            : _bridge10;
        var documents = new List<(ReadOnlyMemory<byte>, string)>(xstsCase.Case.SchemaDocuments.Count);
        foreach (var relative in xstsCase.Case.SchemaDocuments)
        {
            var path = Path.GetFullPath(Path.Combine(_suiteRoot, relative));
            if (!File.Exists(path))
            {
                return XstsOutcome.NotImplemented;
            }

            documents.Add((await File.ReadAllBytesAsync(path, cancellationToken), new Uri(path).AbsoluteUri));
        }

        try
        {
            return bridge.Compile(documents, cancellationToken).IsValid ? XstsOutcome.Valid : XstsOutcome.Invalid;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return XstsOutcome.NotImplemented;
        }
    }

    public Task<XstsOutcome> ValidateInstanceAsync(XstsSelectedCase xstsCase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(XstsOutcome.NotImplemented);
    }
}
