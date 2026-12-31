namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// XPath 4.0 defines an order for every atomic type, because a value comparison is defined by <c>fn:compare</c>: the ordering operators
/// accept <c>xs:QName</c> (by namespace URI, then local name, as codepoints), the five Gregorian types (by their start in the timeline), and
/// <c>xs:duration</c> with the two duration subtypes (by months, then by seconds). Under XPath 3.1 and lower these operands stay XPTY0004.
/// </summary>
public class OrderedComparisonTests
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    [Test]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.142S') lt xs:duration('P1999Y10M3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.143S') le xs:duration('P1999Y10M3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.144S') gt xs:duration('P1999Y10M3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.143S') ge xs:duration('P1999Y10M3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.143S') ge xs:dayTimeDuration('P3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1999Y10M3DT08H34M12.143S') gt xs:dayTimeDuration('P3DT08H34M12.143S')", "boolean:True")]
    [Arguments("xs:duration('P1Y') lt xs:duration('P13M')", "boolean:True")]
    [Arguments("xs:duration('P1Y') lt xs:yearMonthDuration('P13M')", "boolean:True")]
    [Arguments("xs:yearMonthDuration('P13M') gt xs:duration('P1Y')", "boolean:True")]
    [Arguments("xs:duration('P3D') gt xs:dayTimeDuration('PT48H')", "boolean:True")]
    [Arguments("xs:duration('PT1H') gt xs:dayTimeDuration('PT30M')", "boolean:True")]
    [Arguments("xs:duration('P1D') le xs:dayTimeDuration('PT24H')", "boolean:True")]
    [Arguments("xs:duration('P1D') lt xs:dayTimeDuration('PT24H')", "boolean:False")]
    [Arguments("xs:yearMonthDuration('P1Y') gt xs:dayTimeDuration('P400D')", "boolean:True")]
    [Arguments("xs:duration('P1Y') < xs:duration('P13M')", "boolean:True")]
    [Arguments("xs:duration('P3D') > xs:dayTimeDuration('PT48H')", "boolean:True")]
    [Arguments("xs:duration('P1Y') <= xs:yearMonthDuration('P12M')", "boolean:True")]
    [Arguments("xs:duration('P1Y') >= xs:yearMonthDuration('P13M')", "boolean:False")]
    public async Task Duration_UnderXPath40_IsOrderedByMonthsThenSeconds(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("QName('example.com/', 'p:ncname') lt QName('example.com/', 'p:ncname')", "boolean:False")]
    [Arguments("QName('example.com/', 'p:ncname') le QName('example.com/', 'p:ncname')", "boolean:True")]
    [Arguments("QName('example.com/', 'p:ncname') gt QName('example.com/', 'p:ncname')", "boolean:False")]
    [Arguments("QName('example.com/', 'p:ncname') ge QName('example.com/', 'p:ncname')", "boolean:True")]
    [Arguments("QName('example.com/', 'p:a') lt QName('example.com/', 'q:b')", "boolean:True")]
    [Arguments("QName('example.com/', 'a') gt QName('example.com/', 'a1')", "boolean:False")]
    [Arguments("QName('a', 'z') lt QName('b', 'a')", "boolean:True")]
    [Arguments("QName('" + XmlNamespace + "', 'space') gt QName('', 'space')", "boolean:True")]
    [Arguments("QName('" + XmlNamespace + "', 'id') lt QName('" + XmlNamespace + "', 'space')", "boolean:True")]
    [Arguments("QName('" + XmlNamespace + "', 'space') > QName('', 'space')", "boolean:True")]
    [Arguments("QName('" + XmlNamespace + "', 'id') < QName('" + XmlNamespace + "', 'space')", "boolean:True")]
    [Arguments("QName('', codepoints-to-string(63744)) lt QName('', codepoints-to-string(65536))", "boolean:True")]
    [Arguments("compare(QName('', codepoints-to-string(63744)), QName('', codepoints-to-string(65536)))", "integer:-1")]
    [Arguments(
        "local-name-from-QName(array:sort-by([QName('urn:a', 'y'), QName('urn:a', 'x')], map {})(1))",
        "string:x"
    )]
    public async Task QName_UnderXPath40_IsOrderedByNamespaceThenLocalName(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:gYear('2000') lt xs:gYear('2001')", "boolean:True")]
    [Arguments("xs:gYear('2001') le xs:gYear('2001')", "boolean:True")]
    [Arguments("xs:gYear('2001') gt xs:gYear('2001')", "boolean:False")]
    [Arguments("xs:gYear('9999') ge xs:gYear('9998')", "boolean:True")]
    [Arguments("xs:gYearMonth('2000-02') gt xs:gYearMonth('2000-01')", "boolean:True")]
    [Arguments("xs:gMonth('--01') lt xs:gMonth('--02')", "boolean:True")]
    [Arguments("xs:gMonthDay('--01-31') lt xs:gMonthDay('--02-01')", "boolean:True")]
    [Arguments("xs:gDay('---01') lt xs:gDay('---02')", "boolean:True")]
    [Arguments("xs:gDay('---03') <= xs:gDay('---02')", "boolean:False")]
    [Arguments("xs:gYear('2000') < xs:gYear('2001')", "boolean:True")]
    [Arguments("(xs:gYear('2000'), xs:gYear('2005')) > xs:gYear('2004')", "boolean:True")]
    [Arguments("string(fn:highest((xs:gYear('9998'), xs:gYear('9999'))))", "string:9999")]
    [Arguments("string(fn:lowest((xs:gYear('9998'), xs:gYear('9999'))))", "string:9998")]
    public async Task Gregorian_UnderXPath40_IsOrdered(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("xs:duration('P1Y') lt xs:duration('P13M')", XPathVersion.V31)]
    [Arguments("xs:duration('P1Y') lt xs:duration('P13M')", XPathVersion.V30)]
    [Arguments("xs:duration('P3D') gt xs:dayTimeDuration('PT48H')", XPathVersion.V31)]
    [Arguments("xs:yearMonthDuration('P1Y') gt xs:dayTimeDuration('P1D')", XPathVersion.V31)]
    [Arguments("QName('a', 'b') lt QName('a', 'c')", XPathVersion.V31)]
    [Arguments("QName('a', 'b') ge QName('a', 'c')", XPathVersion.V30)]
    [Arguments("xs:gYear('2000') lt xs:gYear('2001')", XPathVersion.V31)]
    [Arguments("xs:gMonth('--01') >= xs:gMonth('--02')", XPathVersion.V31)]
    [Arguments("xs:gDay('---01') > xs:gDay('---02')", XPathVersion.V30)]
    public async Task Ordering_UnderXPath31AndLower_StaysXPTY0004(string expression, XPathVersion version) =>
        await Assert.That(Code(expression, version)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("xs:yearMonthDuration('P1Y') lt xs:yearMonthDuration('P2Y')", XPathVersion.V31, "boolean:True")]
    [Arguments("xs:duration('P1Y') eq xs:duration('P12M')", XPathVersion.V31, "boolean:True")]
    [Arguments("QName('a', 'b') eq QName('a', 'b')", XPathVersion.V31, "boolean:True")]
    [Arguments("xs:gYear('2000') eq xs:gYear('2000')", XPathVersion.V31, "boolean:True")]
    public async Task Equality_AndOrderedDurationSubtypes_AreUnchanged(
        string expression,
        XPathVersion version,
        string expected
    ) => await Assert.That(Run(expression, version)).IsEqualTo(expected);

    private static string Run(string expression, XPathVersion version) =>
        ArithmeticFixture.Describe(Evaluate(expression, version));

    private static string Code(string expression, XPathVersion version)
    {
        try
        {
            _ = Evaluate(expression, version);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static XdmSequence Evaluate(string expression, XPathVersion version)
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .Build();
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            context,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        using var evaluation = new XPathEvaluationContext();
        return (compiled ?? throw new XPathException(diagnostic)).Evaluate(evaluation);
    }
}
