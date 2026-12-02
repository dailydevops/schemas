namespace NetEvolve.Schemas.Schematron.Tests.Unit.Expansion.AbstractPatterns;

using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Expansion.AbstractPatterns;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

/// <summary>The instantiation of an abstract pattern replaces the parameter references in subject, visit-each, and documents (ISO/IEC 19757-3, 6.2).</summary>
public class AttributeSubstitutionTests
{
    private static DocumentLocation At(int line) => new("rules.sch", line, 1);

    private static SchematronPatternBase Instantiate(bool report)
    {
        SchematronNode finding = report
            ? new SchematronReport(At(3), "true()", "a1", [], null, null, "$subj", [], [], new(At(3), []))
            : new SchematronAssert(At(3), "true()", "a1", [], null, null, "$subj", [], [], new(At(3), []));
        var rule = new SchematronRule(At(2), "r1", "doc", "$each", [], null, "$subj", false, null, [], [finding], null);
        var abstractPattern = new SchematronPattern(
            At(1),
            "abs",
            true,
            null,
            "$docs",
            null,
            null,
            [],
            [],
            [],
            [rule],
            null
        );
        var instance = new SchematronPattern(
            At(10),
            "inst",
            false,
            "abs",
            null,
            null,
            null,
            [],
            [
                new SchematronParameter(At(11), "subj", "child[1]"),
                new SchematronParameter(At(12), "each", "item"),
                new SchematronParameter(At(13), "docs", "'a.xml'"),
            ],
            [],
            [],
            null
        );

        return AbstractPatternExpander.TryExpand([abstractPattern, instance], new FakeProblemSink(), out var expanded)
            ? expanded[0]
            : throw new System.InvalidOperationException("The expansion failed.");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Substitution_SubjectVisitEachAndDocuments_AreReplaced(bool report)
    {
        var pattern = Instantiate(report);
        var rule = pattern.Rules[0];

        await Assert.That(rule.Subject).IsEqualTo("child[1]");
        await Assert.That(rule.VisitEach).IsEqualTo("item");
        await Assert.That(((SchematronAssertion)rule.Items[0]).Subject).IsEqualTo("child[1]");
        await Assert.That(pattern.Documents).IsEqualTo("'a.xml'");
    }
}
