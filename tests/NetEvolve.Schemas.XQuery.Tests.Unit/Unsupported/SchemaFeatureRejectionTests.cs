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

    // The target namespace and every location hint are URI literals, so a value outside the lexical space of xs:anyURI is XQST0046 before the missing feature.
    [Test]
    [Arguments("import schema \"urn:x\" at \"%gg\"; 1")]
    [Arguments("import schema \"urn:x\" at \"a.xsd\", \"%gg\"; 1")]
    [Arguments("import schema namespace p = \"urn:x\" at \"%gg\"; 1")]
    [Arguments("import schema default element namespace \"urn:x\" at \"%gg\"; 1")]
    [Arguments("import schema \"http://www.w3.org/\" at \"%gg\"; 1")]
    [Arguments("import schema \"%gg\"; 1")]
    public async Task ImportSchema_WithAnInvalidUri_IsXQST0046(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0046");

    [Test]
    [Arguments("import schema \"urn:x\" at \"  x.xsd  \"; 1")]
    [Arguments("import schema \"urn:x\" at \"\"; 1")]
    public async Task ImportSchema_WithAValidOrEmptyHint_IsStillXQST0009(string query) =>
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

    // The declaration is read as the grammar has it first, so a syntax error wins over the missing feature.
    [Test]
    [Arguments("import schema namespace p := \"urn:x\"; 1")]
    [Arguments("import schema namespace p \"urn:x\"; 1")]
    [Arguments("import schema namespace = \"urn:x\"; 1")]
    [Arguments("import schema default namespace \"urn:x\"; 1")]
    [Arguments("import schema default element \"urn:x\"; 1")]
    [Arguments("import schema \"urn:x\"")]
    [Arguments("import schema \"urn:x\" at; 1")]
    [Arguments("import schema \"urn:x\" at \"a.xsd\",; 1")]
    [Arguments("import schema \"urn:x\" \"a.xsd\"; 1")]
    [Arguments("import schema 1; 1")]
    [Arguments("import schema; 1")]
    public async Task ImportSchema_ThatIsNotValidSyntax_IsXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    // A prefix bound to no namespace (XQST0057) and a redefined xml or xmlns prefix (XQST0070) are errors of the declaration itself.
    [Test]
    [Arguments("import schema namespace foo = \"\" at \"http://www.w3.org/\"; 1", "XQST0057")]
    [Arguments("import schema namespace foo = \"\"; 1", "XQST0057")]
    [Arguments("import schema namespace xml = \"http://www.example.org/\"; 1 + 2", "XQST0070")]
    [Arguments("import schema namespace xmlns = \"http://www.example.org/\"; 1", "XQST0070")]
    [Arguments("import schema namespace p = \"urn:x\"; 1", "XQST0009")]
    public async Task ImportSchema_WithAnInvalidPrefixBinding_UsesTheSpecificCode(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);
}
