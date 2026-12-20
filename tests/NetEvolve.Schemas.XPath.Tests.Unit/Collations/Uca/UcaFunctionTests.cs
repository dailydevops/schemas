namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

/// <summary>
/// The Unicode collation through whole expressions: the collation argument of the string and sequence functions resolves the URI of the
/// Unicode Collation Algorithm (primary strength), and the operations that need collation units are FOCH0004 in this slice.
/// </summary>
public class UcaFunctionTests
{
    private const string Uca = "'http://www.w3.org/2013/collation/UCA?strength=primary'";

    [Test]
    [Arguments("compare('a', 'A', " + Uca + ")", "integer:0")]
    [Arguments("compare('résumé', 'RESUME', " + Uca + ")", "integer:0")]
    [Arguments("compare('α', 'Α', " + Uca + ")", "integer:0")]
    [Arguments("compare('привет', 'ПРИВЕТ', " + Uca + ")", "integer:0")]
    [Arguments("compare('a', 'b', " + Uca + ")", "integer:-1")]
    [Arguments("compare('ω', 'а', " + Uca + ")", "integer:-1")]
    [Arguments("compare('b', 'A', " + Uca + ")", "integer:1")]
    [Arguments("compare('z', 'α', " + Uca + ")", "integer:-1")]
    [Arguments(
        "compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=primary;caseFirst=upper')",
        "integer:0"
    )]
    [Arguments("count(distinct-values(('a', 'A', 'é', 'e', 'b', 'Ω', 'ω'), " + Uca + "))", "integer:4")]
    [Arguments("deep-equal(('a', 'É'), ('A', 'e'), " + Uca + ")", "boolean:True")]
    [Arguments("deep-equal(('a', 'É'), ('A', 'f'), " + Uca + ")", "boolean:False")]
    [Arguments("max(('a', 'B', 'c'), " + Uca + ")", "string:c")]
    [Arguments("min(('b', 'A', 'c'), " + Uca + ")", "string:A")]
    [Arguments(
        "compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=tertiary;caseFirst=upper')",
        "integer:1"
    )]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=quaternary')", "integer:-1")]
    [Arguments(
        "compare('Epee', 'épee', 'http://www.w3.org/2013/collation/UCA?strength=primary;caseLevel=yes')",
        "integer:1"
    )]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=secondary')", "integer:0")]
    [Arguments("compare('e', 'é', 'http://www.w3.org/2013/collation/UCA?strength=secondary')", "integer:-1")]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=tertiary')", "integer:-1")]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA')", "integer:-1")]
    [Arguments("compare('A', 'á', 'http://www.w3.org/2013/collation/UCA')", "integer:-1")]
    [Arguments("count(distinct-values(('a', 'A', 'á', 'a'), 'http://www.w3.org/2013/collation/UCA'))", "integer:3")]
    [Arguments(
        "count(distinct-values(('a', 'A', 'á', 'a'), 'http://www.w3.org/2013/collation/UCA?strength=secondary'))",
        "integer:2"
    )]
    [Arguments("'a' = 'A'", "boolean:False")]
    [Arguments(
        "compare('é', 'e' || codepoints-to-string(769), 'http://www.w3.org/2013/collation/UCA?strength=identical')",
        "integer:0"
    )]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=identical')", "integer:-1")]
    public async Task Expression_UsesTheUnicodeCollation(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=identical;alternate=shifted')",
        "FOCH0002"
    )]
    [Arguments(
        "compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?strength=quaternary;alternate=shifted')",
        "FOCH0002"
    )]
    [Arguments("compare('a', 'A', 'http://www.w3.org/2013/collation/UCA?lang=de;strength=primary')", "FOCH0002")]
    [Arguments("contains('tattoo', 't', " + Uca + ")", "FOCH0004")]
    [Arguments("starts-with('tattoo', 't', " + Uca + ")", "FOCH0004")]
    [Arguments("ends-with('tattoo', 't', " + Uca + ")", "FOCH0004")]
    [Arguments("substring-before('tattoo', 't', " + Uca + ")", "FOCH0004")]
    [Arguments("substring-after('tattoo', 't', " + Uca + ")", "FOCH0004")]
    public async Task Expression_WithoutASupportedCollationOperation_RaisesTheCode(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(expression)).IsEqualTo(code);
    }
}
