namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XSLT 4.0 additions to <c>xsl:function</c> across packages (#2898, design #51): an optional parameter of a public function can be
/// omitted by the using module, <c>xsl:original</c> can omit it too, and a private function in no namespace works inside a package.
/// </summary>
public class FunctionXslt4PackageTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Lib = "urn:pkg:lib";

    private sealed class Packages : IXsltPackageResolver
    {
        private readonly List<(string Name, XsltPackageCandidate Candidate)> _all = [];

        public IReadOnlyList<XsltPackageCandidate> GetCandidates(
            string packageName,
            CancellationToken cancellationToken
        ) => [.. _all.Where(entry => entry.Name == packageName).Select(entry => entry.Candidate)];

        internal void Add(string name, string version, string location) =>
            _all.Add((name, new XsltPackageCandidate(version, location)));
    }

    private static ISchematronValidator Build(string test, string principal, string library)
    {
        var files = new InMemoryResourceResolver();
        var packages = new Packages();
        _ = files.Add(
            "file:///pkg0.xsl",
            Encoding.UTF8.GetBytes(
                $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{library}</xsl:package>"
            )
        );
        packages.Add(Lib, "1.0", "pkg0.xsl");
        var schema = Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + principal
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

        return Builder(schema).WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    private static async Task AssertValid(ISchematronValidator validator)
    {
        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private const string Use = $"<xsl:use-package name=\"{Lib}\" package-version=\"*\"/>";

    private const string PublicAdd =
        "<xsl:function name=\"f:add\" visibility=\"public\"><xsl:param name=\"a\"/><xsl:param name=\"b\" required=\"no\" select=\"10\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>";

    [Test]
    public async Task PublicFunction_WithAnOptionalParameter_IsCalledWithoutIt() =>
        await AssertValid(Build("f:add(1) = 11 and f:add(1, 2) = 3", Use, PublicAdd));

    [Test]
    public async Task PublicFunction_IsCalledWithKeywordArguments() =>
        await AssertValid(Build("f:add(b := 2, a := 1) = 3 and f:add(a := 1) = 11", Use, PublicAdd));

    [Test]
    public async Task PublicFunction_WithTheOptionalParameterBeforeARequiredOne_IsCalledWithKeywordArguments() =>
        await AssertValid(
            Build(
                "f:cat(b := 'B') = 'dB'",
                Use,
                "<xsl:function name=\"f:cat\" visibility=\"public\"><xsl:param name=\"a\" required=\"no\" select=\"'d'\"/><xsl:param name=\"b\"/><xsl:sequence select=\"concat($a, $b)\"/></xsl:function>"
            )
        );

    [Test]
    public async Task Original_OfAnOptionalParameter_CanOmitIt() =>
        await AssertValid(
            Build(
                "f:add(1) = 1011",
                $"<xsl:use-package name=\"{Lib}\" package-version=\"*\"><xsl:override>"
                    + "<xsl:function name=\"f:add\" visibility=\"public\"><xsl:param name=\"a\"/><xsl:param name=\"b\" required=\"no\" select=\"10\"/><xsl:sequence select=\"xsl:original($a) + 1000\"/></xsl:function>"
                    + "</xsl:override></xsl:use-package>",
                PublicAdd
            )
        );

    [Test]
    public async Task PrivateFunctionInNoNamespace_WorksInsideAPackage() =>
        await AssertValid(
            Build(
                "f:pub(2) = 4",
                Use,
                "<xsl:function name=\"twice\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>"
                    + "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:sequence select=\"twice($x)\"/></xsl:function>"
            )
        );
}
