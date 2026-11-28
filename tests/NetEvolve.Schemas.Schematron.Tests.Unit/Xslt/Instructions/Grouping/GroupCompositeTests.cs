namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping.Gr;

/// <summary>
/// <c>xsl:for-each-group composite</c> (XSLT 3.0 section 14.3, DEF-54): with <c>composite="yes"</c> the grouping key of an item is the
/// whole sequence of atomic values of the key expression, compared item by item, and <c>current-grouping-key()</c> returns that sequence.
/// With <c>composite="no"</c> the XSLT 2.0 behavior is kept.
/// </summary>
public class GroupCompositeTests
{
    private static XmlElem Composite(string attribute, string composite, string key) =>
        Group(10, [("select", "*"), (attribute, key), ("composite", composite)], KeyBody(11));

    // The body that writes the whole key sequence, a colon, the items of the current group, then a semicolon: <c>a x:i=a/x;</c>.
    private static XmlElem KeyBody(int line) =>
        X("value-of", line, A("select", "concat(show(current-grouping-key()), ':', show(current-group()), ';')"));

    [Test]
    public async Task GroupBy_Composite_GroupsItemsByTheWholeKeySequence()
    {
        var harness = new GroupHarness(Composite("group-by", "yes", "@k, @j"), "i=a/x i=a/y i=a/x i=b/x", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("a x:i=a/x i=a/x;a y:i=a/y;b x:i=b/x;");
    }

    [Test]
    public async Task GroupBy_Composite_KeysWithTheSameValuesInAnotherOrder_AreDifferentKeys()
    {
        var harness = new GroupHarness(Composite("group-by", "true", "@k, @j"), "i=a/b i=b/a i=a/b", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("a b:i=a/b i=a/b;b a:i=b/a;");
    }

    [Test]
    public async Task GroupBy_Composite_KeysThatConcatenateToTheSameText_AreDifferentKeys()
    {
        var harness = new GroupHarness(Composite("group-by", "yes", "@k, @j"), "i=ab/c i=a/bc", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("ab c:i=ab/c;a bc:i=a/bc;");
    }

    [Test]
    public async Task GroupBy_Composite_AnEmptyKey_IsAKeyOfItsOwn()
    {
        var harness = new GroupHarness(Composite("group-by", "yes", "@k"), "i=a h i h", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("a:i=a;:h i h;");
    }

    [Test]
    public async Task GroupBy_CompositeNo_KeepsTheXslt20Behavior()
    {
        var harness = new GroupHarness(Composite("group-by", "no", "@k, @j"), "i=a/x i=a/y", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("a:i=a/x i=a/y;x:i=a/x;y:i=a/y;");
    }

    [Test]
    public async Task GroupAdjacent_Composite_StartsANewGroupWhenTheKeySequenceChanges()
    {
        var harness = new GroupHarness(
            Composite("group-adjacent", "yes", "@k, @j"),
            "i=a/x i=a/x i=a/y i=a/x",
            "xslt3"
        );

        await Assert.That(harness.Result()).IsEqualTo("a x:i=a/x i=a/x;a y:i=a/y;a x:i=a/x;");
    }

    [Test]
    public async Task GroupAdjacent_Composite_AllowsAnEmptyAndALongKey()
    {
        var harness = new GroupHarness(Composite("group-adjacent", "yes", "@k"), "i h i=a i=a", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo(":i h;a:i=a i=a;");
    }

    [Test]
    public async Task GroupAdjacent_CompositeNo_StillNeedsExactlyOneKey()
    {
        var harness = new GroupHarness(Composite("group-adjacent", "no", "@k, @j"), "i=a/x", "xslt3");

        await Assert
            .That(harness.Result())
            .IsEqualTo("problem:" + SchematronDiagnosticCodes.EvaluationFailed + "/XTTE1100");
    }

    [Test]
    [Arguments("group-by")]
    [Arguments("group-adjacent")]
    public async Task Composite_KeyOfAnUnsupportedType_IsAnEvaluationProblem(string attribute)
    {
        var harness = new GroupHarness(Composite(attribute, "yes", "date:2020-01-01"), "i=a", "xslt3");

        await Assert.That(harness.Result()).IsEqualTo("problem:" + SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(harness.Output).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task GroupAdjacent_Composite_MoreKeysThanTheSequenceLimit_IsTheCodedLimitError()
    {
        var harness = new GroupHarness(Composite("group-adjacent", "yes", "@k, @j, @k, @j"), "i=a/x", "xslt3");
        harness.Frame.MaxSequenceLength = 3;

        await Assert.That(harness.Result()).IsEqualTo("problem:" + SchematronDiagnosticCodes.EvaluationLimitStop);
    }
}
