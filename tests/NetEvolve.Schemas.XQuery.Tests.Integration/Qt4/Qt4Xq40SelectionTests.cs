namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The selection logic of the XQuery runner for the level 4.0, and for every other level on the same catalog fixture; no network.</summary>
public class Qt4Xq40SelectionTests
{
    private static Qt3Xq10Selection Select(string setBody, XQueryVersion level, string set = "set")
    {
        using var temp = new TempDirectory();
        return Qt3Xq10Selector.Select(WriteSuite(temp, (set, setBody)), level);
    }

    [Test]
    [Arguments("XQ40", true)]
    [Arguments("XQ40+", true)]
    [Arguments("XQ31+", true)]
    [Arguments("XQ30+", true)]
    [Arguments("XQ10+", true)]
    [Arguments("XP40+ XQ40+", true)]
    [Arguments("XQ40+ XP40+", true)]
    [Arguments("XP20+ XQ10+", true)]
    [Arguments("XQ10 XQ30 XQ31", false)]
    [Arguments("XQ10", false)]
    [Arguments("XQ30", false)]
    [Arguments("XQ31", false)]
    [Arguments("XP40+", false)]
    [Arguments("XP31+", false)]
    [Arguments("XQUF10+", false)]
    [Arguments("XT40+", false)]
    public async Task Select_SpecToken_SelectsOnlyXQuery40(string spec, bool selected)
    {
        var selection = Select(TestCase("c1", Dependency("spec", spec)), XQueryVersion.V40);

        await Assert.That(selection.Cases.Selected.Count).IsEqualTo(selected ? 1 : 0);
        await Assert.That(selection.NotApplicable).IsEqualTo(selected ? 0 : 1);
        await Assert.That(selection.Cases.Excluded).IsEmpty();
    }

    [Test]
    public async Task Select_CaseWhoseOutcomeDependsOnTheOperatingSystem_IsExcluded()
    {
        var selection = Select(
            TestCase("EXPath-file-listRoots-002", Dependency("spec", "XQ40+")),
            XQueryVersion.V40,
            "file-list-roots"
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("drive");
    }

    // #3574: the run grants file access to the file test sets only, and this case needs it outside of them
    [Test]
    public async Task Select_XQuery40_ExcludesTheCaseThatNeedsFileAccessOutsideTheFileTestSets()
    {
        var selection = Select(
            TestCase("fn-system-properties-supports-file-library", Dependency("spec", "XQ40+"))
                + TestCase("fn-system-properties-supports-file-library-false", Dependency("spec", "XQ40+")),
            XQueryVersion.V40,
            "fn-system-properties"
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
        await Assert
            .That(selection.Cases.Selected[0].Id)
            .IsEqualTo("fn-system-properties/fn-system-properties-supports-file-library-false");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("file access");
    }

    // One catalog, four levels: the 1.0, 3.0 and 3.1 selections do not move when the 4.0 level is added.
    [Test]
    [Arguments(XQueryVersion.V10, new[] { "set/a-xq10", "set/b-xq10plus", "set/i-inherits" }, 6)]
    [Arguments(XQueryVersion.V30, new[] { "set/b-xq10plus", "set/c-xq30", "set/d-xq30plus", "set/i-inherits" }, 5)]
    [Arguments(
        XQueryVersion.V31,
        new[] { "set/b-xq10plus", "set/d-xq30plus", "set/e-xq31", "set/f-xq31plus", "set/i-inherits" },
        4
    )]
    [Arguments(
        XQueryVersion.V40,
        new[] { "set/b-xq10plus", "set/d-xq30plus", "set/f-xq31plus", "set/g-xq40plus", "set/i-inherits" },
        4
    )]
    public async Task Select_CatalogWithAllLevels_SelectsTheCasesOfEachLevel(
        XQueryVersion level,
        string[] expected,
        int notApplicable
    )
    {
        var selection = Select(
            Dependency("spec", "XQ10+ XQ30+ XQ31+ XQ40+")
                + TestCase("i-inherits")
                + TestCase("a-xq10", Dependency("spec", "XQ10"))
                + TestCase("b-xq10plus", Dependency("spec", "XQ10+"))
                + TestCase("c-xq30", Dependency("spec", "XQ30"))
                + TestCase("d-xq30plus", Dependency("spec", "XQ30+"))
                + TestCase("e-xq31", Dependency("spec", "XQ31"))
                + TestCase("f-xq31plus", Dependency("spec", "XQ31+"))
                + TestCase("g-xq40plus", Dependency("spec", "XQ40+"))
                + TestCase("h-xpath", Dependency("spec", "XP40+")),
            level
        );

        await Assert.That(selection.Cases.Selected.Select(c => c.Id)).IsEquivalentTo(expected);
        await Assert.That(selection.NotApplicable).IsEqualTo(notApplicable);
    }

    [Test]
    [Arguments("higherOrderFunctions")]
    [Arguments("moduleImport")]
    public async Task Select_XQuery40_IncludesTheOptionalFeature(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ40+") + Dependency("feature", feature)),
            XQueryVersion.V40
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    [Arguments("XQUpdate")]
    [Arguments("Scripting")]
    [Arguments("FullText")]
    [Arguments("schemaImport")]
    [Arguments("staticTyping")]
    [Arguments("serialization")]
    [Arguments("namespace-axis")]
    [Arguments("non_unicode_codepoint_collation")]
    public async Task Select_XQuery40_KeepsTheExclusions(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ40+") + Dependency("feature", feature)),
            XQueryVersion.V40
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
    }

    [Test]
    [Arguments("treat-as-26")]
    [Arguments("treat-as-27")]
    public async Task Select_XQuery40_IncludesTheOneArgumentStringJoinCases(string name)
    {
        var selection = Select(TestCase(name, Dependency("spec", "XQ10+")), XQueryVersion.V40, "prod-TreatExpr");

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_XQuery40_ExcludesTheCaseOfAnUnsatisfiedSpecDependency()
    {
        var selection = Select(TestCase("c1", Dependency("spec", "XQ40+", "false")), XQueryVersion.V40);

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.NotApplicable).IsEqualTo(1);
    }
}
