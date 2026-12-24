namespace NetEvolve.Schemas.XQuery.Tests.Unit.Unsupported;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class SchemaFeatureRejectionTests
{
    [Test]
    [Arguments("validate { <a/> }")]
    [Arguments("validate lax { 1 }")]
    [Arguments("validate strict { 1 }")]
    [Arguments("validate type xs:integer { 1 }")]
    [Arguments("validate type xs:untyped { 1 }")]
    [Arguments("validate{1}")]
    [Arguments("validate lax{1}")]
    [Arguments("(validate { 1 }, 2)")]
    [Arguments("for $i in 1 return validate strict { $i }")]
    [Arguments("(: c :) validate (: c :) lax (: c :) { 1 }")]
    [Arguments("1 + validate { 1 }")]
    public async Task ValidateExpression_IsXQST0075(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0075");

    // Without the braced operand the word is a name test, never a validate expression.
    [Test]
    [Arguments("validate", "XPDY0002")]
    [Arguments("validate/child", "XPDY0002")]
    [Arguments("validate lax", "XPST0003")]
    [Arguments("validate type", "XPST0003")]
    public async Task ValidateWord_WithoutTheBracedOperand_IsAnOrdinaryName(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("import schema \"urn:x\"; 1")]
    [Arguments("import schema \"urn:x\" at \"x.xsd\"; 1")]
    [Arguments("import schema \"urn:x\" at \"a.xsd\", \"b.xsd\"; 1")]
    [Arguments("import schema namespace p = \"urn:x\"; 1")]
    [Arguments("import schema namespace p = \"urn:x\" at \"x.xsd\"; 1")]
    [Arguments("import schema default element namespace \"urn:x\"; 1")]
    [Arguments("import schema default element namespace \"urn:x\" at \"x.xsd\"; 1")]
    [Arguments("xquery version \"1.0\"; import schema \"urn:x\"; 1")]
    [Arguments("(: c :) import (: c :) schema (: c :) \"urn:x\"; 1")]
    [Arguments("import schema \"\"; 1")]
    public async Task ImportSchema_WithAndWithoutAPrefix_IsXQST0009(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0009");

    [Test]
    public async Task ValidateAndImportSchema_AreRejectedAtCompileTime()
    {
        var validate = NetEvolve.Schemas.XQuery.Compilation.XQueryCompiler.TryCompile("validate lax { 1 }");
        var import = NetEvolve.Schemas.XQuery.Compilation.XQueryCompiler.TryCompile("import schema \"urn:x\"; 1");

        await Assert.That(validate.Success).IsFalse();
        await Assert.That(validate.Diagnostic.Code).IsEqualTo("XQST0075");
        await Assert.That(import.Success).IsFalse();
        await Assert.That(import.Diagnostic.Code).IsEqualTo("XQST0009");
    }
}
