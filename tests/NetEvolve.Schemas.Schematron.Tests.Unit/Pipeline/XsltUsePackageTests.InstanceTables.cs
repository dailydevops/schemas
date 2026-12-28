namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;

/// <summary>
/// The package-local tables per instance (#2597): two instances of one package, each reached through its own middle package, keep their own
/// parameters, named templates, keys, accumulators, attribute sets, decimal formats, and whitespace rules.
/// </summary>
public partial class XsltUsePackageTests
{
    private static string With(string name, string select) => $"<xsl:with-param name=\"{name}\" select=\"{select}\"/>";

    // The parameters of a used package are supplied under xslt4 only.
    private static ISchematronValidator BuildXslt4(
        string test,
        string principal,
        params (string Name, string Version, string Body)[] documents
    )
    {
        var files = new InMemoryResourceResolver();
        var packages = new Packages();
        for (var i = 0; i < documents.Length; i++)
        {
            var (name, version, body) = documents[i];
            _ = files.Add($"file:///pkg{i}.xsl", Encoding.UTF8.GetBytes(Package(name, version, body)));
            packages.Add(name, version, $"pkg{i}.xsl");
        }

        var schema = Principal(principal)
            .Replace("$TEST$", test, StringComparison.Ordinal)
            .Replace("queryBinding=\"xslt3\"", "queryBinding=\"xslt4\"", StringComparison.Ordinal);
        return PipelineFixture.Builder(schema).WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    private static (string, string, string) Supplying(string name, string fn, string with) =>
        (name, "1.0", Use(Lib, "*", with) + Fn(fn, "public", "f:pub($x)"));

    [Test]
    public async Task Diamond_WithParam_GivesEachInstanceItsOwnValue() =>
        await AssertPasses(
            BuildXslt4(
                "f:left(0) = 5 and f:right(0) = 7",
                Use(Left) + Use(Right),
                (Lib, "1.0", "<xsl:param name=\"p\" select=\"1\"/>" + Fn("pub", "public", "$p")),
                Supplying(Left, "left", With("p", "5")),
                Supplying(Right, "right", With("p", "7"))
            )
        );

    [Test]
    public async Task Diamond_WithParam_OfAStaticParameter_GivesEachInstanceItsOwnValue() =>
        await AssertPasses(
            BuildXslt4(
                "f:left(0) = 5 and f:right(0) = 7",
                Use(Left) + Use(Right),
                (Lib, "1.0", "<xsl:param name=\"p\" static=\"yes\" select=\"1\"/>" + Fn("pub", "public", "$p")),
                Supplying(Left, "left", With("p", "5")),
                Supplying(Right, "right", With("p", "7"))
            )
        );

    [Test]
    public async Task Diamond_WithParam_LeavesAPlainUseOfThePackageAtItsDefault() =>
        await AssertPasses(
            BuildXslt4(
                "f:left(0) = 5 and f:right(0) = 1",
                Use(Left) + Use(Right),
                (Lib, "1.0", "<xsl:param name=\"p\" select=\"1\"/>" + Fn("pub", "public", "$p")),
                Supplying(Left, "left", With("p", "5")),
                (Right, "1.0", Use(Lib) + Fn("right", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnNamedTemplate() =>
        await AssertPasses(
            Build(
                "string(f:left()) = 'L' and string(f:right()) = 'R'",
                Use(Left) + Use(Right),
                (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"public\">B</xsl:template>"),
                (
                    Left,
                    "1.0",
                    Use(Lib, "*", Override("<xsl:template name=\"f:tpl\">L</xsl:template>"))
                        + "<xsl:function name=\"f:left\" visibility=\"public\"><xsl:call-template name=\"f:tpl\"/></xsl:function>"
                ),
                (
                    Right,
                    "1.0",
                    Use(Lib, "*", Override("<xsl:template name=\"f:tpl\">R</xsl:template>"))
                        + "<xsl:function name=\"f:right\" visibility=\"public\"><xsl:call-template name=\"f:tpl\"/></xsl:function>"
                )
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnKeys() =>
        await AssertPasses(
            Build(
                "f:left(.) = 1 and f:right(.) = 0",
                Use(Left) + Use(Right),
                (
                    Lib,
                    "1.0",
                    "<xsl:key name=\"k\" match=\"a\" use=\"f:pub(0)\"/>"
                        + Fn("pub", "public", "$x")
                        + "<xsl:function name=\"f:hit\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:sequence select=\"count(key('k', 1, $x))\"/></xsl:function>"
                ),
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + Fn("left", "public", "f:hit($x)")),
                (Right, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "2"))) + Fn("right", "public", "f:hit($x)"))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnAccumulators() =>
        await AssertPasses(
            Build(
                "f:left(/) = 1 and f:right(/) = 2",
                Use(Left) + Use(Right),
                (
                    Lib,
                    "1.0",
                    "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"a\" select=\"$value + f:pub(0)\"/></xsl:accumulator>"
                        + Fn("pub", "public", "0")
                        + Fn("read", "public", "$x/accumulator-after('c')")
                ),
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + Fn("left", "public", "f:read($x)")),
                (Right, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "2"))) + Fn("right", "public", "f:read($x)"))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnAttributeSets() =>
        await AssertPasses(
            Build(
                "f:left(0) = '1' and f:right(0) = '2'",
                Use(Left) + Use(Right),
                (
                    Lib,
                    "1.0",
                    "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"v\" select=\"f:pub(0)\"/></xsl:attribute-set>"
                        + Fn("pub", "public", "0")
                        + "<xsl:function name=\"f:read\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"e\"><xsl:element name=\"e\" use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"string($e/e/@v)\"/></xsl:function>"
                ),
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + Fn("left", "public", "f:read($x)")),
                (Right, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "2"))) + Fn("right", "public", "f:read($x)"))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnDecimalFormat() =>
        await AssertPasses(
            Build(
                "f:left(0) = '1,5' and f:right(0) = '1,5'",
                Use(Left) + Use(Right),
                (
                    Lib,
                    "1.0",
                    Comma
                        + Fn("pub", "public", "0")
                        + $"<xsl:function name=\"f:read\" visibility=\"public\">{Format}</xsl:function>"
                ),
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + Fn("left", "public", "f:read($x)")),
                (Right, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "2"))) + Fn("right", "public", "f:read($x)"))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnWhitespaceRules()
    {
        var builder = Builder(
            $"{CodesText} = 2 and f:left(1) = 10 and f:right(1) = 20",
            Use(Left) + Use(Right),
            out var packages,
            out var files,
            (Lib, "1.0", StripAll + Fn("tag", "public", "0") + Fn("pub", "public", CodesText + " + f:tag($x)")),
            (Left, "1.0", Use(Lib, "*", Override(Fn("tag", "public", "10"))) + Fn("left", "public", "f:pub($x)")),
            (Right, "1.0", Use(Lib, "*", Override(Fn("tag", "public", "20"))) + Fn("right", "public", "f:pub($x)"))
        );
        _ = files.Add(Codes, Encoding.UTF8.GetBytes("<codes> <c/> </codes>"));

        await AssertPasses(builder.WithResolver(files).WithPackageResolver(packages).BuildNow());
    }
}
