namespace NetEvolve.Schemas.Xml.Tests.Integration.Differential;

using System.Text;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Tests.Integration.XmlConf;

/// <summary>The differential harness of the reader (<see cref="ReaderDifferentialTests"/>, #2457) over the files of the xmlconf suite.</summary>
[Explicit]
[Category(ConformanceCategory.Name)]
[NotInParallel]
public class ReaderDifferentialXmlConfTests
{
    /// <summary>The xmlconf files, read as stored, as characters, and as UTF-16, with the document type declaration, without it, and with tiny limits.</summary>
    [Test]
    public async Task XmlConfFiles_ReadTheSameOnBothPaths(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (cases, compared) = await CasesAsync(cancellationToken);

        await Assert.That(compared).IsGreaterThan(3000);
        await Assert.That(ReaderDifferentialTests.Divergent(cases)).IsEmpty();
    }

    /// <summary>Reports how many xmlconf files the differential test compares, so that a suite that failed to load cannot pass unnoticed.</summary>
    [Test]
    public async Task XmlConfFiles_ComparedByTheDifferentialTest_AreMoreThan3000(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (cases, compared) = await CasesAsync(cancellationToken);
        await TestContext.Current!.OutputWriter.WriteLineAsync(
            $"The xmlconf differential test compares {compared} files in {cases.Count} cases.".AsMemory(),
            cancellationToken
        );

        await Assert.That(compared).IsGreaterThan(3000);
    }

    // The cases of every xmlconf file, with the number of files that have at least one case.
    private static async Task<(List<ReaderDifferentialTests.Case> Cases, int Compared)> CasesAsync(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = await XmlConfSuite.LoadSelectionAsync(cancellationToken);
        var root = XmlConfSuite.SuiteRoot;
        var access = DtdValidationOptions
            .Default.WithResolver(new SandboxedFileSystemResourceResolver(root))
            .WithAllowExternalSubset(true)
            .WithAllowExternalGeneralEntities(true)
            .WithAllowExternalParameterEntities(true);
        var strict = new UTF8Encoding(false, true);
        var files = Directory.GetFiles(root, "*.xml", SearchOption.AllDirectories);
        var cases = new List<ReaderDifferentialTests.Case>();
        var compared = 0;
        foreach (var path in files)
        {
            var before = cases.Count;
            var label = Path.GetRelativePath(root, path);
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            var full = ReaderDifferentialTests
                .WithDoctype.WithExternalAccess(access)
                .WithBaseUri(new Uri(path).AbsoluteUri)
                .WithLimits(XmlReaderLimits.Default.WithMaxNameLength(65_536));
            cases.AddRange(ReaderDifferentialTests.ByteInputs(label, bytes, full, ReaderDifferentialTests.ChunkSizes));
            cases.AddRange(
                ReaderDifferentialTests.ByteInputs(label + " plain", bytes, ReaderDifferentialTests.Plain, [7, 0])
            );
            cases.AddRange(
                ReaderDifferentialTests.ByteInputs(
                    label + " tag 20",
                    bytes,
                    full.WithLimits(ReaderDifferentialTests.Limited("tag", 20).Limits),
                    [3, 0]
                )
            );
            cases.AddRange(
                ReaderDifferentialTests.ByteInputs(
                    label + " document 37",
                    bytes,
                    full.WithLimits(ReaderDifferentialTests.Limited("document", 37).Limits),
                    [3, 0]
                )
            );
            try
            {
                var text = strict.GetString(bytes);
                cases.AddRange(
                    ReaderDifferentialTests.CharInputs(label, text, full, ReaderDifferentialTests.ChunkSizes)
                );
                cases.AddRange(
                    ReaderDifferentialTests.ByteInputs(
                        label + " UTF-16",
                        ReaderDifferentialTests.Utf16(text),
                        full,
                        ReaderDifferentialTests.ChunkSizes
                    )
                );
            }
            catch (DecoderFallbackException)
            {
                // Not UTF-8: the file is read as bytes only.
            }

            compared += cases.Count > before ? 1 : 0;
        }

        return (cases, compared);
    }
}
