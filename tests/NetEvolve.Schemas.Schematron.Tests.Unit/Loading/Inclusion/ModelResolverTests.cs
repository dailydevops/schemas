namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion.InclusionFixture;

public class ModelResolverTests
{
    private static List<string> Ids(IReadOnlyList<SchematronPatternBase> patterns)
    {
        var ids = new List<string>();
        foreach (var pattern in patterns)
        {
            ids.Add(pattern.Id ?? "?");
        }

        return ids;
    }

    [Test]
    public async Task Include_TwoLevels_MergesIntoOneModel()
    {
        var files = new FakeResources()
            .Add("file:///s/lib/a.sch", Library(Include("b.sch") + Pattern("a-pattern")))
            .Add("file:///s/lib/b.sch", Pattern("b-pattern"));

        var outcome = Resolve(Schema(Include("lib/a.sch") + Pattern("own"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Problems.Count).IsEqualTo(0);
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["b-pattern", "a-pattern", "own"]);
        await Assert.That(outcome.Schema.Patterns[0].Location.Source).IsEqualTo("file:///s/lib/b.sch");
        await Assert.That(outcome.Schema.Patterns[2].Location.Source).IsEqualTo(RootId);
        await Assert.That(outcome.Schema.Includes.Count).IsEqualTo(0);
        await Assert.That(files.Requests).IsEquivalentTo(["file:///s/lib/a.sch", "file:///s/lib/b.sch"]);
    }

    [Test]
    public async Task Include_PatternAtSchemaLevel_SplicesAtThePositionOfTheInclude()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Pattern("px"));

        var outcome = Resolve(Schema(Pattern("p1") + Include("x.sch") + Pattern("p2")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["p1", "px", "p2"]);
    }

    [Test]
    public async Task Include_RuleInPattern_SplicesAtThePositionOfTheInclude()
    {
        var files = new FakeResources().Add("file:///s/r.sch", Rule("included", AssertEl("1")));

        var outcome = Resolve(
            Schema(Pattern("p", Rule("first", AssertEl("1")) + Include("r.sch") + Rule("last", AssertEl("1")))),
            files
        );

        var rules = outcome.Schema.Patterns[0].Rules;
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rules.Count).IsEqualTo(3);
        await Assert.That(rules[0].Context).IsEqualTo("first");
        await Assert.That(rules[1].Context).IsEqualTo("included");
        await Assert.That(rules[1].Location.Source).IsEqualTo("file:///s/r.sch");
        await Assert.That(rules[2].Context).IsEqualTo("last");
        await Assert.That(outcome.Schema.Patterns[0].Includes.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Include_AssertInRule_ReplacesTheIncludeInTheItems()
    {
        var files = new FakeResources().Add("file:///s/a.sch", AssertEl("included"));

        var outcome = Resolve(
            Schema(Pattern("p", Rule("c", AssertEl("before") + Include("a.sch") + AssertEl("after")))),
            files
        );

        var items = outcome.Schema.Patterns[0].Rules[0].Items;
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(items.Count).IsEqualTo(3);
        await Assert.That(((SchematronAssert)items[0]).Test).IsEqualTo("before");
        await Assert.That(((SchematronAssert)items[1]).Test).IsEqualTo("included");
        await Assert.That(((SchematronAssert)items[2]).Test).IsEqualTo("after");
    }

    [Test]
    public async Task Include_Library_MergesEveryPartAtItsPosition()
    {
        const string library = """
            <library xmlns="http://purl.oclc.org/dsdl/schematron" xmlns:x="urn:x">
              <param name="pp"/>
              <let name="b" value="3"/>
              <rules><rule abstract="true" id="ar"><assert test="t"/></rule></rules>
              <diagnostics><diagnostic id="d1">x</diagnostic></diagnostics>
              <properties><property id="pr1">y</property></properties>
              <x:decl/>
              <pattern id="lp"/>
            </library>
            """;
        var files = new FakeResources().Add("file:///s/lib.sch", library);
        var root = Schema(
            "<let name=\"a\" value=\"1\"/>"
                + Include("lib.sch")
                + "<let name=\"z\" value=\"2\"/>"
                + "<pattern id=\"own\"/>"
                + "<diagnostics><diagnostic id=\"d0\">o</diagnostic></diagnostics>"
                + "<properties><property id=\"pr0\">o</property></properties>",
            Edition2025
        );

        var outcome = Resolve(root, files);

        var schema = outcome.Schema;
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(schema.Patterns)).IsEquivalentTo(["lp", "own"]);
        await Assert.That(schema.Lets[0].Name).IsEqualTo("a");
        await Assert.That(schema.Lets[1].Name).IsEqualTo("b");
        await Assert.That(schema.Lets[2].Name).IsEqualTo("z");
        await Assert.That(schema.Parameters.Count).IsEqualTo(1);
        await Assert.That(schema.Parameters[0].Name).IsEqualTo("pp");
        await Assert.That(schema.Rules.Count).IsEqualTo(1);
        await Assert.That(schema.Rules[0].Rules[0].Id).IsEqualTo("ar");
        await Assert.That(schema.Diagnostics!.Items.Count).IsEqualTo(2);
        await Assert.That(schema.Diagnostics!.Location.Source).IsEqualTo(RootId);
        await Assert.That(schema.Properties!.Items.Count).IsEqualTo(2);
        await Assert.That(schema.ForeignElements.Count).IsEqualTo(1);
        await Assert.That(schema.ForeignElements[0].LocalName).IsEqualTo("decl");
    }

    [Test]
    public async Task Include_LibraryWithoutOwnDiagnostics_AddsTheLibraryDiagnostics()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library(
                "<diagnostics><diagnostic id=\"d1\">x</diagnostic></diagnostics><properties><property id=\"p1\">y</property></properties>"
            )
        );

        var outcome = Resolve(Schema(Include("lib.sch") + Pattern("p"), Edition2025), files);

        await Assert.That(outcome.Schema.Diagnostics!.Items.Count).IsEqualTo(1);
        await Assert.That(outcome.Schema.Diagnostics!.Location.Source).IsEqualTo("file:///s/lib.sch");
        await Assert.That(outcome.Schema.Properties!.Items.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Include_Library_IsReadUnderTheEditionOfTheIncludingSchema()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(Pattern("p")));

        var outcome = Resolve(Schema(Include("lib.sch") + Pattern("own")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.EditionMismatch);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo("file:///s/lib.sch");
    }

    [Test]
    public async Task Include_GroupRoot_In2025Schema_IsMerged()
    {
        var files = new FakeResources().Add("file:///s/g.sch", El("group", " id=\"g1\"", string.Empty));

        var outcome = Resolve(Schema(Include("g.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].IsGroup).IsTrue();
    }

    [Test]
    public async Task Include_GroupRoot_In2016Schema_ReportsEditionMismatch()
    {
        var files = new FakeResources().Add("file:///s/g.sch", El("group", " id=\"g1\"", string.Empty));

        var outcome = Resolve(Schema(Include("g.sch")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.EditionMismatch);
    }

    [Test]
    public async Task Include_GroupWithRuleInclude_ResolvesTheRuleInTheGroup()
    {
        var files = new FakeResources()
            .Add("file:///s/g.sch", El("group", " id=\"g1\"", Include("r.sch")))
            .Add("file:///s/r.sch", Rule("rc", AssertEl("1")));

        var outcome = Resolve(Schema(Include("g.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].IsGroup).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].Rules[0].Context).IsEqualTo("rc");
    }

    [Test]
    public async Task Include_NestedInsideRulesContainerAndAbstractRule_IsResolved()
    {
        var files = new FakeResources().Add("file:///s/a.sch", AssertEl("viaInclude"));
        var root = Schema(
            $"<rules><rule abstract=\"true\" id=\"ar\">{Include("a.sch")}</rule></rules>{Pattern("p")}",
            Edition2025
        );

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Rules[0].Rules[0].Items.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Extends_Href_MergesAtRulePosition()
    {
        const string library = """
            <library xmlns="http://purl.oclc.org/dsdl/schematron">
              <rules>
                <rule abstract="true" id="r1">
                  <let name="v" value="1"/>
                  <assert test="fromLibrary"/>
                </rule>
              </rules>
            </library>
            """;
        var files = new FakeResources().Add("file:///s/lib.sch", library);
        var root = Schema(
            Pattern(
                "p",
                Rule("x", $"{AssertEl("before")}<extends href=\"lib.sch\"/><report test=\"after\">r</report>")
            ),
            Edition2025
        );

        var outcome = Resolve(root, files);

        var rule = outcome.Schema.Patterns[0].Rules[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rule.Items.Count).IsEqualTo(3);
        await Assert.That(((SchematronAssert)rule.Items[0]).Test).IsEqualTo("before");
        await Assert.That(((SchematronAssert)rule.Items[1]).Test).IsEqualTo("fromLibrary");
        await Assert.That(rule.Items[1].Location.Source).IsEqualTo("file:///s/lib.sch");
        await Assert.That(rule.Items[2]).IsTypeOf<SchematronReport>();
        await Assert.That(rule.Lets.Count).IsEqualTo(1);
        await Assert.That(rule.Lets[0].Name).IsEqualTo("v");
    }

    [Test]
    public async Task Extends_Href_ToAbstractRuleInPatternOfTheLibrary_IsMerged()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library(Pattern("lp", $"<rule abstract=\"true\" id=\"ar\">{AssertEl("fromPattern")}</rule>"))
        );
        var root = Schema(Pattern("p", Rule("x", $"<extends href=\"lib.sch\"/>{AssertEl("own")}")), Edition2025);

        var outcome = Resolve(root, files);

        var items = outcome.Schema.Patterns[0].Rules[0].Items;
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(((SchematronAssert)items[0]).Test).IsEqualTo("fromPattern");
        await Assert.That(((SchematronAssert)items[1]).Test).IsEqualTo("own");
    }

    [Test]
    public async Task Extends_Href_WholeDocumentWithRuleRoot_IsMergedRecursivelyEvenWhenNotAbstract()
    {
        const string ns = "xmlns=\"http://purl.oclc.org/dsdl/schematron\"";
        var files = new FakeResources()
            .Add(
                "file:///s/a.sch",
                $"<rule {ns} context=\"/\"><let name=\"va\" value=\"1\"/><extends href=\"b.sch\"/></rule>"
            )
            .Add("file:///s/b.sch", $"<rule {ns}><report test=\"fromB\">r</report></rule>");
        var root = Schema(Pattern("p", Rule("x", $"<extends href=\"a.sch\"/>{AssertEl("own")}")), Edition2025);

        var outcome = Resolve(root, files);

        var rule = outcome.Schema.Patterns[0].Rules[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rule.Items.Count).IsEqualTo(2);
        await Assert.That(rule.Items[0]).IsTypeOf<SchematronReport>();
        await Assert.That(rule.Items[0].Location.Source).IsEqualTo("file:///s/b.sch");
        await Assert.That(rule.Lets[0].Name).IsEqualTo("va");
    }

    [Test]
    public async Task Extends_Href_WholeDocumentWithRuleRoot_Cycle_ReportsAbstractTargetInvalid()
    {
        const string ns = "xmlns=\"http://purl.oclc.org/dsdl/schematron\"";
        var files = new FakeResources().Add(
            "file:///s/a.sch",
            $"<rule {ns} context=\"/\"><extends href=\"a.sch\"/></rule>"
        );
        var root = Schema(Pattern("p", Rule("x", "<extends href=\"a.sch\"/>")), Edition2025);

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.AbstractTargetInvalid);
    }

    [Test]
    public async Task Extends_Href_TargetIsNotALibrary_ReportsModuleInvalidAtTheExtends()
    {
        var files = new FakeResources().Add("file:///s/p.sch", Pattern("p"));
        var root = Schema(Pattern("p", Rule("x", "\n<extends href=\"p.sch\"/>")), Edition2025);

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo(RootId);
        await Assert.That(outcome.Problems[0].Location.Line).IsGreaterThan(0);
    }

    [Test]
    [Arguments("<rules/>")]
    [Arguments(
        "<rules><rule abstract=\"true\" id=\"a\"><assert test=\"1\"/></rule><rule abstract=\"true\" id=\"b\"><assert test=\"1\"/></rule></rules>"
    )]
    public async Task Extends_Href_LibraryWithoutExactlyOneAbstractRule_ReportsModuleInvalid(string content)
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(content));
        var root = Schema(Pattern("p", Rule("x", "<extends href=\"lib.sch\"/>")), Edition2025);

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Extends_Href_Cycle_ReportsAbstractTargetInvalid()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library("<rules><rule abstract=\"true\" id=\"a\"><extends href=\"lib.sch\"/></rule></rules>")
        );
        var root = Schema(Pattern("p", Rule("x", "<extends href=\"lib.sch\"/>")), Edition2025);

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.AbstractTargetInvalid);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo("file:///s/lib.sch");
    }

    [Test]
    public async Task Extends_ByRule_IsPassedThroughUnchanged()
    {
        var root = Schema(Pattern("p", Rule("x", "<extends rule=\"r1\"/>")));

        var outcome = Resolve(root, new FakeResources());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].Rules[0].Items[0]).IsTypeOf<SchematronExtends>();
    }

    [Test]
    public async Task Include_Cycle_ReportsIncludeCycleWithLocation()
    {
        var files = new FakeResources()
            .Add("file:///s/a.sch", Library(Include("b.sch")))
            .Add("file:///s/b.sch", Library($"\n  {Include("a.sch")}"));

        var outcome = Resolve(Schema(Include("a.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        var problem = outcome.Problems[0];
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.IncludeCycle);
        await Assert.That(problem.Location.Source).IsEqualTo("file:///s/b.sch");
        await Assert.That(problem.Location.Line).IsEqualTo(2);
        await Assert.That(problem.Message).Contains("a.sch");
    }

    [Test]
    public async Task Include_OfThePrincipalSchemaItself_ReportsIncludeCycle()
    {
        var files = new FakeResources().Add(RootId, Schema(Include("root.sch")));

        var outcome = Resolve(Schema(Include("root.sch")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IncludeCycle);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo(RootId);
    }

    [Test]
    public async Task Include_SameDocumentTwice_IsNoCycle()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Pattern("px"));

        var outcome = Resolve(Schema(Include("x.sch") + Include("x.sch")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Include_Missing_ReportsNes0102AtReference()
    {
        var root = Schema($"\n{Include("missing.sch")}");

        var outcome = Resolve(root, new FakeResources());

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        var problem = outcome.Problems[0];
        await Assert.That(problem.Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
        await Assert.That(problem.Location.Source).IsEqualTo(RootId);
        await Assert.That(problem.Location.Line).IsEqualTo(2);
    }

    [Test]
    public async Task Include_DefaultResolver_DeniesWithoutLoad()
    {
        var counting = new CountingResolver(DenyAllResourceResolver.Instance);

        var outcome = Resolve(Schema($"\n{Include("x.sch")}"), counting);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
        await Assert.That(outcome.Problems[0].Location.Line).IsEqualTo(2);
        await Assert.That(counting.Calls).IsEqualTo(1);
        await Assert.That(counting.Found).IsEqualTo(0);
    }

    [Test]
    public async Task Include_NestingBeyondLimit_ReportsLimitCode()
    {
        var files = Chain(17);

        var outcome = Resolve(Schema(Include("n1.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ExternalResourceLimitExceeded);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo("file:///s/n16.sch");
        await Assert.That(files.Requests.Count).IsEqualTo(16);
    }

    [Test]
    public async Task Include_NestingAtLimit_IsResolved() =>
        await Assert.That(Resolve(Schema(Include("n1.sch"), Edition2025), Chain(16)).Ok).IsTrue();

    [Test]
    public async Task Include_NestingBeyondRaisedLimit_ReportsLimitCode()
    {
        var limits = ValidationLimits.Default.WithMaxExternalResources(40);

        var beyond = Resolve(Schema(Include("n1.sch"), Edition2025), Chain(41), limits);
        var at = Resolve(Schema(Include("n1.sch"), Edition2025), Chain(40), limits);

        await Assert.That(beyond.Ok).IsFalse();
        await Assert.That(beyond.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ExternalResourceLimitExceeded);
        await Assert.That(at.Ok).IsTrue();
    }

    [Test]
    public async Task Include_DeepChain_DoesNotOverflowTheStack()
    {
        var limits = ValidationLimits.Default.WithMaxExternalResources(5_000);

        var outcome = Resolve(Schema(Include("n1.sch"), Edition2025), Chain(2_000), limits);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["leaf"]);
    }

    [Test]
    public async Task Include_ExceedsMaxExternalResources_ReportsNes0006()
    {
        var files = new FakeResources()
            .Add("file:///s/a.sch", Pattern("a"))
            .Add("file:///s/b.sch", Pattern("b"))
            .Add("file:///s/c.sch", Pattern("c"));
        var limits = ValidationLimits.Default.WithMaxExternalResources(2);

        var outcome = Resolve(Schema(Include("a.sch") + Include("b.sch") + "\n" + Include("c.sch")), files, limits);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ExternalResourceLimitExceeded);
        await Assert.That(outcome.Problems[0].Location.Line).IsEqualTo(2);
    }

    [Test]
    public async Task Include_DiamondFanOut_CountsEveryOccurrence()
    {
        var files = new FakeResources();
        for (var k = 1; k < 5; k++)
        {
            files.Add($"file:///s/d{k}.sch", Library(Include($"d{k + 1}.sch") + Include($"d{k + 1}.sch")));
        }

        files.Add("file:///s/d5.sch", Library(Pattern("leaf")));
        var root = Schema(Include("d1.sch"), Edition2025);

        var refused = Resolve(root, files);
        var exact = Resolve(root, files, ValidationLimits.Default.WithMaxExternalResources(31));
        var short1 = Resolve(root, files, ValidationLimits.Default.WithMaxExternalResources(30));

        await Assert.That(refused.Ok).IsFalse();
        await Assert.That(refused.Problems.Count).IsEqualTo(1);
        await Assert.That(refused.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ExternalResourceLimitExceeded);
        await Assert.That(exact.Ok).IsTrue();
        await Assert.That(exact.Schema.Patterns.Count).IsEqualTo(16);
        await Assert.That(short1.Ok).IsFalse();
    }

    [Test]
    public async Task Include_RelativeReferenceInIncludedFile_ResolvesAgainstThatFilesBaseUri()
    {
        var files = new FakeResources()
            .Add("file:///a/sub/lib.sch", Library(Include("p.sch")))
            .Add("file:///a/sub/p.sch", Pattern("deep"));

        var outcome = Resolve(Schema(Include("sub/lib.sch"), Edition2025), files, systemId: "file:///a/root.sch");

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(files.Requests).IsEquivalentTo(["file:///a/sub/lib.sch", "file:///a/sub/p.sch"]);
        await Assert.That(outcome.Schema.Patterns[0].Location.Source).IsEqualTo("file:///a/sub/p.sch");
    }

    [Test]
    public async Task Loader_DoesNotChangeBaseUri_OfIncludedContent()
    {
        var library =
            $"<library xmlns=\"{Ns}\" xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xml:base=\"http://other.example/x/\">"
            + Include("p.sch")
            + "</library>";
        var files = new FakeResources().Add("file:///s/lib.sch", library).Add("file:///s/p.sch", Pattern("deep"));

        var outcome = Resolve(Schema(Include("lib.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(files.Requests).IsEquivalentTo(["file:///s/lib.sch", "file:///s/p.sch"]);
    }

    [Test]
    public async Task Include_FromSubfolder_SetsTheBaseUriOfTheIncludedRoot()
    {
        var files = new FakeResources().Add("file:///a/sub/r.sch", Rule("included", AssertEl("1")));

        var outcome = Resolve(Schema(Pattern("p", Include("sub/r.sch"))), files, systemId: "file:///a/root.sch");

        var rule = outcome.Schema.Patterns[0].Rules[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rule.BaseUri).IsEqualTo("file:///a/sub/r.sch");
        await Assert.That(rule.Items[0].BaseUri).IsEqualTo("file:///a/sub/r.sch");
        await Assert.That(outcome.Schema.Patterns[0].BaseUri).IsNull();
    }

    [Test]
    public async Task Include_WithXmlBaseInTheModule_KeepsTheExplicitBase()
    {
        var module =
            $"<rule xmlns=\"{Ns}\" xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" context=\"c\" xml:base=\"http://other.example/x/\"><assert test=\"1\">m</assert></rule>";
        var files = new FakeResources().Add("file:///a/sub/r.sch", module);

        var outcome = Resolve(Schema(Pattern("p", Include("sub/r.sch"))), files, systemId: "file:///a/root.sch");

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].Rules[0].BaseUri).IsEqualTo("http://other.example/x/");
    }

    [Test]
    public async Task Include_PropagatesTheLanguageOfTheIncludeSite()
    {
        var files = new FakeResources().Add("file:///s/r.sch", Rule("c", AssertEl("1")));

        var outcome = Resolve(
            Schema(
                Pattern("p", Include("r.sch")),
                " xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xml:lang=\"de\""
            ),
            files
        );

        var assertion = (SchematronAssertion)outcome.Schema.Patterns[0].Rules[0].Items[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(assertion.Message.Language).IsEqualTo("de");
    }

    [Test]
    public async Task Extends_Href_FixesUpBaseUriAndLanguageOfTheMergedContent()
    {
        var files = new FakeResources().Add(
            "file:///a/sub/lib.sch",
            Library($"<rules><rule abstract=\"true\" id=\"ar\">{AssertEl("fromLibrary")}</rule></rules>")
        );
        var root = Schema(
            Pattern("p", Rule("x", "<extends href=\"sub/lib.sch\"/>")),
            $"{Edition2025} xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xml:lang=\"de\""
        );

        var outcome = Resolve(root, files, systemId: "file:///a/root.sch");

        var assertion = (SchematronAssertion)outcome.Schema.Patterns[0].Rules[0].Items[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(assertion.BaseUri).IsEqualTo("file:///a/sub/lib.sch");
        await Assert.That(assertion.Message.Language).IsEqualTo("de");
    }

    [Test]
    public async Task Include_ModuleLanguage_WinsOverTheIncludeSite()
    {
        var module =
            $"<rule xmlns=\"{Ns}\" xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" context=\"c\" xml:lang=\"fr\"><assert test=\"1\">m</assert></rule>";
        var files = new FakeResources().Add("file:///s/r.sch", module);

        var outcome = Resolve(
            Schema(
                Pattern("p", Include("r.sch")),
                " xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xml:lang=\"de\""
            ),
            files
        );

        var assertion = (SchematronAssertion)outcome.Schema.Patterns[0].Rules[0].Items[0];
        await Assert.That(assertion.Message.Language).IsEqualTo("fr");
    }

    [Test]
    public async Task Include_RelativeReferenceWithoutAbsoluteBase_ReportsNes0101()
    {
        var outcome = Resolve(Schema(Include("x.sch")), new FakeResources(), systemId: null);

        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceBaseUriMissing);
    }

    [Test]
    public async Task Include_InvalidReference_ReportsNes0103()
    {
        var outcome = Resolve(Schema(Include("%zz")), new FakeResources());

        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceReferenceInvalid);
    }

    [Test]
    public async Task Include_FragmentIdentifier_SelectsThePatternById()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Library(Pattern("pa") + Pattern("pb")));

        var outcome = Resolve(Schema(Pattern("own") + Include("x.sch#pb")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["own", "pb"]);
        await Assert.That(files.Requests).IsEquivalentTo(["file:///s/x.sch"]);
    }

    [Test]
    public async Task Include_FragmentIdentifier_SelectsTheElementByXmlId()
    {
        const string library =
            "<library xmlns=\"http://purl.oclc.org/dsdl/schematron\"><pattern id=\"pa\"/><pattern xml:id=\"px\" id=\"pb\"/></library>";
        var files = new FakeResources().Add("file:///s/x.sch", library);

        var outcome = Resolve(Schema(Include("x.sch#px")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["pb"]);
    }

    [Test]
    public async Task Include_FragmentIdentifier_SelectsARuleForAPattern()
    {
        const string library =
            "<library xmlns=\"http://purl.oclc.org/dsdl/schematron\"><rules><rule id=\"r1\" context=\"c1\"/><rule id=\"r2\" context=\"c2\"/></rules></library>";
        var files = new FakeResources().Add("file:///s/x.sch", library);

        var outcome = Resolve(Schema(Pattern("p", Include("x.sch#r2"))), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].Rules.Count).IsEqualTo(1);
        await Assert.That(outcome.Schema.Patterns[0].Rules[0].Context).IsEqualTo("c2");
    }

    [Test]
    public async Task Include_FragmentIdentifier_WithoutMatchingElement_ReportsModuleInvalidAtTheInclude()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Library(Pattern("pa")));

        var outcome = Resolve(Schema(Include("x.sch#missing")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(outcome.Problems[0].Message).Contains("missing");
    }

    [Test]
    public async Task Include_FragmentIdentifier_Empty_ReportsModuleInvalidAtTheInclude()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Library(Pattern("pa")));

        var outcome = Resolve(Schema(Include("x.sch#")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Include_FragmentIdentifier_ElementNotAllowedAtThePlace_ReportsModuleInvalid()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Library(Pattern("pa", Rule("c", AssertEl("1")))));

        var outcome = Resolve(Schema(Include("x.sch#pa")), files);
        var rejected = Resolve(Schema(Pattern("p", Include("x.sch#pa"))), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rejected.Ok).IsFalse();
        await Assert.That(rejected.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Include_FragmentIdentifier_WithoutDocumentPart_ReportsUnsupportedWithoutLoading()
    {
        var files = new FakeResources();

        var outcome = Resolve(Schema(Include("#px")), files);

        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.Unsupported);
        await Assert.That(files.Requests.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Extends_Href_FragmentIdentifier_SelectsOneAbstractRuleOfALibraryWithSeveral()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library(
                "<rules><rule abstract=\"true\" id=\"a\">"
                    + AssertEl("fromA")
                    + "</rule><rule abstract=\"true\" id=\"b\">"
                    + AssertEl("fromB")
                    + "</rule></rules>"
            )
        );
        var root = Schema(Pattern("p", Rule("x", $"<extends href=\"lib.sch#b\"/>{AssertEl("own")}")), Edition2025);

        var outcome = Resolve(root, files);

        var items = outcome.Schema.Patterns[0].Rules[0].Items;
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(items.Count).IsEqualTo(2);
        await Assert.That(((SchematronAssert)items[0]).Test).IsEqualTo("fromB");
        await Assert.That(((SchematronAssert)items[1]).Test).IsEqualTo("own");
    }

    [Test]
    public async Task Extends_Href_FragmentIdentifier_ToARuleThatIsNotAbstract_ReportsModuleInvalid()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library($"<rules><rule id=\"a\" context=\"c\">{AssertEl("1")}</rule></rules>")
        );
        var root = Schema(Pattern("p", Rule("x", "<extends href=\"lib.sch#a\"/>")), Edition2025);

        var outcome = Resolve(root, files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Include_DiagnosticInDiagnostics_SplicesAtThePositionOfTheInclude()
    {
        var files = new FakeResources().Add("file:///s/d.sch", El("diagnostic", " id=\"dx\"", "x"));
        var diagnostics = El(
            "diagnostics",
            string.Empty,
            El("diagnostic", " id=\"d1\"", "a") + Include("d.sch") + El("diagnostic", " id=\"d2\"", "b")
        );

        var outcome = Resolve(Schema(diagnostics + Pattern("p")), files);

        await Assert.That(outcome.Ok).IsTrue();
        var items = outcome.Schema.Diagnostics!.Items;
        await Assert.That(items.Count).IsEqualTo(3);
        await Assert.That(items[0].Id).IsEqualTo("d1");
        await Assert.That(items[1].Id).IsEqualTo("dx");
        await Assert.That(items[1].Location.Source).IsEqualTo("file:///s/d.sch");
        await Assert.That(items[2].Id).IsEqualTo("d2");
        await Assert.That(outcome.Schema.Diagnostics!.Includes.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Include_ActiveLetAndParagraphInPhase_SpliceIntoTheirLists()
    {
        var files = new FakeResources()
            .Add("file:///s/a.sch", El("active", " pattern=\"pa\"", string.Empty))
            .Add("file:///s/l.sch", El("let", " name=\"v\" value=\"1\"", string.Empty))
            .Add("file:///s/p.sch", El("p", string.Empty, "t"));
        var phase = El(
            "phase",
            " id=\"ph\"",
            Include("p.sch") + Include("l.sch") + El("active", " pattern=\"p1\"", string.Empty) + Include("a.sch")
        );

        var outcome = Resolve(Schema(phase + Pattern("p1") + Pattern("pa")), files);

        await Assert.That(outcome.Ok).IsTrue();
        var resolved = outcome.Schema.Phases[0];
        await Assert.That(resolved.Paragraphs.Count).IsEqualTo(1);
        await Assert.That(resolved.Lets.Count).IsEqualTo(1);
        await Assert.That(resolved.Lets[0].Name).IsEqualTo("v");
        await Assert.That(resolved.Actives.Count).IsEqualTo(2);
        await Assert.That(resolved.Actives[0].Pattern).IsEqualTo("p1");
        await Assert.That(resolved.Actives[1].Pattern).IsEqualTo("pa");
        await Assert.That(resolved.Includes.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Include_WrongRootInDiagnostics_ReportsModuleInvalid()
    {
        var files = new FakeResources().Add("file:///s/x.sch", Pattern("px"));

        var outcome = Resolve(Schema(El("diagnostics", string.Empty, Include("x.sch")) + Pattern("p")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Include_RootAllowedByTheGrammarButNotRead_ReportsUnsupported()
    {
        var files = new FakeResources().Add("file:///s/ph.sch", El("extends", " rule=\"a\"", string.Empty));

        var outcome = Resolve(Schema(Include("ph.sch")), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.Unsupported);
        await Assert.That(outcome.Problems[0].Message).Contains("extends");
    }

    [Test]
    public async Task Include_NamespaceAndPhaseInSchema_SpliceIntoTheirListsAtThePosition()
    {
        var files = new FakeResources()
            .Add("file:///s/n.sch", El("ns", " prefix=\"x\" uri=\"urn:x\"", string.Empty))
            .Add("file:///s/ph.sch", El("phase", " id=\"inc\"", El("active", " pattern=\"p\"", string.Empty)));
        var body =
            El("ns", " prefix=\"a\" uri=\"urn:a\"", string.Empty)
            + Include("n.sch")
            + El("phase", " id=\"first\"", string.Empty)
            + Include("ph.sch")
            + El("phase", " id=\"last\"", string.Empty)
            + Pattern("p");

        var outcome = Resolve(Schema(body), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Namespaces.Select(n => n.Prefix)).IsEquivalentTo(["a", "x"]);
        await Assert.That(outcome.Schema.Phases.Select(p => p.Id)).IsEquivalentTo(["first", "inc", "last"]);
        await Assert.That(outcome.Schema.Phases[1].Actives.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Include_PhaseWithNestedInclude_ResolvesTheNestedInclude()
    {
        var files = new FakeResources()
            .Add("file:///s/ph.sch", El("phase", " id=\"inc\"", Include("a.sch")))
            .Add("file:///s/a.sch", El("active", " pattern=\"pa\"", string.Empty));

        var outcome = Resolve(Schema(Include("ph.sch") + Pattern("pa")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Phases[0].Actives[0].Pattern).IsEqualTo("pa");
        await Assert.That(outcome.Schema.Phases[0].Actives[0].Location.Source).IsEqualTo("file:///s/a.sch");
    }

    [Test]
    public async Task Include_LetParamAndParagraphInSchema_SpliceIntoTheirLists()
    {
        var files = new FakeResources()
            .Add("file:///s/l.sch", El("let", " name=\"v\" value=\"1\"", string.Empty))
            .Add("file:///s/pa.sch", El("param", " name=\"q\" value=\"2\"", string.Empty))
            .Add("file:///s/p.sch", El("p", string.Empty, "t"));
        var body =
            El("p", string.Empty, "own")
            + Include("p.sch")
            + El("let", " name=\"a\" value=\"0\"", string.Empty)
            + Include("l.sch")
            + Include("pa.sch")
            + Pattern("x");

        var outcome = Resolve(Schema(body, Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Paragraphs.Count).IsEqualTo(2);
        await Assert.That(outcome.Schema.Lets.Select(l => l.Name)).IsEquivalentTo(["a", "v"]);
        await Assert.That(outcome.Schema.Parameters.Single().Name).IsEqualTo("q");
    }

    [Test]
    public async Task Include_TitleParagraphParamAndLetInPattern_SpliceIntoTheirListsAtThePosition()
    {
        var files = new FakeResources()
            .Add("file:///s/t.sch", El("title", string.Empty, "inc"))
            .Add("file:///s/p.sch", El("p", string.Empty, "inc"))
            .Add("file:///s/pa.sch", El("param", " name=\"q\" value=\"2\"", string.Empty))
            .Add("file:///s/l.sch", El("let", " name=\"v\" value=\"1\"", string.Empty));
        var body =
            Include("t.sch")
            + El("p", string.Empty, "own")
            + Include("p.sch")
            + El("let", " name=\"a\" value=\"0\"", string.Empty)
            + Include("l.sch")
            + Include("pa.sch")
            + Rule("c", AssertEl("1"));

        var outcome = Resolve(Schema(Pattern("x", body), Edition2025), files);

        var pattern = outcome.Schema.Patterns[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(pattern.Title).IsNotNull();
        await Assert.That(pattern.Paragraphs.Count).IsEqualTo(2);
        await Assert.That(pattern.Lets.Select(l => l.Name)).IsEquivalentTo(["a", "v"]);
        await Assert.That(pattern.Parameters.Single().Name).IsEqualTo("q");
        await Assert.That(pattern.Rules.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Include_TitleInPatternWithOwnTitle_KeepsTheOwnTitle()
    {
        var files = new FakeResources().Add("file:///s/t.sch", El("title", string.Empty, "inc"));

        var outcome = Resolve(
            Schema(Pattern("x", El("title", string.Empty, "own") + Include("t.sch") + Rule("c", AssertEl("1")))),
            files
        );

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Patterns[0].Title!.Location.Source).IsEqualTo(RootId);
    }

    [Test]
    public async Task Include_TitleLetAndParagraphInRule_SpliceIntoTheirParts()
    {
        var files = new FakeResources()
            .Add("file:///s/t.sch", El("title", string.Empty, "inc"))
            .Add("file:///s/p.sch", El("p", string.Empty, "inc"))
            .Add("file:///s/l.sch", El("let", " name=\"v\" value=\"1\"", string.Empty));
        var body =
            Include("t.sch")
            + El("let", " name=\"a\" value=\"0\"", string.Empty)
            + Include("l.sch")
            + AssertEl("1")
            + Include("p.sch");

        var outcome = Resolve(Schema(Pattern("x", Rule("c", body))), files);

        var rule = outcome.Schema.Patterns[0].Rules[0];
        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(rule.Title).IsNotNull();
        await Assert.That(rule.Lets.Select(l => l.Name)).IsEquivalentTo(["a", "v"]);
        await Assert.That(rule.Items.Count).IsEqualTo(2);
        await Assert.That(rule.Items[1]).IsTypeOf<SchematronParagraph>();
    }

    [Test]
    public async Task Include_ParamInSchemaOfEdition2016_ReportsEditionMismatch()
    {
        var files = new FakeResources().Add("file:///s/pa.sch", El("param", " name=\"q\"", string.Empty));

        var outcome = Resolve(Schema(Include("pa.sch") + Pattern("x")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.EditionMismatch);
    }

    [Test]
    public async Task Include_TitleDiagnosticsPropertiesAndRulesInSchema_MergeIntoTheSchema()
    {
        var files = new FakeResources()
            .Add("file:///s/t.sch", El("title", string.Empty, "inc"))
            .Add("file:///s/d.sch", El("diagnostics", string.Empty, El("diagnostic", " id=\"dx\"", "x")))
            .Add("file:///s/pr.sch", El("properties", string.Empty, El("property", " id=\"px\"", "x")))
            .Add("file:///s/r.sch", El("rules", " id=\"rs\"", Rule("ar", AssertEl("1"))));
        var body =
            Include("t.sch")
            + El("diagnostics", string.Empty, El("diagnostic", " id=\"d1\"", "a"))
            + Include("d.sch")
            + Include("pr.sch")
            + Include("r.sch")
            + Pattern("x");

        var outcome = Resolve(Schema(body, Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Title).IsNotNull();
        await Assert.That(outcome.Schema.Diagnostics!.Items.Select(d => d.Id)).IsEquivalentTo(["d1", "dx"]);
        await Assert.That(outcome.Schema.Properties!.Items.Single().Id).IsEqualTo("px");
        await Assert.That(outcome.Schema.Rules.Single().Id).IsEqualTo("rs");
    }

    [Test]
    public async Task Include_NamespaceInLibrary_ReportsModuleInvalid()
    {
        var files = new FakeResources()
            .Add("file:///s/lib.sch", El("library", string.Empty, Include("n.sch")))
            .Add("file:///s/n.sch", El("ns", " prefix=\"x\" uri=\"urn:x\"", string.Empty));

        var outcome = Resolve(Schema(Include("lib.sch") + Pattern("x"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("<foo xmlns=\"urn:x\"/>")]
    [Arguments("<rule xmlns=\"http://purl.oclc.org/dsdl/schematron\" context=\"c\"/>")]
    [Arguments("<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\"/>")]
    public async Task Include_RootNotAllowedByTheGrammar_ReportsModuleInvalid(string content)
    {
        var files = new FakeResources().Add("file:///s/x.sch", content);

        var outcome = Resolve(Schema(Include("x.sch")), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Include_MalformedDocument_ReportsModuleInvalidAtTheReference()
    {
        var files = new FakeResources().Add("file:///s/x.sch", "<library");

        var outcome = Resolve(Schema($"\n{Include("x.sch")}"), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(outcome.Problems[0].Message).Contains("not well formed");
        await Assert.That(outcome.Problems[0].Location.Line).IsEqualTo(2);
    }

    [Test]
    public async Task Include_ProblemInsideTheModule_IsReportedAtTheLocationInTheModule()
    {
        var files = new FakeResources().Add("file:///s/x.sch", El("pattern", string.Empty, "<assert test=\"1\"/>"));

        var outcome = Resolve(Schema(Include("x.sch")), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo("file:///s/x.sch");
    }

    [Test]
    public async Task Include_DocumentWithoutRootElement_IsReported()
    {
        var files = new FakeResources().Add("file:///s/x.sch", "<!-- nothing -->");

        var outcome = Resolve(Schema(Include("x.sch")), files);

        await Assert.That(outcome.Ok).IsFalse();
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(true, true)]
    public async Task Include_ResourceOverTheSizeLimit_ReportsNes0007(bool asStream, bool forwardOnly)
    {
        var files = new FakeResources { AsStream = asStream, ForwardOnly = forwardOnly }.Add(
            "file:///s/x.sch",
            Pattern("px")
        );
        var limits = ValidationLimits.Default.WithMaxResourceSize(10);

        var outcome = Resolve(Schema(Include("x.sch")), files, limits);

        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceSizeLimitExceeded);
    }

    [Test]
    public async Task Include_ResourceAsStream_IsRead()
    {
        var files = new FakeResources { AsStream = true }.Add("file:///s/x.sch", Pattern("px"));

        var outcome = Resolve(Schema(Include("x.sch")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["px"]);
    }

    [Test]
    public async Task Resolve_Success_LeavesNoIncludeOrHrefExtendsBehind()
    {
        var files = new FakeResources()
            .Add("file:///s/p.sch", Pattern("px", Include("r.sch")))
            .Add("file:///s/r.sch", Rule("rc", Include("a.sch")))
            .Add("file:///s/a.sch", AssertEl("deep"));

        var outcome = Resolve(Schema(Include("p.sch") + Pattern("own", Rule("c", Include("a.sch")))), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Includes.Count).IsEqualTo(0);
        foreach (var pattern in outcome.Schema.Patterns)
        {
            await Assert.That(pattern.Includes.Count).IsEqualTo(0);
            foreach (var rule in pattern.Rules)
            {
                foreach (var item in rule.Items)
                {
                    await Assert.That(item).IsNotTypeOf<SchematronInclude>();
                }
            }
        }
    }

    [Test]
    public async Task Resolve_WithoutReferences_ReturnsAnEquivalentSchema()
    {
        var outcome = Resolve(Schema(Pattern("p", Rule("c", AssertEl("1"))), " id=\"s\""), new FakeResources());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Id).IsEqualTo("s");
        await Assert.That(outcome.Schema.Patterns[0].Rules[0]).IsNotNull();
    }

    [Test]
    public async Task TryResolve_NullArguments_Throw()
    {
        var parsed = Parse(Schema(Pattern("p")));
        var loader = new FakeModuleLoader();
        var sink = new FakeProblemSink();
        var resolver = new ModelResolver();

        await Assert.That(() => resolver.TryResolve(null!, loader, sink, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => resolver.TryResolve(parsed, null!, sink, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => resolver.TryResolve(parsed, loader, null!, out _)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task TryResolve_WithAToken_PassesItToTheLoadOfAnInclude(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new CancellationTokenSource();
        var loader = new TokenRecordingModuleLoader();

        _ = new ModelResolver().TryResolve(
            Parse(Schema(Include("a.sch"))),
            loader,
            new FakeProblemSink(),
            source.Token,
            out _
        );

        await Assert.That(loader.Tokens.Count).IsEqualTo(1);
        await Assert.That(loader.Tokens[0]).IsEqualTo(source.Token);
    }

    [Test]
    public async Task TryResolve_WithAToken_PassesItToTheLoadOfAnXslInclude(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new CancellationTokenSource();
        var loader = new TokenRecordingModuleLoader();
        var parsed = Parse(
            Schema("<xsl:include xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" href=\"a.xsl\"/>" + Pattern("p"))
        );

        _ = new ModelResolver(_ => null).TryResolve(parsed, loader, new FakeProblemSink(), source.Token, out _);

        await Assert.That(loader.Tokens.Count).IsEqualTo(1);
        await Assert.That(loader.Tokens[0]).IsEqualTo(source.Token);
    }

    [Test]
    public async Task TryResolve_CancelledToken_StopsAtTheNextLoad(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var loader = new FakeModuleLoader();
        var parsed = Parse(Schema(Include("a.sch")));

        await Assert
            .That(() => new ModelResolver().TryResolve(parsed, loader, new FakeProblemSink(), source.Token, out _))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task TryResolve_OnFailure_ReturnsTheUnresolvedSchema()
    {
        var parsed = Parse(Schema(Include("missing.sch")));
        var loader = new ModuleLoader(new FakeResources(), ValidationLimits.Default);

        var ok = new ModelResolver().TryResolve(parsed, loader, new FakeProblemSink(), out var model);

        await Assert.That(ok).IsFalse();
        await Assert.That(model.Schema).IsSameReferenceAs(parsed.Schema);
    }

    private static FakeResources Chain(int count)
    {
        var files = new FakeResources();
        for (var k = 1; k < count; k++)
        {
            files.Add($"file:///s/n{k}.sch", Library(Include($"n{k + 1}.sch")));
        }

        files.Add($"file:///s/n{count}.sch", Library(Pattern("leaf")));
        return files;
    }

    private sealed class CountingResolver(IResourceResolver inner) : IResourceResolver
    {
        internal int Calls { get; private set; }

        internal int Found { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, System.Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            var result = inner.Resolve(in request, cancellationToken);
            if (result.Status == ResourceStatus.Found)
            {
                Found++;
            }

            return result;
        }
    }

    private static string RuleWithId(string id) => El("rule", $" context=\"c\" id=\"{id}\"", AssertEl("t"));

    private static string TopExtends(string href) => $"<extends href=\"{href}\"/>";

    [Test]
    public async Task Extends_TopLevelHref_MergesTheLibraryAtThePositionOfTheElement()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(Pattern("lp1") + Pattern("lp2")));

        var outcome = Resolve(Schema(Pattern("p1") + TopExtends("lib.sch") + Pattern("p2"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Problems.Count).IsEqualTo(0);
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["p1", "lp1", "lp2", "p2"]);
        await Assert.That(outcome.Schema.Patterns[1].Location.Source).IsEqualTo("file:///s/lib.sch");
        await Assert.That(outcome.Schema.Includes.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Extends_TopLevelHref_InDocumentOrderWithInclude()
    {
        var files = new FakeResources()
            .Add("file:///s/a.sch", Library(Pattern("a")))
            .Add("file:///s/b.sch", Library(Pattern("b")));

        var outcome = Resolve(Schema(TopExtends("a.sch") + Pattern("own") + Include("b.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["a", "own", "b"]);
    }

    [Test]
    public async Task Extends_TopLevelHref_NestedLibrary_IsMerged()
    {
        var files = new FakeResources()
            .Add("file:///s/outer.sch", Library(Pattern("o1") + TopExtends("inner.sch") + Pattern("o2")))
            .Add("file:///s/inner.sch", Library(Pattern("i1")));

        var outcome = Resolve(Schema(TopExtends("outer.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(Ids(outcome.Schema.Patterns)).IsEquivalentTo(["o1", "i1", "o2"]);
    }

    [Test]
    public async Task Extends_TopLevelHref_MergesLibraryRulesAndDiagnostics()
    {
        var files = new FakeResources().Add(
            "file:///s/lib.sch",
            Library(
                "<rules><rule abstract=\"true\" id=\"ar\"><assert test=\"t\"/></rule></rules>"
                    + "<diagnostics><diagnostic id=\"d1\">x</diagnostic></diagnostics>"
            )
        );

        var outcome = Resolve(Schema(TopExtends("lib.sch") + Pattern("p"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Schema.Rules[0].Rules[0].Id).IsEqualTo("ar");
        await Assert.That(outcome.Schema.Diagnostics!.Items[0].Id).IsEqualTo("d1");
    }

    [Test]
    public async Task Extends_TopLevelHref_DuplicatePatternId_ReportsIdDuplicateAtTheLaterElement()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(Pattern("same")));

        var outcome = Resolve(Schema(Pattern("same") + "\n" + TopExtends("lib.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IdDuplicate);
        await Assert.That(outcome.Problems[0].Location.Source).IsEqualTo("file:///s/lib.sch");
    }

    [Test]
    public async Task Extends_TopLevelHref_DuplicateIdAcrossKinds_ReportsIdDuplicate()
    {
        var files = new FakeResources()
            .Add(
                "file:///s/a.sch",
                Library("<rules><rule abstract=\"true\" id=\"x\"><assert test=\"t\"/></rule></rules>")
            )
            .Add(
                "file:///s/b.sch",
                Library("<rules><rule abstract=\"true\" id=\"x\"><assert test=\"t\"/></rule></rules>")
            )
            .Add("file:///s/c.sch", Library("<diagnostics><diagnostic id=\"d\">x</diagnostic></diagnostics>"))
            .Add("file:///s/d.sch", Library("<diagnostics><diagnostic id=\"d\">y</diagnostic></diagnostics>"))
            .Add("file:///s/e.sch", Library("<properties><property id=\"pr\">x</property></properties>"))
            .Add("file:///s/f.sch", Library("<properties><property id=\"pr\">y</property></properties>"));
        var body =
            TopExtends("a.sch")
            + TopExtends("b.sch")
            + TopExtends("c.sch")
            + TopExtends("d.sch")
            + TopExtends("e.sch")
            + TopExtends("f.sch");

        var outcome = Resolve(Schema(body + Pattern("p"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(3);
        await Assert.That(outcome.Problems.All(p => p.Code == SchematronDiagnosticCodes.IdDuplicate)).IsTrue();
    }

    [Test]
    public async Task Extends_TopLevelHref_DuplicatePatternRuleId_ReportsIdDuplicate()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(Pattern("lp", RuleWithId("rr"))));
        var own = Pattern("p", RuleWithId("rr"));

        var outcome = Resolve(Schema(own + TopExtends("lib.sch"), Edition2025), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IdDuplicate);
    }

    [Test]
    public async Task Extends_TopLevelHref_DuplicatePhaseId_ReportsIdDuplicate()
    {
        var files = new FakeResources().Add("file:///s/ph.sch", El("phase", " id=\"ph\"", string.Empty));
        var body = El("phase", " id=\"ph\"", string.Empty) + Include("ph.sch") + TopExtends("lib.sch");
        files.Add("file:///s/lib.sch", Library(Pattern("lp")));

        var outcome = Resolve(Schema(body + Pattern("p"), Edition2025), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IdDuplicate);
    }

    [Test]
    public async Task Extends_TopLevelHref_UniqueIds_ReportsNothing()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(Pattern("lp")));

        var outcome = Resolve(Schema(Pattern("p") + TopExtends("lib.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsTrue();
    }

    [Test]
    public async Task Extends_TopLevelHref_DefaultResolver_DeniesWithoutLoad()
    {
        var counting = new CountingResolver(DenyAllResourceResolver.Instance);

        var outcome = Resolve(Schema($"\n{TopExtends("x.sch")}"), counting);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
        await Assert.That(outcome.Problems[0].Location.Line).IsEqualTo(2);
        await Assert.That(counting.Found).IsEqualTo(0);
    }

    [Test]
    public async Task Extends_TopLevelHref_TargetIsNotALibrary_ReportsModuleInvalid()
    {
        var files = new FakeResources().Add("file:///s/p.sch", Rule("c", AssertEl("t")));

        var outcome = Resolve(Schema(TopExtends("p.sch"), Edition2025), files);

        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task Extends_TopLevelHref_Cycle_ReportsIncludeCycle()
    {
        var files = new FakeResources().Add("file:///s/lib.sch", Library(TopExtends("lib.sch")));

        var outcome = Resolve(Schema(TopExtends("lib.sch"), Edition2025), files);

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IncludeCycle);
    }
}
