namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A local variable of an <c>xsl:function</c> body whose name has a prefix bound only by an <c>sch:ns</c> element resolves through the
/// namespaces of the schema (#1374; XPath 2.0 section 3.1.2).
/// </summary>
public class PrefixedLocalVariableTests
{
    private static ISchematronValidator Validator(string prefix = "custom", string extraNs = "") =>
        Builder(
                Wrap(
                    "<ns prefix=\"custom\" uri=\"urn:custom\"/>"
                        + extraNs
                        + "<xsl:function name=\"custom:valid\" as=\"xs:boolean\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
                        + "<xsl:param name=\"code\" as=\"xs:string?\"/>"
                        + "<xsl:variable name=\""
                        + prefix
                        + ":codes\" as=\"xs:string\" select=\"'380 389'\"/>"
                        + "<xsl:sequence select=\"$code = tokenize($"
                        + prefix
                        + ":codes, ' ')\"/>"
                        + "</xsl:function>"
                        + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"custom:valid(@c)\">Failed.</assert></rule></pattern>",
                    " queryBinding=\"xslt2\" schematronEdition=\"2025\""
                ),
                "file:///schemas/rules.sch"
            )
            .BuildNow();

    [Test]
    public async Task Function_PrefixedLocalVariable_ResolvesThroughSchemaNamespaces()
    {
        var validator = Validator();

        await Assert.That(Validate(validator, "<doc c=\"389\"/>").IsValid).IsTrue();
        await Assert.That(Validate(validator, "<doc c=\"1\"/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Function_PrefixedLocalVariable_SkipsNonMatchingSchemaNamespaces()
    {
        var validator = Validator(extraNs: "<ns prefix=\"other\" uri=\"urn:other\"/>");

        await Assert.That(Validate(validator, "<doc c=\"389\"/>").IsValid).IsTrue();
        await Assert.That(Validate(validator, "<doc c=\"1\"/>").IsValid).IsFalse();
    }

    [Test]
    public async Task Function_PrefixedLocalVariable_WithUnboundPrefix_FailsCompilation() =>
        await Assert.That(() => Validator(prefix: "unbound")).ThrowsExactly<SchemaCompilationException>();
}
