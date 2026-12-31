namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// XPath 4.0 compares <c>xs:decimal</c>, <c>xs:float</c>, and <c>xs:double</c> values by their exact value, so a value of one type is not
/// equal to the nearest value of another (qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49). The rule covers the value and
/// general comparisons, the casts of untyped values, <c>fn:distinct-values</c>, <c>fn:duplicate-values</c>, <c>fn:all-equal</c>,
/// <c>fn:all-different</c>, and the sort functions. XPath 3.1 and lower keep the promotion to the wider type.
/// </summary>
public class ExactNumericComparisonTests
{
    [Test]
    // The decimal 0.1 is not the double nearest to it; that double is a little larger.
    [Arguments("0.1e0 eq 0.1", "boolean:False")]
    [Arguments("0.1 eq 0.1e0", "boolean:False")]
    [Arguments("0.1e0 ne 0.1", "boolean:True")]
    [Arguments("0.1 lt 0.1e0", "boolean:True")]
    [Arguments("0.1e0 gt 0.1", "boolean:True")]
    [Arguments("0.1e0 le 0.1", "boolean:False")]
    [Arguments("0.1 le 0.1e0", "boolean:True")]
    [Arguments("0.1e0 ge 0.1", "boolean:True")]
    [Arguments("xs:float('0.1') eq 0.1", "boolean:False")]
    [Arguments("xs:float('0.1') eq xs:double('0.1')", "boolean:False")]
    [Arguments("xs:float('0.5') eq xs:double('0.5')", "boolean:True")]
    // An integer beyond 2^53 is not the double that it rounds to.
    [Arguments("9007199254740993 eq 9007199254740992e0", "boolean:False")]
    [Arguments("9007199254740993 gt 9007199254740992e0", "boolean:True")]
    [Arguments("9007199254740992 eq 9007199254740992e0", "boolean:True")]
    // Values that two types hold exactly stay equal.
    [Arguments("0.5e0 eq 0.5", "boolean:True")]
    [Arguments("xs:float('1.5') eq 1.5", "boolean:True")]
    [Arguments("xs:float('1.5') lt 3", "boolean:True")]
    [Arguments("2.0e0 eq 2", "boolean:True")]
    [Arguments("xs:double('-0') eq 0.0", "boolean:True")]
    [Arguments("xs:double('-0') lt 0.0", "boolean:False")]
    // NaN is ordered against nothing, and the infinities beyond every finite value.
    [Arguments("xs:double('NaN') eq 1.0", "boolean:False")]
    [Arguments("xs:double('NaN') ne 1.0", "boolean:True")]
    [Arguments("1.0 lt xs:double('NaN')", "boolean:False")]
    [Arguments("xs:double('INF') gt 1.0", "boolean:True")]
    [Arguments("1.0 lt xs:double('INF')", "boolean:True")]
    [Arguments("xs:double('INF') eq 1.0", "boolean:False")]
    [Arguments("xs:double('-INF') lt 0.1", "boolean:True")]
    [Arguments("0.1 gt xs:double('-INF')", "boolean:True")]
    [Arguments("xs:float('INF') gt 100000000000000000000000000000000000000000000000000000.0", "boolean:True")]
    [Arguments("1e300 gt 1.0", "boolean:True")]
    [Arguments("1.0 lt 1e300", "boolean:True")]
    [Arguments("1e-300 gt 0.0", "boolean:True")]
    [Arguments("1e-300 lt 0.000000000000000000000000000000001", "boolean:True")]
    public async Task ValueComparison_ComparesTheExactValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(1.1, 2.1, 3.1) = (1.1e0, 2.1e0, 3.1e0)", "boolean:False")]
    [Arguments("(1.1, 2.1, 3.1, year-from-date(current-date())) = (1.1e0, 2.1e0, 3.1e0)", "boolean:False")]
    [Arguments("0.1e0 = 0.1", "boolean:False")]
    [Arguments("0.1e0 != 0.1", "boolean:True")]
    [Arguments("9007199254740993 = 9007199254740992e0", "boolean:False")]
    [Arguments("9007199254740993 > 9007199254740992e0", "boolean:True")]
    [Arguments("(1.5, 0.1) = (0.1e0, 1.5e0)", "boolean:True")]
    // An untyped value is cast to the primitive type of the number it is compared with, and to xs:double when that fails.
    [Arguments("xs:untypedAtomic('9007199254740993') = 9007199254740992", "boolean:False")]
    [Arguments("xs:untypedAtomic('9007199254740993') > 9007199254740992", "boolean:True")]
    [Arguments("9007199254740992 < xs:untypedAtomic('9007199254740993')", "boolean:True")]
    [Arguments("xs:untypedAtomic('0.30000000000000001') > 0.3", "boolean:True")]
    [Arguments("xs:untypedAtomic('0.30000000000000001') > 0.3e0", "boolean:False")]
    [Arguments("xs:untypedAtomic('1.5') = 1.5e0", "boolean:True")]
    [Arguments("xs:untypedAtomic('1e0') = 1", "boolean:True")]
    [Arguments("xs:untypedAtomic('1.5') = xs:float('1.5')", "boolean:True")]
    [Arguments("parse-xml('<a>1.2e0</a>')/* = (1.2, 1.3)", "boolean:False")]
    [Arguments("parse-xml('<a>1.2</a>')/* = (1.2, 1.3)", "boolean:True")]
    [Arguments("parse-xml('<a>0.1</a>')/* = 0.1e0", "boolean:True")]
    public async Task GeneralComparison_ComparesTheExactValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    // An untyped "+INF" is a float and a double under XPath 4.0, also on the way from a decimal to the double fallback.
    [Arguments("xs:float('INF') = xs:untypedAtomic('+INF')")]
    [Arguments("1.0 < xs:untypedAtomic('+INF')")]
    public async Task GeneralComparison_CastsAnUntypedPlusInf(string expression)
    {
        var compiled = MapFixture.TryCompile(expression, out _, XPathVersion.V40);
        // The public entry point sets this flag from the version of the expression.
        using var context = new XPathEvaluationContext { Xsd11Floating = true };

        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("fn:number(xs:decimal('617375191608514839')) eq 617375191608514839", "boolean:False")]
    [Arguments("fn:number(xs:integer('830993497117024304')) eq 830993497117024304", "boolean:False")]
    [Arguments("fn:number(xs:long('-47175562203048468')) eq -47175562203048468", "boolean:False")]
    [Arguments("fn:number(xs:positiveInteger('52704602390610033')) eq 52704602390610033", "boolean:False")]
    [Arguments("array:filter([1.1, 2.1, 3.1, 4.1], fn{. lt 3.1e0}) => array:size()", "integer:3")]
    [Arguments("count(distinct-values((1.1, 2.1, 3.1, 4.1, 1.1e0, 2.1e0, 3.1e0, 4.1e0)))", "integer:8")]
    [Arguments("count(distinct-values((1.5, 1.5e0, 1, 1.0, 1e0)))", "integer:2")]
    [Arguments("count(distinct-values((xs:decimal('1.2'), xs:float('1.2'))))", "integer:2")]
    [Arguments("count(distinct-values((xs:decimal('1.2'), xs:double('1.2'))))", "integer:2")]
    [Arguments("count(distinct-values((xs:float('NaN'), xs:double('NaN'))))", "integer:1")]
    [Arguments("count(duplicate-values((1.1, 2.1, 3.1, 4.1, 1.1e0, 2.1e0, 3.1e0, 4.1e0)))", "integer:0")]
    [Arguments(
        "count(duplicate-values((xs:float('1.0'), xs:decimal('1.0000000000100000000001'), xs:double('1.00000000001'))))",
        "integer:0"
    )]
    [Arguments("count(duplicate-values((xs:decimal('1.2'), xs:float('1.2'))))", "integer:0")]
    [Arguments("count(duplicate-values((xs:decimal('1.2'), xs:double('1.2'))))", "integer:0")]
    [Arguments("count(duplicate-values((1.5, 1.5e0)))", "integer:1")]
    [Arguments("fn:all-different((xs:decimal('1.2'), xs:double('1.2')))", "boolean:True")]
    [Arguments("fn:all-different((1.5, 1.5e0))", "boolean:False")]
    [Arguments("fn:all-equal((xs:decimal('1.2'), xs:double('1.2')))", "boolean:False")]
    [Arguments("fn:all-equal((1.5, 1.5e0, 3 div 2))", "boolean:True")]
    [Arguments("index-of((1.1, 1.1e0, 2), 1.1e0)", "integer:2")]
    public async Task Functions_CompareTheExactValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "array:sort-by([1.1, 2.1, 3.1, 4.1, 1.1e0, 2.1e0, 3.1e0, 4.1e0], {'key': fn{.}})?(1, 3, 5, 8) instance of xs:decimal+",
        "boolean:True"
    )]
    [Arguments(
        "array:sort-by([1.1, 2.1, 3.1, 4.1, 1.1e0, 2.1e0, 3.1e0, 4.1e0], {'key': fn{.}})?(2, 4, 6, 7) instance of xs:double+",
        "boolean:True"
    )]
    [Arguments("array:sort([1.1e0, 1.1, 2.1e0, 2.1, 4.1, 4.1e0])?(1, 3, 6) instance of xs:decimal+", "boolean:True")]
    [Arguments("array:sort([1.1e0, 1.1, 2.1e0, 2.1, 4.1, 4.1e0])?(2, 4, 5) instance of xs:double+", "boolean:True")]
    public async Task Sorting_OrdersByTheExactValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("0.1e0 eq 0.1", "boolean:True")]
    [Arguments("0.1 lt 0.1e0", "boolean:False")]
    [Arguments("9007199254740993 eq 9007199254740992e0", "boolean:True")]
    [Arguments("xs:float('0.1') eq 0.1", "boolean:True")]
    [Arguments("(1.1, 2.1) = (1.1e0, 2.1e0)", "boolean:True")]
    [Arguments("xs:untypedAtomic('9007199254740993') = 9007199254740992", "boolean:True")]
    [Arguments("xs:untypedAtomic('0.30000000000000001') > 0.3", "boolean:False")]
    [Arguments("count(distinct-values((1.1, 1.1e0)))", "integer:1")]
    [Arguments("index-of((1.1, 2), 1.1e0)", "integer:1")]
    [Arguments("fn:number(xs:integer('830993497117024304')) eq 830993497117024304", "boolean:True")]
    public async Task XPath31_KeepsThePromotionToTheWiderType(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo(expected);

    [Test]
    [Arguments("sort((1.1e0, 1.1))[1] instance of xs:decimal", "boolean:True")]
    [Arguments("sort((1.1e0, 1.1, 4.1, 4.1e0))[4] instance of xs:decimal", "boolean:True")]
    [Arguments("sort((4.1, 4.1e0))[1] instance of xs:double", "boolean:True")]
    [Arguments("sort-by((1.1e0, 1.1), {'key': fn{.}})[1] instance of xs:decimal", "boolean:True")]
    [Arguments("highest((1.1e0, 1.1)) instance of xs:double", "boolean:True")]
    [Arguments("lowest((1.1e0, 1.1)) instance of xs:decimal", "boolean:True")]
    [Arguments("lowest((4.1e0, 4.1)) instance of xs:double", "boolean:True")]
    public async Task SortFunctions_OrderByTheExactValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "count(parse-xml('<r><a>9007199254740993</a></r>')/r/a[. = 9007199254740992])",
        "integer:0",
        XPathVersion.V40
    )]
    [Arguments(
        "count(parse-xml('<r><a>9007199254740993</a></r>')/r/a[. > 9007199254740992])",
        "integer:1",
        XPathVersion.V40
    )]
    [Arguments("count(parse-xml('<r><a>0.1</a></r>')/r/a[. = 0.1])", "integer:1", XPathVersion.V40)]
    [Arguments("count(parse-xml('<r><a>0.1</a></r>')/r/a[. = 0.1e0])", "integer:1", XPathVersion.V40)]
    [Arguments("count(parse-xml('<r><a>0.1</a></r>')/r/a[0.1e0 = .])", "integer:1", XPathVersion.V40)]
    [Arguments("count(parse-xml('<r><a>0.1</a></r>')/r/a[0.1 < 0.1e0])", "integer:1", XPathVersion.V40)]
    [Arguments(
        "count(parse-xml('<r><a>9007199254740993</a></r>')/r/a[. = 9007199254740992])",
        "integer:1",
        XPathVersion.V31
    )]
    [Arguments(
        "count(parse-xml('<r><a>9007199254740993</a></r>')/r/a[. > 9007199254740992])",
        "integer:0",
        XPathVersion.V31
    )]
    public async Task PathPredicate_ComparesTheExactValues(string expression, string expected, XPathVersion version) =>
        await Assert.That(Run(expression, version)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:hexBinary('41') eq xs:base64Binary('QQ==')", "boolean:True")]
    [Arguments("xs:base64Binary('QQ==') eq xs:hexBinary('41')", "boolean:True")]
    [Arguments("xs:hexBinary('41') ne xs:base64Binary('Qg==')", "boolean:True")]
    [Arguments("xs:hexBinary('41') lt xs:base64Binary('Qg==')", "boolean:True")]
    [Arguments("xs:base64Binary('Qg==') ge xs:hexBinary('41')", "boolean:True")]
    [Arguments("xs:hexBinary('41') = xs:base64Binary('QQ==')", "boolean:True")]
    public async Task BinaryComparison_ComparesAHexBinaryWithABase64Binary(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:hexBinary('41') eq xs:base64Binary('QQ==')")]
    [Arguments("xs:hexBinary('41') lt xs:base64Binary('Qg==')")]
    public async Task XPath31_KeepsTheTypeErrorForAHexBinaryAndABase64Binary(string expression) =>
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("XPTY0004");
}
