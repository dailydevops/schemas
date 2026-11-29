namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions.AssertionModel;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core.TestTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding.EmbeddingNodes;

/// <summary>An XSLT content part in a property cannot be compiled by a build that has no component for it (#855).</summary>
public class AssertionXsltContentTests
{
    [Test]
    public async Task Compile_PropertyWithXsltContentAndNoContentCompiler_ReportsXsltUnsupported()
    {
        var (schema, _, _) = CoreParserFixture.Parse(
            E(
                "schema",
                1,
                1,
                E("properties", 2, 3, E("property", 3, 5, A("id", "p1"), Xsl("value-of", 3, 20, A("select", "@id")))),
                E("pattern", 4, 3)
            )
        );
        var content = (SchematronXsltContent)schema!.Properties!.Items[0].Message.Parts[0];
        using var h = new AssertionHarness(properties: [Property("p1", Message(content))]);
        var assertion = MakeAssert("false", Message("m"), properties: ["p1"]);
        var position = new AssertionPosition(1, 1, 1);

        var ok = AssertionCompiler.TryCompile(assertion, h.Rule, h.Schema, h.Binding, in position, h.Problems, out _);

        await Assert.That(ok).IsFalse();
        await Assert.That(h.Problems.Problems.Select(p => p.Code)).Contains(SchematronDiagnosticCodes.XsltUnsupported);
    }
}
