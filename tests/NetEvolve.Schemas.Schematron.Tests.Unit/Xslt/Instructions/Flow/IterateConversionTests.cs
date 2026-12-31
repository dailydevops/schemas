namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate.EvaluateTests;

/// <summary>The conversion and the type check of the <c>xsl:with-param</c> values of <c>xsl:next-iteration</c> (issue #3650).</summary>
public class IterateConversionTests
{
    private static string Loop(string type, string initial, string next) =>
        "<xsl:variable name=\"t\" as=\"item()*\"><xsl:iterate select=\"(1, 2)\">"
        + $"<xsl:param name=\"p\" as=\"{type}\" select=\"{initial}\"/>"
        + "<xsl:on-completion><xsl:sequence select=\"$p\"/></xsl:on-completion>"
        + $"<xsl:next-iteration><xsl:with-param name=\"p\" select=\"{next}\"/></xsl:next-iteration>"
        + "</xsl:iterate></xsl:variable>";

    [Test]
    public async Task NextIteration_IntegerForDoubleParameter_IsPromoted() =>
        await AssertHolds(Loop("xs:double", "0e0", "1"), "$t instance of xs:double");

    [Test]
    public async Task NextIteration_UntypedAtomicForIntegerParameter_IsCast() =>
        await AssertHolds(Loop("xs:integer", "0", "xs:untypedAtomic('7')"), "$t instance of xs:integer and $t = 7");

    [Test]
    public async Task NextIteration_ValueOfAnotherType_FailsTheEvaluation() =>
        await AssertEvaluationFails(Loop("xs:integer", "0", "'a'"), "XPTY0004");

    [Test]
    public async Task NextIteration_SequenceForSingleItemParameter_FailsTheEvaluation() =>
        await AssertEvaluationFails(Loop("xs:integer", "0", "(1, 2)"), "XPTY0004");
}
