namespace NetEvolve.Schemas.Schematron.Tests.Unit.Expansion.AbstractPatterns;

using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Expansion.AbstractPatterns;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

/// <summary>The instantiation of an abstract pattern keeps the copy-namespaces setting of an xsl:copy-of (#289, #1595).</summary>
public class CopyOfNamespacesSubstitutionTests
{
    private static DocumentLocation At(int line) => new("rules.sch", line, 1);

    private static SchematronCopyOf Instantiate(bool copyNamespaces, string select)
    {
        var assertion = new SchematronAssert(
            At(3),
            "true()",
            "a1",
            [],
            null,
            null,
            null,
            [],
            [],
            new SchematronMessage(At(3), [new SchematronCopyOf(At(3), select, copyNamespaces)])
        );
        var rule = new SchematronRule(At(2), "r1", "doc", null, [], null, null, false, null, [], [assertion], null);
        var abstractPattern = new SchematronPattern(
            At(1),
            "abs",
            true,
            null,
            null,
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
            [new SchematronParameter(At(11), "node", "child")],
            [],
            [],
            null
        );

        var ok = AbstractPatternExpander.TryExpand(
            [abstractPattern, instance],
            new FakeProblemSink(),
            out var expanded
        );

        return ok
            ? (SchematronCopyOf)((SchematronAssertion)expanded[0].Rules[0].Items[0]).Message.Parts[0]
            : throw new System.InvalidOperationException("The expansion failed.");
    }

    [Test]
    public async Task Substitution_CopyOfWithoutNamespaces_KeepsCopyNamespacesOff()
    {
        var copy = Instantiate(false, "$node");

        await Assert.That(copy.Select).IsEqualTo("child");
        await Assert.That(copy.CopyNamespaces).IsFalse();
    }

    [Test]
    public async Task Substitution_CopyOfWithNamespaces_KeepsCopyNamespacesOn()
    {
        var copy = Instantiate(true, "$node");

        await Assert.That(copy.Select).IsEqualTo("child");
        await Assert.That(copy.CopyNamespaces).IsTrue();
    }

    [Test]
    public async Task Substitution_CopyOfWithoutParameterReference_KeepsTheSelectAndTheSetting()
    {
        var copy = Instantiate(false, "other");

        await Assert.That(copy.Select).IsEqualTo("other");
        await Assert.That(copy.CopyNamespaces).IsFalse();
    }
}
