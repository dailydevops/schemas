namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A problem of an expression (#881) is located at the construct that holds the expression: the line and column of the assertion, the
/// let, the rule, or the value-of, never an offset inside the expression text and never line 0.
/// </summary>
public class ExpressionProblemLocationTests
{
    private const string Instance = "<a xmlns=\"urn:i\" x=\"v\"/>";

    private static string Schema(string rules) =>
        "<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\">\n"
        + "  <ns prefix=\"i\" uri=\"urn:i\"/>\n"
        + "  <pattern>\n"
        + rules
        + "  </pattern>\n"
        + "</schema>";

    [Test]
    public async Task StaticError_InThirdAssertionOfSecondRule_IsAtThatAssertion()
    {
        var issue = BuildFailure(
            Schema(
                "    <rule context=\"i:a\">\n"
                    + "      <assert test=\"true()\">m</assert>\n"
                    + "    </rule>\n"
                    + "    <rule context=\"i:b\">\n"
                    + "      <assert test=\"true()\">m</assert>\n"
                    + "      <assert test=\"true()\">m</assert>\n"
                    + "      <assert test=\"i:x[\">m</assert>\n"
                    + "    </rule>\n"
            )
        )
            .Issues.Single();

        await Assert.That(issue.Location.Line).IsEqualTo(10);
        await Assert.That(issue.Location.Column).IsEqualTo(7);
    }

    [Test]
    public async Task StaticError_InValueOf_IsAtTheValueOf()
    {
        var issue = BuildFailure(
            Schema(
                "    <rule context=\"i:a\">\n"
                    + "      <assert test=\"false()\">m\n"
                    + "        <value-of select=\"$nope\"/></assert>\n"
                    + "    </rule>\n"
            )
        )
            .Issues.Single();

        await Assert.That(issue.Location.Line).IsEqualTo(6);
    }

    [Test]
    public async Task DynamicError_InAssertion_IsAtTheAssertion()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <assert test=\"true()\">m</assert>\n"
                + "      <assert test=\"xs:integer('x') = 1\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Source).IsEqualTo(SchemaSystemId);
        await Assert.That(issue.Location.Line).IsEqualTo(6);
        await Assert.That(issue.Location.Column).IsEqualTo(7);
    }

    [Test]
    public async Task DynamicError_InLet_IsAtTheLet()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <let name=\"v\" value=\"xs:integer('x')\"/>\n"
                + "      <assert test=\"$v = 1\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(5);
    }

    [Test]
    public async Task DynamicError_InValueOf_IsAtTheValueOf()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <assert test=\"false()\">m\n"
                + "        <value-of select=\"xs:integer('x')\"/></assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(6);
    }

    [Test]
    public async Task DynamicError_InRuleContext_IsAtTheRule()
    {
        var issue = Run(
            "    <rule context=\"i:a[xs:integer('x') = 1]\">\n"
                + "      <assert test=\"true()\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Source).IsEqualTo(SchemaSystemId);
        await Assert.That(issue.Location.Line).IsEqualTo(4);
        await Assert.That(issue.Location.Column).IsEqualTo(5);
    }

    [Test]
    public async Task DynamicError_InRoleReference_OfFailedLet_IsAtTheLet()
    {
        var issue = Run(
            "    <rule context=\"i:a\" role=\"$r\">\n"
                + "      <let name=\"r\" value=\"xs:integer('x')\"/>\n"
                + "      <assert test=\"false()\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(5);
    }

    [Test]
    public async Task DynamicError_InFlagReference_OfFailedLet_IsAtTheLet()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <let name=\"f\" value=\"xs:integer('x')\"/>\n"
                + "      <assert test=\"false()\" flag=\"$f\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(5);
    }

    [Test]
    public async Task DynamicError_InSubject_IsAtTheAssertion()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <assert test=\"false()\" subject=\"xs:integer('x')\">m</assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(5);
    }

    [Test]
    public async Task DynamicError_InNamePath_IsAtTheName()
    {
        var issue = Run(
            "    <rule context=\"i:a\">\n"
                + "      <assert test=\"false()\">m\n"
                + "        <name path=\"xs:integer('x')\"/></assert>\n"
                + "    </rule>\n"
        );

        await Assert.That(issue.Location.Line).IsEqualTo(6);
    }

    private static ValidationIssue Run(string rules) =>
        Validate(
            Build(
                Schema(rules)
                    .Replace(
                        "<schema ",
                        "<schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" queryBinding=\"xslt2\" ",
                        System.StringComparison.Ordinal
                    )
            ),
            Instance
        )
            .Issues.First(i => i.Location.Source == SchemaSystemId);
}
