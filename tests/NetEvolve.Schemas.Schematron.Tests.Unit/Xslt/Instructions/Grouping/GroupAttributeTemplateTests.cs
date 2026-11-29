namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping.Gr;

/// <summary>
/// Attribute value templates in the attributes of <c>xsl:for-each-group</c> (XSLT 3.0 section 14.3, #1578): <c>collation</c> and
/// <c>composite</c> are resolved once per execution with the focus of the instruction; the <c>xsl:sort</c> children use the shared sorter.
/// </summary>
public class GroupAttributeTemplateTests
{
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static GroupHarness Harness(XmlElem element, string document, string value, string binding = "xslt3")
    {
        var harness = new GroupHarness(element, document, binding, ["v"]);
        harness.Bind("v", XdmSequence.Create(XdmItem.FromString(value)));
        return harness;
    }

    [Test]
    public async Task Collation_TemplateOfTheCodepointCollation_Groups()
    {
        var harness = Harness(
            Group(10, [("select", "*"), ("group-by", "@k"), ("collation", "{$v}")], Members(11)),
            "i=a i=b i=a",
            Codepoint
        );

        _ = harness.Execute();

        await Assert.That(harness.Output).IsEqualTo("i=a i=a;i=b;");
    }

    [Test]
    public async Task Collation_TemplateOfAnotherCollation_IsAnEvaluationProblem()
    {
        var harness = Harness(
            Group(10, [("select", "*"), ("group-adjacent", "@k"), ("collation", "{$v}")], Members(11)),
            "i=a i=b",
            "urn:other"
        );

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        var problem = harness.Frame.TakeProblem();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(problem.Location.Line).IsEqualTo(10);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Collation_TemplateWithAPattern_IsXtse1090()
    {
        var harness = new GroupHarness(
            Group(10, [("select", "*"), ("group-starting-with", "i"), ("collation", "{$v}")], Members(11)),
            variables: ["v"]
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3006/XTSE1090");
    }

    [Test]
    [Arguments("yes", "a x:i=a/x i=a/x;a y:i=a/y;")]
    [Arguments("no", "a:i=a/x i=a/y i=a/x;x:i=a/x i=a/x;y:i=a/y;")]
    public async Task Composite_Template_IsResolvedPerExecution(string value, string expected)
    {
        var body = X(
            "value-of",
            11,
            A("select", "concat(show(current-grouping-key()), ':', show(current-group()), ';')")
        );
        var harness = Harness(
            Group(10, [("select", "*"), ("group-by", "@k, @j"), ("composite", "{$v}")], body),
            "i=a/x i=a/y i=a/x",
            value
        );

        _ = harness.Execute();

        await Assert.That(harness.Output).IsEqualTo(expected);
    }

    [Test]
    public async Task Composite_TemplateWithAnInvalidValue_IsXtde0030()
    {
        var harness = Harness(
            Group(10, [("select", "*"), ("group-by", "@k"), ("composite", "{$v}")], Members(11)),
            "i=a",
            "maybe"
        );

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XTDE0030");
    }

    [Test]
    public async Task Composite_TemplateOfYesWithAPattern_IsAnEvaluationProblem()
    {
        var harness = Harness(
            Group(10, [("select", "*"), ("group-starting-with", "i"), ("composite", "{$v}")], Members(11)),
            "i=a",
            "yes"
        );

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    [Test]
    public async Task Composite_TemplateOfNoWithAPattern_Groups()
    {
        var harness = Harness(
            Group(10, [("select", "*"), ("group-starting-with", "i"), ("composite", "{$v}")], Members(11)),
            "i=a i=b",
            "no"
        );

        _ = harness.Execute();

        await Assert.That(harness.Output).IsEqualTo("i=a;i=b;");
    }

    [Test]
    public async Task Composite_TemplateBelowXslt3_IsTheUnsupportedConstructError()
    {
        var harness = new GroupHarness(
            Group(10, [("select", "*"), ("group-by", "@k"), ("composite", "{$v}")], Members(11)),
            "",
            "xslt2",
            ["v"]
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Sort_OrderTemplate_OrdersTheGroups()
    {
        var harness = Harness(
            By(
                "*",
                "@k",
                10,
                X("sort", 11, A("select", "current-grouping-key()"), A("order", "{$v}")),
                KeyAndMembers(12)
            ),
            "i=b i=a i=c",
            "descending",
            "xslt2"
        );

        _ = harness.Execute();

        await Assert.That(harness.Output).IsEqualTo("c:i=c;b:i=b;a:i=a;");
    }

    [Test]
    public async Task Composite_TemplateWithAnInvalidKeyExpression_DoesNotCompile()
    {
        var harness = new GroupHarness(
            Group(10, [("select", "*"), ("group-by", "@k +"), ("composite", "{$v}")], Members(11)),
            "",
            "xslt3",
            ["v"]
        );

        await Assert.That(harness.Executable).IsNull();
    }
}
