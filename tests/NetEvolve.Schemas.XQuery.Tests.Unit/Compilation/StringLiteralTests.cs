namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class StringLiteralTests
{
    [Test]
    [Arguments("\"a&amp;b\"", "a&b")]
    [Arguments("\"&#x41;\"", "A")]
    [Arguments("\"&#65;\"", "A")]
    public async Task Literal_EntityAndCharacterReferences_Evaluate(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("\"it\"\"s\"", "it\"s")]
    [Arguments("'it''s'", "it's")]
    [Arguments("\"\"\"\"", "\"")]
    [Arguments("''''", "'")]
    [Arguments("'say \"hi\"'", "say \"hi\"")]
    [Arguments("\"don't\"", "don't")]
    [Arguments("\"\"", "")]
    [Arguments("\"&lt;&gt;&amp;&quot;&apos;\"", "<>&\"'")]
    [Arguments("'&quot;&apos;'", "\"'")]
    [Arguments("\"&#8364;\"", "\u20ac")]
    [Arguments("\"&#x20AC;&#x1F600;\"", "\u20ac\U0001F600")]
    [Arguments("\"&#x9;&#xA;&#xD;\"", "\t\n\r")]
    [Arguments("\"a&#x26;amp;b\"", "a&amp;b")] // a reference is decoded once
    [Arguments("\"x &amp;&amp; y\"", "x && y")]
    [Arguments("\"&#0000065;\"", "A")]
    [Arguments("\"\"\"&amp;\"\"\"", "\"&\"")]
    public async Task Literal_Value_IsAsSpecified(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("\"&unknown;\"")]
    [Arguments("'&unknown;'")]
    [Arguments("\"&AMP;\"")]
    [Arguments("\"&nbsp;\"")]
    [Arguments("\"&\"")]
    [Arguments("\"a & b\"")]
    [Arguments("\"&amp\"")]
    [Arguments("\"&;\"")]
    [Arguments("\"&#;\"")]
    [Arguments("\"&#x;\"")]
    [Arguments("\"&#xZZ;\"")]
    [Arguments("\"&#12a;\"")]
    [Arguments("\"&#X41;\"")]
    [Arguments("\"&#65\"")]
    [Arguments("\"test")]
    [Arguments("'test")]
    [Arguments("'test\"")]
    [Arguments("\"test'")]
    [Arguments("'f'oo'")]
    public async Task Literal_Malformed_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("\"&#0;\"")]
    [Arguments("\"&#x0;\"")]
    [Arguments("\"&#1;\"")]
    [Arguments("\"&#xB;\"")]
    [Arguments("\"&#xD800;\"")]
    [Arguments("\"&#xDFFF;\"")]
    [Arguments("\"&#xFFFE;\"")]
    [Arguments("\"&#xFFFF;\"")]
    [Arguments("\"&#x110000;\"")]
    [Arguments("\"&#99999999999999999999;\"")]
    public async Task Literal_CharacterReferenceToAnIllegalCharacter_RaisesXQST0090(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0090");

    [Test]
    public async Task Diagnostic_Xqst0090_PointsAtTheReference()
    {
        const string query = "1, \"ab&#0;cd\"";

        var result = XQuery.Compilation.XQueryCompiler.TryCompile(query);

        await Assert.That(result.Diagnostic.Offset).IsEqualTo(query.IndexOf("&#0;", StringComparison.Ordinal));
        await Assert.That(result.Diagnostic.Length).IsEqualTo(4);
    }

    [Test]
    public async Task Literal_InsideNestedExpressions_IsDecoded()
    {
        await Assert.That(Run("fn:concat(\"a&amp;\", 'b&lt;', (\"&#x43;\")[1])")).IsEqualTo(("a&b<C", string.Empty));
        await Assert
            .That(Run("for $s in (\"&amp;\", \"&gt;\") return fn:string-length($s)"))
            .IsEqualTo(("1 1", string.Empty));
        await Assert
            .That(Run("if (\"&#x41;\" eq \"A\") then \"&lt;yes&gt;\" else \"no\""))
            .IsEqualTo(("<yes>", string.Empty));
        await Assert.That(Run("\"a&amp;b\" eq 'a&amp;b'")).IsEqualTo(("true", string.Empty));
    }

    [Test]
    public async Task Literal_UnknownReferenceInANestedExpression_RaisesXPST0003() =>
        await Assert.That(Run("fn:concat(\"a\", \"&unknown;\")").Code).IsEqualTo("XPST0003");
}
