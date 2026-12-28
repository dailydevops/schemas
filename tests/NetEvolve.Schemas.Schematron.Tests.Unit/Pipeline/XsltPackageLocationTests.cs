namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:package-location</c> in <c>xsl:use-package</c> under <c>xslt4</c> (#2889, XSLT 4.0 draft section "Locating Packages"): the
/// locations are tried high priority first, then the package resolver of the host, then the low priority ones; the first one that is
/// found is the only one that is checked, and every fetch goes through the resolver of the validator.
/// </summary>
public class XsltPackageLocationTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Lib = "urn:pkg:lib";

    private static string Principal(string binding, string use) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + use
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:v() = 1\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static string Package(string name, string version, int value) =>
        $"<xsl:package name=\"{name}\" package-version=\"{version}\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + $"<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"{value}\"/></xsl:function></xsl:package>";

    private static string Use(string children, string version = "*") =>
        $"<xsl:use-package name=\"{Lib}\" package-version=\"{version}\">{children}</xsl:use-package>";

    private static string Location(string href, string extra = "") => $"<xsl:package-location href=\"{href}\"{extra}/>";

    private sealed class Packages(string location) : IXsltPackageResolver
    {
        public IReadOnlyList<XsltPackageCandidate> GetCandidates(string packageName, CancellationToken token) =>
            packageName == Lib ? [new XsltPackageCandidate("1.0", location)] : [];
    }

    private static InMemoryResourceResolver Files(params (string Name, string Text)[] documents)
    {
        var files = new InMemoryResourceResolver();
        foreach (var (name, text) in documents)
        {
            _ = files.Add("file:///" + name, Encoding.UTF8.GetBytes(text));
        }

        return files;
    }

    private static ISchematronValidator Build(
        string use,
        InMemoryResourceResolver? files,
        IXsltPackageResolver? packages = null,
        string binding = "xslt4"
    )
    {
        var builder = Builder(Principal(binding, use));
        if (files is not null)
        {
            builder = builder.WithResolver(files);
        }

        if (packages is not null)
        {
            builder = builder.WithPackageResolver(packages);
        }

        return builder.Build();
    }

    private static string Messages(SchemaCompilationException failure) =>
        string.Join("|", failure.Issues.Select(i => i.Message));

    private static async Task AssertPasses(ISchematronValidator validator)
    {
        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertFails(
        string use,
        InMemoryResourceResolver? files,
        string expected,
        IXsltPackageResolver? packages = null
    )
    {
        var failure = Capture(() => _ = Build(use, files, packages));

        await Assert.That(Messages(failure)).Contains(expected);
    }

    [Test]
    public async Task Href_LocatesThePackage_WithoutAPackageResolver() =>
        await AssertPasses(Build(Use(Location("lib.xsl")), Files(("lib.xsl", Package(Lib, "1.0", 1)))));

    [Test]
    public async Task LocationThatIsNotFound_IsSkipped_AndTheNextOneIsUsed() =>
        await AssertPasses(
            Build(Use(Location("missing.xsl") + Location("lib.xsl")), Files(("lib.xsl", Package(Lib, "1.0", 1))))
        );

    [Test]
    public async Task OnlyTheFirstLocationThatIsFound_IsUsed() =>
        await AssertPasses(
            Build(
                Use(Location("one.xsl") + Location("two.xsl")),
                Files(("one.xsl", Package(Lib, "1.0", 1)), ("two.xsl", Package(Lib, "1.0", 2)))
            )
        );

    [Test]
    public async Task HighPriorityLocation_WinsOverThePackageResolver() =>
        await AssertPasses(
            Build(
                Use(Location("high.xsl")),
                Files(("high.xsl", Package(Lib, "1.0", 1)), ("resolved.xsl", Package(Lib, "1.0", 2))),
                new Packages("resolved.xsl")
            )
        );

    [Test]
    public async Task PackageResolver_WinsOverALowPriorityLocation() =>
        await AssertPasses(
            Build(
                Use(Location("low.xsl", " is-priority=\"false\"")),
                Files(("low.xsl", Package(Lib, "1.0", 2)), ("resolved.xsl", Package(Lib, "1.0", 1))),
                new Packages("resolved.xsl")
            )
        );

    [Test]
    public async Task LowPriorityLocation_IsTriedAfterTheHighPriorityOnes_WhateverTheOrder() =>
        await AssertPasses(
            Build(
                Use(Location("low.xsl", " is-priority=\"false\"") + Location("high.xsl", " is-priority=\"true\"")),
                Files(("low.xsl", Package(Lib, "1.0", 2)), ("high.xsl", Package(Lib, "1.0", 1)))
            )
        );

    [Test]
    public async Task LowPriorityLocation_IsTheFallback_WhenNothingElseIsFound() =>
        await AssertPasses(
            Build(
                Use(Location("missing.xsl") + Location("low.xsl", " is-priority=\"false\"")),
                Files(("low.xsl", Package(Lib, "1.0", 1))),
                new Packages("also-missing.xsl")
            )
        );

    [Test]
    public async Task UseWhenFalse_ExcludesTheLocation() =>
        await AssertPasses(
            Build(
                Use(Location("one.xsl", " use-when=\"false()\"") + Location("two.xsl")),
                Files(("one.xsl", Package(Lib, "1.0", 2)), ("two.xsl", Package(Lib, "1.0", 1)))
            )
        );

    [Test]
    public async Task UseWhenTrue_KeepsTheLocation() =>
        await AssertPasses(
            Build(
                Use(Location("one.xsl", " use-when=\"true()\"") + Location("two.xsl")),
                Files(("one.xsl", Package(Lib, "1.0", 1)), ("two.xsl", Package(Lib, "1.0", 2)))
            )
        );

    [Test]
    public async Task AttributesFormatAndIsPriority_AreAccepted() =>
        await AssertPasses(
            Build(
                Use(Location("lib.xsl", " format=\"xslt\" is-priority=\"1\"")),
                Files(("lib.xsl", Package(Lib, "1.0", 1)))
            )
        );

    [Test]
    public async Task NoLocationFound_NamesThePackageAndTheLocations() =>
        await AssertFails(Use(Location("missing.xsl")), Files(), "missing.xsl");

    [Test]
    public async Task Fetch_GoesThroughTheResolver_DenyByDefault() =>
        await AssertFails(Use(Location("lib.xsl")), null, "lib.xsl");

    [Test]
    public async Task PackageWithAnotherName_IsAnError() =>
        await AssertFails(
            Use(Location("lib.xsl")),
            Files(("lib.xsl", Package("urn:pkg:other", "1.0", 1))),
            "urn:pkg:other"
        );

    [Test]
    public async Task PackageWithAVersionThatDoesNotMatch_IsAnError() =>
        await AssertFails(
            Use(Location("lib.xsl"), "2.*"),
            Files(("lib.xsl", Package(Lib, "1.0", 1))),
            "package-version"
        );

    [Test]
    public async Task OnlyTheFirstLocationThatIsFound_IsChecked() =>
        await AssertFails(
            Use(Location("wrong.xsl") + Location("right.xsl")),
            Files(("wrong.xsl", Package("urn:pkg:other", "1.0", 1)), ("right.xsl", Package(Lib, "1.0", 1))),
            "urn:pkg:other"
        );

    [Test]
    public async Task FormatOtherThanXslt_IsRejectedByName() =>
        await AssertFails(Use(Location("lib.sef", " format=\"vendor:sef\"")), Files(("lib.sef", "x")), "format");

    [Test]
    public async Task MissingHref_IsAnError() => await AssertFails(Use("<xsl:package-location/>"), Files(), "href");

    [Test]
    public async Task InvalidIsPriority_IsAnError() =>
        await AssertFails(Use(Location("lib.xsl", " is-priority=\"maybe\"")), Files(), "is-priority");

    [Test]
    public async Task ChildOfPackageLocation_IsAnError() =>
        await AssertFails(
            Use(
                "<xsl:package-location href=\"lib.xsl\"><xsl:accept component=\"*\" names=\"*\" visibility=\"private\"/></xsl:package-location>"
            ),
            Files(("lib.xsl", Package(Lib, "1.0", 1))),
            "package-location"
        );

    [Test]
    public async Task UnderXslt3_TheElementIsStillRejected()
    {
        var failure = Capture(() =>
            _ = Build(Use(Location("lib.xsl")), Files(("lib.xsl", Package(Lib, "1.0", 1))), null, "xslt3")
        );

        await Assert.That(Messages(failure)).Contains("xsl:accept and xsl:override");
    }

    [Test]
    public async Task LocationOfAPackageThatUsesAnotherPackage_IsResolvedThroughItsOwnLocations() =>
        await AssertPasses(
            Build(
                Use(Location("outer.xsl")),
                Files(
                    (
                        "outer.xsl",
                        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
                            + "<xsl:use-package name=\"urn:pkg:inner\"><xsl:package-location href=\"inner.xsl\"/></xsl:use-package>"
                            + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"f:w()\"/></xsl:function></xsl:package>"
                    ),
                    (
                        "inner.xsl",
                        $"<xsl:package name=\"urn:pkg:inner\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
                            + "<xsl:function name=\"f:w\" visibility=\"public\"><xsl:sequence select=\"1\"/></xsl:function></xsl:package>"
                    )
                )
            )
        );

    private static string Unversioned(string name) =>
        $"<xsl:package name=\"{name}\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"1\"/></xsl:function></xsl:package>";

    [Test]
    public async Task PackageWithoutAVersion_MatchesTheDefaultPattern() =>
        await AssertPasses(Build(Use(Location("lib.xsl")), Files(("lib.xsl", Unversioned(Lib)))));

    [Test]
    public async Task PackageWithoutAVersion_DoesNotMatchAnotherPattern() =>
        await AssertFails(Use(Location("lib.xsl"), "1.*"), Files(("lib.xsl", Unversioned(Lib))), "no package-version");

    [Test]
    public async Task PackageWithANonNumericVersion_DoesNotMatch() =>
        await AssertFails(Use(Location("lib.xsl")), Files(("lib.xsl", Package(Lib, "one", 1))), "does not match");

    [Test]
    public async Task DocumentThatIsNoPackage_IsAnError() =>
        await AssertFails(
            Use(Location("lib.xsl")),
            Files(("lib.xsl", $"<xsl:stylesheet version=\"3.0\" {Xsl}/>")),
            "not a package"
        );

    [Test]
    public async Task IsPriorityValues_AreAllRead() =>
        await AssertPasses(
            Build(
                Use(
                    Location("a.xsl", " is-priority=\"no\"")
                        + Location("b.xsl", " is-priority=\"0\"")
                        + Location("c.xsl", " is-priority=\"yes\"")
                        + Location("d.xsl", " is-priority=\"true\"")
                        + Location("e.xsl", " is-priority=\"false\"")
                ),
                Files(("c.xsl", Package(Lib, "1.0", 1)), ("a.xsl", Package(Lib, "1.0", 2)))
            )
        );

    [Test]
    public async Task UnknownAttribute_IsAnError() =>
        await AssertFails(Use(Location("lib.xsl", " color=\"red\"")), Files(), "color");

    [Test]
    public async Task TextInsideALocation_IsAnError() =>
        await AssertFails(Use("<xsl:package-location href=\"lib.xsl\">text</xsl:package-location>"), Files(), "empty");

    [Test]
    public async Task AttributeInAnotherNamespace_IsIgnored() =>
        await AssertPasses(
            Build(
                Use(Location("lib.xsl", " xmlns:x=\"urn:x\" x:note=\"n\"")),
                Files(("lib.xsl", Package(Lib, "1.0", 1)))
            )
        );

    [Test]
    public async Task UseWhenThatFails_IsReported() =>
        await AssertFails(Use(Location("lib.xsl", " use-when=\"1 +\"")), Files(), "XPath grammar");

    [Test]
    public async Task OtherChildOfUsePackage_NamesTheLocationElement() =>
        await AssertFails(Use("<xsl:variable name=\"v\"/>"), Files(), "xsl:package-location");

    [Test]
    public async Task ResolverCandidate_IsFound_WhenNoLocationIs() =>
        await AssertPasses(
            Build(
                Use(Location("missing.xsl")),
                Files(("resolved.xsl", Package(Lib, "1.0", 1))),
                new Packages("resolved.xsl")
            )
        );

    [Test]
    public async Task SamePackageAtTwoUses_IsLoadedOnce() =>
        await AssertPasses(
            Build(Use(Location("lib.xsl")) + Use(Location("lib.xsl")), Files(("lib.xsl", Package(Lib, "1.0", 1))))
        );

    private static string Static(string name, string value, string kind = "variable") =>
        $"<xsl:{kind} name=\"{name}\" static=\"yes\" select=\"'{value}'\"/>";

    private static string Shadow(string attributes) => $"<xsl:package-location {attributes}/>";

    [Test]
    public async Task ShadowHref_ReadsAStaticVariable() =>
        await AssertPasses(
            Build(
                Static("dir", "lib") + Use(Shadow("_href=\"{$dir}.xsl\"")),
                Files(("lib.xsl", Package(Lib, "1.0", 1)))
            )
        );

    [Test]
    public async Task ShadowHref_ReadsTheValueOfTheCaller() =>
        await AssertPasses(BuildWithParameter(Static("dir", "other", "param"), "dir", "lib"));

    private static ISchematronValidator BuildWithParameter(string parameter, string name, string value) =>
        Builder(Principal("xslt4", parameter + Use(Shadow("_href=\"{$dir}.xsl\""))))
            .WithResolver(Files(("lib.xsl", Package(Lib, "1.0", 1))))
            .WithParameter(name, value)
            .Build();

    [Test]
    public async Task ShadowHref_InAPackage_ReadsItsOwnStaticVariable() =>
        await AssertPasses(
            Build(
                Use(Location("outer.xsl")),
                Files(
                    (
                        "outer.xsl",
                        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
                            + Static("dir", "inner")
                            + "<xsl:use-package name=\"urn:pkg:inner\"><xsl:package-location _href=\"{$dir}.xsl\"/></xsl:use-package>"
                            + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"f:w()\"/></xsl:function></xsl:package>"
                    ),
                    (
                        "inner.xsl",
                        $"<xsl:package name=\"urn:pkg:inner\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
                            + "<xsl:function name=\"f:w\" visibility=\"public\"><xsl:sequence select=\"1\"/></xsl:function></xsl:package>"
                    )
                )
            )
        );

    [Test]
    public async Task ShadowIsPriorityAndFormat_AreEvaluated() =>
        await AssertPasses(
            Build(
                Use(Location("low.xsl", " _is-priority=\"{false()}\" _format=\"{'xslt'}\"")),
                Files(("low.xsl", Package(Lib, "1.0", 2)), ("resolved.xsl", Package(Lib, "1.0", 1))),
                new Packages("resolved.xsl")
            )
        );

    [Test]
    public async Task ShadowFormatOtherThanXslt_IsRejected() =>
        await AssertFails(Use(Location("lib.xsl", " _format=\"{'vendor'}\"")), Files(), "'vendor'");

    [Test]
    public async Task ShadowHrefAndHref_AreXtse0020() =>
        await AssertFails(Use(Location("lib.xsl", " _href=\"lib.xsl\"")), Files(), "shadow attribute '_href'");

    [Test]
    public async Task ShadowHref_DoesNotSeeALaterStaticVariable() =>
        await AssertFails(
            Use(Shadow("_href=\"{$dir}.xsl\"")) + Static("dir", "lib"),
            Files(),
            "not defined in the static context"
        );

    [Test]
    public async Task ShadowAttributeOfAnotherName_IsRejectedByName() =>
        await AssertFails(Use(Location("lib.xsl", " _color=\"red\"")), Files(), "_color");

    private static string PackageWithShadowedLocation =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + Static("dir", "other", "param")
        + "<xsl:use-package name=\"urn:pkg:inner\"><xsl:package-location _href=\"{$dir}.xsl\"/></xsl:use-package>"
        + "<xsl:function name=\"f:v\" visibility=\"public\"><xsl:sequence select=\"f:w()\"/></xsl:function></xsl:package>";

    private static string Inner(int value) =>
        $"<xsl:package name=\"urn:pkg:inner\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">"
        + $"<xsl:function name=\"f:w\" visibility=\"public\"><xsl:sequence select=\"{value}\"/></xsl:function></xsl:package>";

    [Test]
    [Arguments("'inner'")]
    [Arguments("$chosen")]
    public async Task ShadowHref_InAPackage_ReadsTheValueOfTheWithParam(string select) =>
        await AssertPasses(
            Build(
                Static("chosen", "inner")
                    + Use(Location("outer.xsl") + $"<xsl:with-param name=\"dir\" select=\"{select}\"/>"),
                Files(("outer.xsl", PackageWithShadowedLocation), ("inner.xsl", Inner(1)), ("other.xsl", Inner(2)))
            )
        );
}
