namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Linq;
using System.Threading.Tasks;

/// <summary>The selection of the streaming test sets and the exclusion of the cases that cannot apply to this library.</summary>
public class Xslt30SelectorTests
{
    private static string CaseXml(string name) =>
        $"<test-case name=\"{name}\"><description/><test><initial-template name=\"t\"/></test><result><assert>true()</assert></result></test-case>";

    [Test]
    public async Task Select_TakesSetsByNamePrefixOrByPathUnderTestsStrm_AndNoOthers()
    {
        using var fixture = new Xslt30Fixture();
        _ = fixture.WriteCatalog(
            ("strm-by-name", "tests/misc/strm-by-name/_set.xml"),
            ("sf-by-path", "tests/strm/sf-by-path/_set.xml"),
            ("fn-other", "tests/fn/other/_set.xml"),
            ("mixed-strm", "tests/misc/mixed/_set.xml")
        );
        foreach (
            var (name, file) in new[]
            {
                ("strm-by-name", "tests/misc/strm-by-name/_set.xml"),
                ("sf-by-path", "tests/strm/sf-by-path/_set.xml"),
                ("fn-other", "tests/fn/other/_set.xml"),
                ("mixed-strm", "tests/misc/mixed/_set.xml"),
            }
        )
        {
            _ = fixture.WriteSet(file, name, CaseXml("c1"));
        }

        var selection = Xslt30Selector.Select(fixture.Root);

        await Assert
            .That(selection.TestSets.Select(s => s.Name).ToArray())
            .IsEquivalentTo(["strm-by-name", "sf-by-path"]);
        await Assert
            .That(selection.Cases.Select(c => c.Id).ToArray())
            .IsEquivalentTo(["sf-by-path/c1", "strm-by-name/c1"]);
    }

    [Test]
    public async Task Select_ExcludesCasesThatNeedASchemaAwareProcessor_WithTheReason()
    {
        using var fixture = new Xslt30Fixture();
        _ = fixture.WriteCatalog(("sf-a", "tests/strm/sf-a/_set.xml"));
        _ = fixture.WriteSet(
            "tests/strm/sf-a/_set.xml",
            "sf-a",
            CaseXml("plain")
                + "<test-case name=\"schema\"><description/><dependencies><feature value=\"schema_aware\"/></dependencies><test><initial-template name=\"t\"/></test><result><assert>true()</assert></result></test-case>"
                + "<test-case name=\"not-schema\"><description/><dependencies><feature value=\"schema_aware\" satisfied=\"false\"/></dependencies><test><initial-template name=\"t\"/></test><result><assert>true()</assert></result></test-case>"
        );

        var selection = Xslt30Selector.Select(fixture.Root);

        await Assert
            .That(selection.Cases.Select(c => c.Id).ToArray())
            .IsEquivalentTo(["sf-a/not-schema", "sf-a/plain"]);
        var excluded = selection.Exclusions.Single();
        await Assert.That(excluded.CaseId).IsEqualTo("sf-a/schema");
        await Assert.That(excluded.Reason).Contains("is-schema-aware");
    }

    [Test]
    public async Task Select_ExcludesAWholeSet_WhenTheSetDependencyIsUnmet()
    {
        using var fixture = new Xslt30Fixture();
        _ = fixture.WriteCatalog(("sf-b", "tests/strm/sf-b/_set.xml"));
        _ = fixture.WriteSet(
            "tests/strm/sf-b/_set.xml",
            "sf-b",
            CaseXml("one") + CaseXml("two"),
            "<dependencies><feature value=\"schema_aware\"/></dependencies>"
        );

        var selection = Xslt30Selector.Select(fixture.Root);

        await Assert.That(selection.Cases).IsEmpty();
        await Assert
            .That(selection.Exclusions.Select(e => e.CaseId).ToArray())
            .IsEquivalentTo(["sf-b/one", "sf-b/two"]);
    }

    [Test]
    [Arguments("XSLT10", false)]
    [Arguments("XSLT20", false)]
    [Arguments("XSLT30", true)]
    [Arguments("XSLT30+", true)]
    [Arguments("XSLT20+", true)]
    public async Task Select_AppliesTheSpecDependencyOnlyToVersionsThatCannotRunAXslt3Case(string spec, bool selected)
    {
        using var fixture = new Xslt30Fixture();
        _ = fixture.WriteCatalog(("sf-c", "tests/strm/sf-c/_set.xml"));
        _ = fixture.WriteSet(
            "tests/strm/sf-c/_set.xml",
            "sf-c",
            CaseXml("one"),
            $"<dependencies><spec value=\"{spec}\"/></dependencies>"
        );

        var selection = Xslt30Selector.Select(fixture.Root);

        await Assert.That(selection.Cases.Count).IsEqualTo(selected ? 1 : 0);
    }

    [Test]
    public async Task Select_GivesEveryExclusionAReason()
    {
        using var fixture = new Xslt30Fixture();
        _ = fixture.WriteCatalog(("sf-d", "tests/strm/sf-d/_set.xml"));
        _ = fixture.WriteSet(
            "tests/strm/sf-d/_set.xml",
            "sf-d",
            CaseXml("one"),
            "<dependencies><spec value=\"XSLT10\"/></dependencies>"
        );

        var selection = Xslt30Selector.Select(fixture.Root);

        await Assert.That(selection.Exclusions.All(e => !string.IsNullOrWhiteSpace(e.Reason))).IsTrue();
    }
}
