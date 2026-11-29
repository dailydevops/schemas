namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A <see langword="let"/> with element content and an <see langword="as"/> type binds the content as an item sequence that the
/// function conversion rules check (XSLT 2.0 section 9.3), not a document node.
/// </summary>
public class LetContentTypeTests
{
    private static readonly DocumentLocation Where = new("let.sch", 2, 3);

    private static SchematronForeignElement Element(string local, params SchematronNode[] children) =>
        new(Where, string.Empty, local, [], children);

    private static SchematronText Text(string value) => new(Where, value);

    private static (QueryStatus Status, XdmSequence Value, SchematronProblem Problem) Bind(
        string type,
        params SchematronNode[] content
    )
    {
        using var run = new MiniRun();
        var status = new EmbeddedContent().TryBindLetContent(run, 0, type, content, out var problem);
        _ = run.TryGetValue(0, out var value);
        return (status, value, problem);
    }

    [Test]
    public async Task Bind_ElementContentAsString_IsTheStringValueOfTheElement()
    {
        var (status, value, _) = Bind("xs:string", Element("item", Text("abc")));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(value.Count).IsEqualTo(1);
        await Assert.That(value[0].IsNode).IsFalse();
        await Assert.That(value[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("abc");
    }

    [Test]
    public async Task Bind_EmptyElementAsString_IsTheEmptyString()
    {
        var (status, value, _) = Bind("xs:string", Element("item"));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(value[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Bind_TextContentAsInteger_IsTheInteger()
    {
        var (status, value, _) = Bind("xs:integer", Text("42"));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(value[0].TryGetInteger(out var integer)).IsTrue();
        await Assert.That(integer).IsEqualTo(42L);
    }

    [Test]
    public async Task Bind_EmptyContent_IsTheTypeError()
    {
        var (status, _, problem) = Bind("xs:string");

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.LetType);
    }

    [Test]
    public async Task Bind_TwoItems_IsTheTypeError()
    {
        var (status, _, problem) = Bind("xs:string", Element("a"), Element("b"));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.LetType);
    }

    [Test]
    public async Task Bind_ContentThatDoesNotConvert_IsTheTypeError()
    {
        var (status, _, problem) = Bind("xs:integer", Element("a", Text("x")));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.LetType);
    }
}
