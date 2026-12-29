namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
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
        InMemoryResourceResolver? files = null,
        string before = "",
        IXsltPackageResolver? packages = null
    )
    {
        files ??= new InMemoryResourceResolver();
        if (archive is not null)
        {
            _ = files.Add("file:///lib.zip", archive);
        }

        var builder = Builder(
                Wrap(
                    $"<ns prefix=\"f\" uri=\"urn:f\"/>{before}<xsl:use-package name=\"{Lib}\">{locations}</xsl:use-package>"
                        + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:v() = 1\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                )
            )
            .WithResolver(files);
        if (limits is not null)
        {
            builder = builder.WithLimits(limits);
        }

        if (packages is not null)
        {
            builder = builder.WithPackageResolver(packages);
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
    public async Task ShadowPathInArchiveAndArchiveType_AreEvaluated() =>
        await AssertPasses(
            Build(
                "<xsl:package-location href=\"lib.zip\" _path-in-archive=\"{$entry}.xsl\" _archive-type=\"{'zip'}\"/>",
                Zip(("lib.xsl", Package())),
                before: "<xsl:variable name=\"entry\" static=\"yes\" select=\"'lib'\"/>"
            )
        );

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

    private static string IncludeOf(string href, string element = "include") => $"<xsl:{element} href=\"{href}\"/>";

    private static string Part(string name) =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\"><xsl:function name=\"f:{name}\"><xsl:sequence select=\"1\"/></xsl:function></xsl:stylesheet>";

    private static string UsingPart(string name, string element = "include") =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + $"{IncludeOf(name, element)}<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"f:w()\"/></xsl:function></xsl:package>";

    [Test]
    [Arguments("include", "part.xsl", "part.xsl")]
    [Arguments("import", "part.xsl", "part.xsl")]
    [Arguments("include", "./part.xsl", "part.xsl")]
    [Arguments("include", "sub/part.xsl", "sub/part.xsl")]
    [Arguments("include", "sub/../part.xsl", "part.xsl")]
    public async Task RelativeIncludeAndImport_ResolveInsideTheArchive(string element, string href, string entry)
    {
        var archive = Zip(("lib.xsl", UsingPart(href, element)), (entry, Part("w")));

        await AssertPasses(Build(Location("lib.zip", "lib.xsl"), archive));
    }

    [Test]
    public async Task RelativeIncludeFromAnEntryInADirectory_ResolvesAgainstThatDirectory() =>
        await AssertPasses(
            Build(
                Location("lib.zip", "pkg/lib.xsl"),
                Zip(
                    ("pkg/lib.xsl", UsingPart("../shared/part.xsl")),
                    ("shared/part.xsl", Part("w")),
                    ("part.xsl", "not used")
                )
            )
        );

    [Test]
    public async Task IncludeInAnIncludedEntry_ResolvesAgainstThatEntry() =>
        await AssertPasses(
            Build(
                Location("lib.zip", "lib.xsl"),
                Zip(
                    ("lib.xsl", UsingPart("a/one.xsl")),
                    ("a/one.xsl", $"<xsl:stylesheet version=\"3.0\" {Xsl}>{IncludeOf("two.xsl")}</xsl:stylesheet>"),
                    ("a/two.xsl", Part("w"))
                )
            )
        );

    [Test]
    [Arguments("../part.xsl")]
    [Arguments("sub/../../part.xsl")]
    [Arguments("../../lib.zip")]
    public async Task RelativeIncludeAboveTheArchiveRoot_IsAnError(string href) =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingPart(href)), ("part.xsl", Part("w"))),
                    files: new InMemoryResourceResolver().Add("file:///part.xsl", Encoding.UTF8.GetBytes(Part("w")))
                ),
            SchematronDiagnosticCodes.ModuleInvalid,
            "archive root"
        );

    [Test]
    [Arguments("/part.xsl")]
    [Arguments("a\\part.xsl")]
    [Arguments("a//part.xsl")]
    [Arguments("part.zip!/part.xsl")]
    [Arguments("a/")]
    [Arguments(".")]
    [Arguments("sub/..")]
    public async Task UnsafeRelativeIncludeInAnArchive_IsAnError(string href) =>
        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl"), Zip(("lib.xsl", UsingPart(href)), ("part.xsl", Part("w")))),
            SchematronDiagnosticCodes.ModuleInvalid,
            "safe entry name"
        );

    [Test]
    public async Task RelativeIncludeOfAMissingEntry_IsAnError_AndDoesNotLookNextToTheArchive() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingPart("gone.xsl"))),
                    files: new InMemoryResourceResolver().Add("file:///gone.xsl", Encoding.UTF8.GetBytes(Part("w")))
                ),
            CoreDiagnosticCodes.ResourceNotFound,
            "gone.xsl"
        );

    [Test]
    public async Task AbsoluteIncludeInAnArchive_GoesToTheResolver() =>
        await AssertPasses(
            Build(
                Location("lib.zip", "lib.xsl"),
                Zip(("lib.xsl", UsingPart("file:///outside.xsl"))),
                files: new InMemoryResourceResolver().Add("file:///outside.xsl", Encoding.UTF8.GetBytes(Part("w")))
            )
        );

    [Test]
    public async Task RelativeIncludeEntry_IsReadUnderTheLimits() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingPart("part.xsl")), ("part.xsl", Part("w") + new string(' ', 4_000))),
                    ValidationLimits.Default.WithMaxResourceSize(3_000)
                ),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "inflates"
        );

    private const string More = "urn:pkg:more";

    private static string MorePackage() =>
        $"<xsl:package name=\"{More}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + "<xsl:function name=\"f:w\" visibility=\"public\"><xsl:sequence select=\"1\"/></xsl:function></xsl:package>";

    private static string UsingMore(string locations) =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + $"<xsl:use-package name=\"{More}\">{locations}</xsl:use-package>"
        + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"f:w()\"/></xsl:function></xsl:package>";

    private static string LocationOf(string href) => $"<xsl:package-location href=\"{href}\"/>";

    private static InMemoryResourceResolver Decoy(string uri) =>
        new InMemoryResourceResolver().Add(uri, Encoding.UTF8.GetBytes(MorePackage()));

    [Test]
    [Arguments("lib.xsl", "more.xsl", "more.xsl")]
    [Arguments("lib.xsl", "./more.xsl", "more.xsl")]
    [Arguments("lib.xsl", "sub/more.xsl", "sub/more.xsl")]
    [Arguments("lib.xsl", "sub/../more.xsl", "more.xsl")]
    [Arguments("pkg/lib.xsl", "more.xsl", "pkg/more.xsl")]
    [Arguments("pkg/lib.xsl", "../shared/more.xsl", "shared/more.xsl")]
    public async Task RelativePackageLocation_ResolvesInsideTheArchive(string lib, string href, string entry) =>
        await AssertPasses(
            Build(Location("lib.zip", lib), Zip((lib, UsingMore(LocationOf(href))), (entry, MorePackage())))
        );

    [Test]
    [Arguments("../more.xsl")]
    [Arguments("sub/../../more.xsl")]
    [Arguments("../../lib.zip")]
    public async Task RelativePackageLocationAboveTheArchiveRoot_IsAnError_WithoutFallback(string href) =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingMore(LocationOf(href) + LocationOf("more.xsl"))), ("more.xsl", MorePackage())),
                    files: Decoy("file:///more.xsl")
                ),
            SchematronDiagnosticCodes.ModuleInvalid,
            "archive root"
        );

    [Test]
    [Arguments("")]
    [Arguments("/more.xsl")]
    [Arguments("a\\more.xsl")]
    [Arguments("a//more.xsl")]
    [Arguments("a/")]
    [Arguments("more.zip!/more.xsl")]
    public async Task UnsafeRelativePackageLocationInAnArchive_IsAnError(string href) =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingMore(LocationOf(href))), ("more.xsl", MorePackage()))
                ),
            SchematronDiagnosticCodes.ModuleInvalid,
            "not a safe"
        );

    [Test]
    public async Task MissingEntry_IsSkipped_ForTheNextLocation() =>
        await AssertPasses(
            Build(
                Location("lib.zip", "lib.xsl"),
                Zip(
                    ("lib.xsl", UsingMore(LocationOf("gone.xsl") + LocationOf("more.xsl"))),
                    ("more.xsl", MorePackage())
                )
            )
        );

    [Test]
    public async Task RelativePackageLocationOfAMissingEntry_DoesNotLookNextToTheArchive() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingMore(LocationOf("gone.xsl")))),
                    files: Decoy("file:///gone.xsl")
                ),
            CoreDiagnosticCodes.ResourceNotFound,
            "gone.xsl"
        );

    [Test]
    public async Task AbsolutePackageLocationInAnArchive_GoesToTheResolver() =>
        await AssertPasses(
            Build(
                Location("lib.zip", "lib.xsl"),
                Zip(("lib.xsl", UsingMore(LocationOf("file:///outside.xsl")))),
                files: Decoy("file:///outside.xsl")
            )
        );

    [Test]
    public async Task RelativeArchiveInsideAnArchive_FailsClosed() =>
        await AssertFails(
            () => Build(Location("lib.zip", "lib.xsl"), Zip(("lib.xsl", UsingMore(Location("more.zip", "more.xsl"))))),
            SchematronDiagnosticCodes.XsltUnsupported,
            "more.zip"
        );

    [Test]
    public async Task RelativePackageLocationEntry_IsReadUnderTheLimits() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(
                        ("lib.xsl", UsingMore(LocationOf("more.xsl"))),
                        ("more.xsl", MorePackage() + new string(' ', 4_000))
                    ),
                    ValidationLimits.Default.WithMaxResourceSize(3_000)
                ),
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            "inflates"
        );

    private sealed class HostPackages(string location) : IXsltPackageResolver
    {
        public IReadOnlyList<XsltPackageCandidate> GetCandidates(string packageName, CancellationToken token) =>
            packageName == More ? [new XsltPackageCandidate("1.0", location)] : [];
    }

    [Test]
    public async Task RelativeLocationOfTheHostResolver_IsNotResolvedInTheArchive() =>
        await AssertFails(
            () =>
                Build(
                    Location("lib.zip", "lib.xsl"),
                    Zip(("lib.xsl", UsingMore("")), ("more.xsl", MorePackage())),
                    packages: new HostPackages("more.xsl")
                ),
            SchematronDiagnosticCodes.XsltUnsupported,
            "more.xsl"
        );
}
