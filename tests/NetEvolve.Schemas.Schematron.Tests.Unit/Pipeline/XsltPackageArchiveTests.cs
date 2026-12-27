namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>path-in-archive</c> and <c>archive-type</c> of <c>xsl:package-location</c> (#3078): a single-module package in a ZIP archive,
/// fetched through the resolver of the validator, with name checks and size limits. Every archive is built in memory.
/// </summary>
public class XsltPackageArchiveTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Lib = "urn:pkg:lib";

    private static string Package(string body = "") =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{body}"
        + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"1\"/></xsl:function></xsl:package>";

    private static byte[] Zip(params (string Name, string Text)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in entries)
            {
                using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
                var bytes = Encoding.UTF8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        return buffer.ToArray();
    }

    // Sets a 16-bit field of every central directory header: 8 is the flags, 10 the compression method.
    private static byte[] Patch(byte[] zip, int offset, byte value)
    {
        for (var i = 0; i + 4 < zip.Length; i++)
        {
            if (zip[i] == 'P' && zip[i + 1] == 'K' && zip[i + 2] == 1 && zip[i + 3] == 2)
            {
                zip[i + offset] = value;
            }
        }

        return zip;
    }

    private static string Location(string href, string path, string extra = "") =>
        $"<xsl:package-location href=\"{href}\" path-in-archive=\"{path}\"{extra}/>";

    private static ISchematronValidator Build(
        string locations,
        byte[]? archive,
        ValidationLimits? limits = null,
        InMemoryResourceResolver? files = null
    )
    {
        files ??= new InMemoryResourceResolver();
        if (archive is not null)
        {
            _ = files.Add("file:///lib.zip", archive);
        }

        var builder = Builder(
                Wrap(
                    $"<ns prefix=\"f\" uri=\"urn:f\"/><xsl:use-package name=\"{Lib}\">{locations}</xsl:use-package>"
                        + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:v() = 1\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                )
            )
            .WithResolver(files);
        if (limits is not null)
        {
            builder = builder.WithLimits(limits);
        }

        return builder.Build();
    }

    private static async Task AssertPasses(ISchematronValidator validator) =>
        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();

    private static async Task AssertFails(Action build, DiagnosticCode code, string expected)
    {
        var failure = Capture(build);

        await Assert.That(string.Join("|", failure.Issues.Select(i => i.Message))).Contains(expected);
        await Assert.That(failure.Issues.Select(i => i.Code)).Contains(code);
    }

    [Test]
    [Arguments("lib.zip", "lib.xsl", "")]
    [Arguments("lib.zip", "!/lib.xsl", " archive-type=\"zip\"")]
    [Arguments("zip:lib.zip", "lib.xsl", "")]
    [Arguments("jar:file:///lib.zip!/other.xsl", "lib.xsl", "")]
    public async Task EntryOfAnArchive_IsThePackage(string href, string path, string extra) =>
        await AssertPasses(Build(Location(href, path, extra), Zip(("lib.xsl", Package()))));

    [Test]
    [Arguments("missing.zip", "lib.xsl")]
    [Arguments("lib.zip", "missing.xsl")]
    [Arguments("lib.zip", "LIB.xsl")]
    public async Task ArchiveOrEntryThatIsNotFound_IsSkipped(string href, string path) =>
        await AssertPasses(Build(Location(href, path) + Location("lib.zip", "lib.xsl"), Zip(("lib.xsl", Package()))));

    [Test]
    public async Task EntryNotFoundAnywhere_NamesTheEntry() =>
        await AssertFails(
            () => Build(Location("lib.zip", "missing.xsl"), Zip(("lib.xsl", Package()))),
            CoreDiagnosticCodes.ResourceNotFound,
            "missing.xsl"
        );

    [Test]
    public async Task ResourceThatIsNoZip_IsAnError_WithoutFallback() =>
        await AssertFails(
            () =>
                Build(
                    Location("bad.zip", "lib.xsl") + Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", Package())),
                    files: new InMemoryResourceResolver().Add("file:///bad.zip", Encoding.UTF8.GetBytes("<a/>"))
                ),
            SchematronDiagnosticCodes.ModuleInvalid,
            "XTSE3002"
        );

    [Test]
    [Arguments(" archive-type=\"tar\"")]
    [Arguments(" archive-type=\"ZIP\"")]
    public async Task UnsupportedArchiveType_IsAnError(string extra) =>
        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl", extra), null),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3004"
        );

    [Test]
    public async Task ArchiveTypeWithoutPath_IsAnError() =>
        await AssertFails(
            () => Build("<xsl:package-location href=\"lib.zip\" archive-type=\"zip\"/>", null),
            SchematronDiagnosticCodes.AttributeInvalid,
            "XTSE3004"
        );

    [Test]
    [Arguments("")]
    [Arguments("../lib.xsl")]
    [Arguments("a/../lib.xsl")]
    [Arguments("./lib.xsl")]
    [Arguments("a//lib.xsl")]
    [Arguments("!//lib.xsl")]
    [Arguments("//lib.xsl")]
    [Arguments("a\\lib.xsl")]
    [Arguments("a/")]
    [Arguments("inner.zip!/lib.xsl")]
    public async Task UnsafeEntryName_IsAnError(string path) =>
        await AssertFails(
            () => Build(Location("lib.zip", path), Zip((path.Length == 0 ? "x" : path, Package()))),
            SchematronDiagnosticCodes.AttributeInvalid,
            "path-in-archive"
        );

    [Test]
    public async Task DuplicateEntry_IsAnError() =>
        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl"), Zip(("lib.xsl", Package()), ("lib.xsl", Package()))),
            SchematronDiagnosticCodes.ModuleInvalid,
            "more than one"
        );

    [Test]
    [Arguments(10, (byte)9)] // Deflate64
    [Arguments(8, (byte)1)] // encrypted
    public async Task UnsupportedEntry_IsAnError(int offset, byte value) =>
        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl"), Patch(Zip(("lib.xsl", Package())), offset, value)),
            SchematronDiagnosticCodes.ModuleInvalid,
            "stored"
        );

    [Test]
    public async Task EntryLargerThanMaxResourceSize_IsAnError() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", Package(new string(' ', 4_000)))),
                    ValidationLimits.Default.WithMaxResourceSize(2_000)
                ),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "inflates"
        );

    [Test]
    public async Task InflatedBytes_CountTowardMaxInputSize() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", Package(new string(' ', 4_000)))),
                    ValidationLimits.Default.WithMaxInputSize(2_000)
                ),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "in total"
        );

    [Test]
    public async Task CompressionRatio_IsLimited_AndConfigurable()
    {
        var archive = Zip(("lib.xsl", Package(new string(' ', 2 * 1024 * 1024))));

        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl"), archive),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "ratio"
        );
        await AssertPasses(
            Build(
                Location("lib.zip", "lib.xsl"),
                archive,
                ValidationLimits.Default.WithMaxArchiveCompressionRatio(100_000)
            )
        );
    }

    [Test]
    public async Task EntryCount_IsLimited() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", Package()), ("other.xsl", "x")),
                    ValidationLimits.Default.WithMaxArchiveEntries(1)
                ),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "entries"
        );

    [Test]
    public async Task RelativeReferenceInAnArchivedPackage_FailsClosed() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(
                        (
                            "lib.xsl",
                            Package(
                                "<xsl:use-package name=\"urn:pkg:more\"><xsl:package-location href=\"more.xsl\"/></xsl:use-package>"
                            )
                        )
                    )
                ),
            SchematronDiagnosticCodes.XsltUnsupported,
            "more.xsl"
        );
}
