namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>Matching of the simple record types of XPath 4.0 by <c>instance of</c> and <c>treat as</c>.</summary>
public class RecordTypeTests
{
    [Test]
    [Arguments("map{'a': 'x', 'b': 1} instance of record(a as xs:string, b as xs:integer)", "boolean:True")]
    [Arguments("map{'b': 1, 'a': 'x'} instance of record(a as xs:string, b as xs:integer)", "boolean:True")]
    [Arguments("map{'a': 'x', 'b': 1} instance of record(a as xs:string, b)", "boolean:True")]
    [Arguments("map{'a': 1} instance of record(a)", "boolean:True")]
    [Arguments("map{'a': (1, 2)} instance of record(a)", "boolean:True")]
    [Arguments("map{'a': ()} instance of record(a)", "boolean:True")]
    [Arguments("map{'a': (1, 2)} instance of record(a as xs:integer+)", "boolean:True")]
    [Arguments("map{'a': 'x'} instance of record(a as xs:integer)", "boolean:False")]
    [Arguments("map{'a': 1} instance of record(a as xs:decimal)", "boolean:True")]
    [Arguments("map{'a': ()} instance of record(a as xs:string?)", "boolean:True")]
    [Arguments("map{'a': ()} instance of record(a as xs:string)", "boolean:False")]
    [Arguments("map{'a': map{'b': 1}} instance of record(a as record(b as xs:integer))", "boolean:True")]
    [Arguments("map{'a': map{'b': 'x'}} instance of record(a as record(b as xs:integer))", "boolean:False")]
    [Arguments("map{'a b': 1} instance of record('a b' as xs:integer)", "boolean:True")]
    [Arguments("map{'a': 1} instance of record('a' as xs:integer)", "boolean:True")]
    public async Task InstanceOf_RecordType_MatchesAMapWithExactlyTheDeclaredFields(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{} instance of record()", "boolean:True")]
    [Arguments("map{'a': 1} instance of record()", "boolean:False")]
    [Arguments("map{'a': 1, 'b': 2} instance of record(a, b)", "boolean:True")]
    [Arguments("map{'a': 1, 'b': 2, 'c': 3} instance of record(a, b)", "boolean:False")]
    [Arguments("map{'a': 1} instance of record(a, b)", "boolean:False")]
    [Arguments("map{} instance of record(a)", "boolean:False")]
    [Arguments("map{} instance of record(a as xs:string?)", "boolean:False")]
    [Arguments("map{'b': 1} instance of record(a)", "boolean:False")]
    public async Task InstanceOf_RecordType_IsNotExtensibleAndRequiresEveryField(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{1: 1} instance of record(a)", "boolean:False")]
    [Arguments("map{xs:untypedAtomic('a'): 1} instance of record(a)", "boolean:False")]
    [Arguments("map{xs:anyURI('a'): 1} instance of record(a)", "boolean:False")]
    [Arguments("5 instance of record(a)", "boolean:False")]
    [Arguments("'a' instance of record(*)", "boolean:False")]
    [Arguments("[1] instance of record(a)", "boolean:False")]
    [Arguments("() instance of record(a)", "boolean:False")]
    [Arguments("() instance of record(a)?", "boolean:True")]
    [Arguments("(map{'a': 1}, map{'a': 2}) instance of record(a as xs:integer)+", "boolean:True")]
    [Arguments("(map{'a': 1}, map{'a': 'x'}) instance of record(a as xs:integer)+", "boolean:False")]
    [Arguments("(map{'a': 1}, map{'a': 2}) instance of record(a as xs:integer)", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(xs:string, xs:integer)", "boolean:True")]
    public async Task InstanceOf_RecordType_RejectsKeysThatAreNotStringsAndItemsThatAreNotMaps(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{} instance of record(*)", "boolean:False")]
    [Arguments("map{'a': 1} instance of record(*)", "boolean:False")]
    [Arguments("map{'a': 1} instance of map(*)", "boolean:True")]
    public async Task InstanceOf_AnyRecordType_MatchesNoMapWithoutALabeledRecordType(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{'a': 1} treat as record(a as xs:integer)", "map{'a': 1}")]
    [Arguments("map{'a': 1, 'b': 'x'} treat as record(a, b as xs:string)", "map{'a': 1, 'b': 'x'}")]
    [Arguments("map{} treat as record()", "map{}")]
    public async Task Treat_RecordType_ReturnsAMatchingOperand(string expression, string operand) =>
        await Assert.That(Run(expression)).IsEqualTo(Run(operand));

    [Test]
    [Arguments("map{'a': 'x'} treat as record(a as xs:integer)")]
    [Arguments("map{'a': 1, 'b': 2} treat as record(a)")]
    [Arguments("map{'b': 1} treat as record(a)")]
    [Arguments("map{} treat as record(*)")]
    [Arguments("5 treat as record(a)")]
    public async Task Treat_RecordType_ThatDoesNotMatch_FailsWithXPDY0050(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPDY0050");

    [Test]
    [Arguments("map{'a': 1} instance of record(a)")]
    [Arguments("() instance of record(a)?")]
    [Arguments("map{'a': 1} treat as record(a)")]
    public async Task Compile_RecordType_InVersion31_FailsWithXPST0003(string expression)
    {
        var parsed = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V31, out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("function($m as record(a as xs:integer)) { $m?a }(map{'a': 1})", "integer:1")]
    public async Task Evaluate_RecordTypeInAnInlineFunctionSignature_Binds(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
