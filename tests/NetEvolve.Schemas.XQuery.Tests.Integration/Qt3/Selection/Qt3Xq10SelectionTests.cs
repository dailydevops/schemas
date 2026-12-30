namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The selection logic of the XQuery runner for both language levels, asserted on small catalog fixtures; no network.</summary>
public class Qt3Xq10SelectionTests
{
    private static Qt3Xq10Selection Select(string setBody, XQueryVersion level = XQueryVersion.V10, string set = "set")
    {
        using var temp = new TempDirectory();
        return Qt3Xq10Selector.Select(WriteSuite(temp, (set, setBody)), level);
    }

    private static Qt3Xq10Selection SelectCase(string dependencies, string result = "<assert-true/>") =>
        Select(TestCase("c1", dependencies, result));

    [Test]
    [Arguments("XQ10", true)]
    [Arguments("XQ10+", true)]
    [Arguments("XP20 XQ10", true)]
    [Arguments("XQ10+ XP20+", true)]
    [Arguments("XQ10 XQ30", true)]
    [Arguments("XQ30+", false)]
    [Arguments("XQ30", false)]
    [Arguments("XQ31+", false)]
    [Arguments("XP30+ XQ30+", false)]
    [Arguments("XP20+", false)]
    [Arguments("XP20", false)]
    [Arguments("XT30+", false)]
    public async Task Select_SpecToken_SelectsOnlyXQuery10(string spec, bool selected)
    {
        var selection = SelectCase(Dependency("spec", spec));

        await Assert.That(selection.Cases.Selected.Count).IsEqualTo(selected ? 1 : 0);
        await Assert.That(selection.NotApplicable).IsEqualTo(selected ? 0 : 1);
        await Assert.That(selection.Cases.Excluded).IsEmpty();
    }

    [Test]
    [Arguments("XQ30", true)]
    [Arguments("XQ30+", true)]
    [Arguments("XQ10+", true)]
    [Arguments("XQ10 XQ30", true)]
    [Arguments("XP30+ XQ30+", true)]
    [Arguments("XQ10", false)]
    [Arguments("XQ31", false)]
    [Arguments("XQ31+", false)]
    [Arguments("XP20+", false)]
    [Arguments("XP30+", false)]
    [Arguments("XT30+", false)]
    public async Task Select_SpecToken_SelectsOnlyXQuery30(string spec, bool selected)
    {
        var selection = Select(TestCase("c1", Dependency("spec", spec)), XQueryVersion.V30);

        await Assert.That(selection.Cases.Selected.Count).IsEqualTo(selected ? 1 : 0);
        await Assert.That(selection.NotApplicable).IsEqualTo(selected ? 0 : 1);
        await Assert.That(selection.Cases.Excluded).IsEmpty();
    }

    [Test]
    [Arguments("XQ31", true)]
    [Arguments("XQ31+", true)]
    [Arguments("XQ30+", true)]
    [Arguments("XQ10+", true)]
    [Arguments("XQ10 XQ31", true)]
    [Arguments("XP31+ XQ31+", true)]
    [Arguments("XQ30", false)]
    [Arguments("XQ10", false)]
    [Arguments("XQ40+", false)]
    [Arguments("XP20+", false)]
    [Arguments("XP31+", false)]
    [Arguments("XT30+", false)]
    public async Task Select_SpecToken_SelectsOnlyXQuery31(string spec, bool selected)
    {
        var selection = Select(TestCase("c1", Dependency("spec", spec)), XQueryVersion.V31);

        await Assert.That(selection.Cases.Selected.Count).IsEqualTo(selected ? 1 : 0);
        await Assert.That(selection.NotApplicable).IsEqualTo(selected ? 0 : 1);
        await Assert.That(selection.Cases.Excluded).IsEmpty();
    }

    // One catalog, three levels: the 1.0 and 3.0 selections do not move when the 3.1 level is added.
    [Test]
    [Arguments(XQueryVersion.V10, new[] { "set/a-xq10", "set/b-xq10plus", "set/h-inherits" }, 5)]
    [Arguments(XQueryVersion.V30, new[] { "set/b-xq10plus", "set/c-xq30", "set/d-xq30plus", "set/h-inherits" }, 4)]
    [Arguments(
        XQueryVersion.V31,
        new[] { "set/b-xq10plus", "set/d-xq30plus", "set/e-xq31", "set/f-xq31plus", "set/h-inherits" },
        3
    )]
    public async Task Select_CatalogWithAllLevels_SelectsTheCasesOfEachLevel(
        XQueryVersion level,
        string[] expected,
        int notApplicable
    )
    {
        var selection = Select(
            Dependency("spec", "XQ10+ XQ30+ XQ31+")
                + TestCase("h-inherits")
                + TestCase("a-xq10", Dependency("spec", "XQ10"))
                + TestCase("b-xq10plus", Dependency("spec", "XQ10+"))
                + TestCase("c-xq30", Dependency("spec", "XQ30"))
                + TestCase("d-xq30plus", Dependency("spec", "XQ30+"))
                + TestCase("e-xq31", Dependency("spec", "XQ31"))
                + TestCase("f-xq31plus", Dependency("spec", "XQ31+"))
                + TestCase("g-xpath", Dependency("spec", "XP31+")),
            level
        );

        await Assert.That(selection.Cases.Selected.Select(c => c.Id)).IsEquivalentTo(expected);
        await Assert.That(selection.NotApplicable).IsEqualTo(notApplicable);
    }

    [Test]
    [Arguments("higherOrderFunctions")]
    [Arguments("moduleImport")]
    public async Task Select_XQuery31_IncludesTheOptionalFeature(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ31+") + Dependency("feature", feature)),
            XQueryVersion.V31
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    [Arguments("schemaImport")]
    [Arguments("staticTyping")]
    [Arguments("serialization")]
    [Arguments("non_unicode_codepoint_collation")]
    public async Task Select_XQuery31_KeepsTheExclusions(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ31+") + Dependency("feature", feature)),
            XQueryVersion.V31
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
    }

    [Test]
    [Arguments("treat-as-26")]
    [Arguments("treat-as-27")]
    public async Task Select_XQuery31_IncludesTheOneArgumentStringJoinCases(string name)
    {
        var selection = Select(TestCase(name, Dependency("spec", "XQ10+")), XQueryVersion.V31, "prod-TreatExpr");

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    [Arguments("higherOrderFunctions")]
    [Arguments("moduleImport")]
    public async Task Select_XQuery30_IncludesTheOptionalFeature(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ30+") + Dependency("feature", feature)),
            XQueryVersion.V30
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    [Arguments("schemaImport")]
    [Arguments("staticTyping")]
    [Arguments("serialization")]
    [Arguments("non_unicode_codepoint_collation")]
    public async Task Select_XQuery30_KeepsTheExclusions(string feature)
    {
        var selection = Select(
            TestCase("c1", Dependency("spec", "XQ30+") + Dependency("feature", feature)),
            XQueryVersion.V30
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
    }

    [Test]
    [Arguments("treat-as-26")]
    [Arguments("treat-as-27")]
    public async Task Select_XQuery30_IncludesTheOneArgumentStringJoinCases(string name)
    {
        var selection = Select(TestCase(name, Dependency("spec", "XQ10+")), XQueryVersion.V30, "prod-TreatExpr");

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_CaseWithoutSpecDependency_IsNotApplicable()
    {
        var selection = Select(TestCase("c1"));

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.NotApplicable).IsEqualTo(1);
    }

    [Test]
    public async Task Select_SetAndCaseSpecDependencies_AreAnded()
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + TestCase("ok", Dependency("spec", "XQ10+"))
                + TestCase("inherits")
                + TestCase("later", Dependency("spec", "XQ30+"))
                + TestCase("xpath-only", Dependency("spec", "XP20+"))
        );

        await Assert.That(selection.Cases.Selected.Select(c => c.Id)).IsEquivalentTo(["set/ok", "set/inherits"]);
        await Assert.That(selection.NotApplicable).IsEqualTo(2);
    }

    [Test]
    public async Task Select_SpecDependencyNotSatisfied_Negates()
    {
        var selection = Select(TestCase("absent", Dependency("spec", "XQ10", "false") + Dependency("spec", "XQ10+")));

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.NotApplicable).IsEqualTo(1);
    }

    [Test]
    [Arguments("schemaImport", "schema-aware")]
    [Arguments("schemaValidation", "schema-aware")]
    [Arguments("staticTyping", "static typing")]
    [Arguments("serialization", "serialization")]
    [Arguments("XQUpdate", "Update")]
    [Arguments("Scripting", "Scripting")]
    [Arguments("FullText", "Full Text")]
    public async Task Select_FeatureOfAnExcludedArea_IsExcludedWithReason(string feature, string area)
    {
        var selection = SelectCase(Dependency("spec", "XQ10+") + Dependency("feature", feature));

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].CaseId).IsEqualTo("set/c1");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains($"feature {feature}");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains(area);
    }

    [Test]
    public async Task Select_FeatureDependencyNotSatisfied_StaysSelected()
    {
        var selection = SelectCase(Dependency("spec", "XQ10+") + Dependency("feature", "schemaImport", "false"));

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_SetLevelFeature_ExcludesEveryCaseOfTheSet()
    {
        var selection = Select(
            Dependency("spec", "XQ10+") + Dependency("feature", "schemaImport") + TestCase("a") + TestCase("b")
        );

        await Assert.That(selection.Cases.Excluded.Select(e => e.CaseId)).IsEquivalentTo(["set/a", "set/b"]);
    }

    [Test]
    [Arguments("<serialization-matches>x</serialization-matches>")]
    [Arguments("<assert-serialization-error code=\"SENR0001\"/>")]
    [Arguments("<any-of><assert-true/><serialization-matches>x</serialization-matches></any-of>")]
    [Arguments("<all-of><assert-true/><any-of><assert-serialization-error code=\"SEPM0004\"/></any-of></all-of>")]
    public async Task Select_SerializationAssertion_IsExcludedAlsoInsideACompoundAssertion(string result)
    {
        var selection = SelectCase(Dependency("spec", "XQ10+"), result);

        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("serialization");
    }

    [Test]
    [Arguments("collection('urn:c')")]
    [Arguments("fn:collection()")]
    [Arguments("count(fn:uri-collection('urn:c'))")]
    public async Task Select_QueryThatUsesACollection_IsExcludedWithReason(string query)
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + $"<test-case name=\"c1\"><test>{query}</test><result><assert-true/></result></test-case>"
        );

        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("fn:collection");
    }

    [Test]
    public async Task Select_CaseWithModuleFiles_StaysSelected_BecauseTheRunnerServesTheModules()
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + "<test-case name=\"m\"><module uri=\"urn:m\" file=\"m.xq\"/><test>1</test><result><assert-true/></result></test-case>"
                + "<environment name=\"mods\"><module uri=\"urn:m\" file=\"m.xq\"/></environment>"
                + "<test-case name=\"viaEnv\"><environment ref=\"mods\"/><test>1</test><result><assert-true/></result></test-case>"
        );

        await Assert.That(selection.Cases.Selected.Select(c => c.Id)).IsEquivalentTo(["set/m", "set/viaEnv"]);
        await Assert.That(selection.Cases.Excluded).IsEmpty();
    }

    [Test]
    [Arguments("xml-version", "1.1", "XML 1.1")]
    [Arguments("xml-version", "1.0:4-", "XML 1.0 fourth edition")]
    [Arguments("xsd-version", "1.1", "XSD 1.1")]
    [Arguments("feature", "non_unicode_codepoint_collation", "collation")]
    public async Task Select_HostLimitOfTheXPathRunner_IsExcludedWithTheSameReason(
        string type,
        string value,
        string text
    )
    {
        var selection = SelectCase(Dependency("spec", "XQ10+") + Dependency(type, value));

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains(text);
    }

    [Test]
    [Arguments("xs:date('25252734927766555-07-28-14:00') + xs:dayTimeDuration('PT24H')")]
    [Arguments("'-25252734927766555-06-06' cast as xs:date")]
    public async Task Select_QueryWithAYearAtTheSeventeenDigitLimit_IsExcludedAsADocumentedLimitation(string query)
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + $"<test-case name=\"c1\"><test>{query}</test><result><error code=\"FODT0001\"/></result></test-case>"
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("17 digits");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("#889");
    }

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Select_OverflowCaseWithinTheYearLimit_IsExcludedAtEveryLevel(XQueryVersion level)
    {
        using var temp = new TempDirectory();
        var selection = Qt3Xq10Selector.Select(
            WriteSuite(
                temp,
                (
                    "op-subtract-yearMonthDuration-from-dateTime",
                    Dependency("spec", "XQ10+")
                        + "<test-case name=\"cbcl-subtract-yearMonthDuration-from-dateTime-002\"><test>xs:dateTime('-25252734927766554-05-12T12:59:00') + xs:yearMonthDuration('-P3214267297Y')</test><result><error code=\"FODT0001\"/></result></test-case>"
                )
            ),
            level
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("17 digits");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("#889");
    }

    [Test]
    [Arguments("treat-as-26")]
    [Arguments("treat-as-27")]
    public async Task Select_TreatAsCaseWithOneArgumentStringJoin_IsExcludedAsAnXPath30Function(string name)
    {
        using var temp = new TempDirectory();
        var selection = Qt3Xq10Selector.Select(
            WriteSuite(
                temp,
                (
                    "prod-TreatExpr",
                    Dependency("spec", "XQ10+")
                        + $"<test-case name=\"{name}\"><test>string-join(('a') treat as xs:string*)</test><result><error code=\"XPDY0050\"/></result></test-case>"
                )
            )
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].CaseId).IsEqualTo($"prod-TreatExpr/{name}");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("one-argument fn:string-join");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("XPath 3.0");
    }

    [Test]
    [Arguments("fn-subsequence", "fn-subsequence-mix-args-025", "XQ10+", "simple map")]
    [Arguments("prod-DirElemContent", "K2-DirectConElemContent-35", "XQ10", "construction mode")]
    public async Task Select_DocumentedDeviationOfXQuery10_IsExcluded(
        string set,
        string name,
        string spec,
        string reason
    )
    {
        var selection = Select(TestCase(name, Dependency("spec", spec)), set: set);

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains(reason);
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("#2933");
    }

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Select_SimpleMapCaseAfterXQuery10_StaysSelected(XQueryVersion level)
    {
        var selection = Select(
            TestCase("fn-subsequence-mix-args-025", Dependency("spec", "XQ10+")),
            level,
            "fn-subsequence"
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    [Arguments("fn-normalize-unicode-11", "5.2", XQueryVersion.V10)]
    [Arguments("fn-normalize-unicode-11-6-0", "6.0", XQueryVersion.V10)]
    [Arguments("fn-normalize-unicode-11-6-2", "6.2", XQueryVersion.V30)]
    [Arguments("fn-normalize-unicode-11", "5.2", XQueryVersion.V31)]
    public async Task Select_NormalizeUnicodeCaseOfAnOldUnicodeVersion_IsExcluded(
        string name,
        string version,
        XQueryVersion level
    )
    {
        var selection = Select(
            TestCase(name, Dependency("spec", "XQ10+") + Dependency("unicode-version", version)),
            level,
            "fn-normalize-unicode"
        );

        await Assert.That(selection.Cases.Selected).IsEmpty();
        await Assert.That(selection.Cases.Excluded).HasSingleItem();
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("pinned Unicode");
        await Assert.That(selection.Cases.Excluded[0].Reason).Contains("#3292");
    }

    [Test]
    public async Task Select_OtherCaseWithAUnicodeVersionDependency_StaysSelected()
    {
        var selection = SelectCase(Dependency("spec", "XQ10+") + Dependency("unicode-version", "6.2"));

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_OtherTreatAsCase_StaysSelected()
    {
        using var temp = new TempDirectory();
        var selection = Qt3Xq10Selector.Select(
            WriteSuite(
                temp,
                (
                    "prod-TreatExpr",
                    Dependency("spec", "XQ10+")
                        + "<test-case name=\"treat-as-25\"><test>1 treat as xs:integer</test><result><assert-true/></result></test-case>"
                )
            )
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_QueryWithAShorterYear_StaysSelected()
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + "<test-case name=\"c1\"><test>xs:date(&quot;2525-07-28&quot;)</test><result><assert-true/></result></test-case>"
        );

        await Assert.That(selection.Cases.Selected).HasSingleItem();
    }

    [Test]
    public async Task Select_NotApplicableSpecWinsOverAnExcludedFeature()
    {
        var selection = SelectCase(Dependency("spec", "XQ30+") + Dependency("feature", "schemaImport"));

        await Assert.That(selection.Cases.Excluded).IsEmpty();
        await Assert.That(selection.NotApplicable).IsEqualTo(1);
    }

    [Test]
    public async Task Select_EveryExclusion_NamesItsReason()
    {
        var selection = Select(
            Dependency("spec", "XQ10+")
                + TestCase("a", Dependency("feature", "schemaImport"))
                + TestCase("b", Dependency("feature", "staticTyping"))
                + TestCase("c", result: "<serialization-matches>x</serialization-matches>")
        );

        await Assert.That(selection.Cases.Excluded).Count().IsEqualTo(3);
        await Assert.That(selection.Cases.Excluded.All(e => e.Reason.Length > 0)).IsTrue();
    }

    [Test]
    public async Task Exclusions_EveryEntry_NamesAReasonAndADecision()
    {
        var entries = Qt3Xq10Exclusions.Entries;

        await Assert.That(entries).IsNotEmpty();
        await Assert.That(entries.All(e => !string.IsNullOrWhiteSpace(e.Reason))).IsTrue();
        await Assert.That(entries.All(e => !string.IsNullOrWhiteSpace(e.Decision))).IsTrue();
        await Assert.That(entries.Select(e => $"{e.Kind} {e.Match}").Distinct().Count()).IsEqualTo(entries.Count);
    }

    [Test]
    [Arguments("Update")]
    [Arguments("Scripting")]
    [Arguments("Full Text")]
    [Arguments("schema-aware")]
    [Arguments("static typing")]
    [Arguments("serialization")]
    [Arguments("fn:collection")]
    public async Task Exclusions_EveryAreaOfDecisionD5_HasAnEntry(string area) =>
        await Assert
            .That(Qt3Xq10Exclusions.Entries.Any(e => e.Reason.Contains(area, StringComparison.Ordinal)))
            .IsTrue();
}
