namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>Choice item types <c>(A | B)</c> and enumeration types <c>enum("a", "b")</c> of XPath 4.0.</summary>
public class XPath40ChoiceAndEnumerationTypeParserTests
{
    private const string One = "SequenceType<Occurrence=ExactlyOne>";

    [Test]
    [Arguments(
        "$x instance of (xs:string | xs:integer)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer))))"
    )]
    [Arguments(
        "$x instance of (xs:string|xs:integer|xs:date)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer) AtomicType(xs:date))))"
    )]
    [Arguments(
        "$x instance of (map(*) | array(*))",
        "InstanceOfExpression(VariableReference(x) " + One + "(ChoiceItemType(AnyMapTest AnyArrayTest)))"
    )]
    [Arguments(
        "$x instance of (element() | text())",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(ChoiceItemType(KindItemType(ElementTest<IsNillable=False>) KindItemType(TextTest))))"
    )]
    [Arguments(
        "$x instance of ((xs:string | xs:integer) | xs:date)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(ChoiceItemType(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer)) AtomicType(xs:date))))"
    )]
    [Arguments(
        "$x treat as (xs:string | xs:integer)",
        "TreatExpression(VariableReference(x) "
            + One
            + "(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer))))"
    )]
    [Arguments(
        "$x instance of (xs:string | xs:integer)?",
        "InstanceOfExpression(VariableReference(x) "
            + "SequenceType<Occurrence=ZeroOrOne>(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer))))"
    )]
    [Arguments(
        "$x instance of (xs:string | xs:integer)*",
        "InstanceOfExpression(VariableReference(x) "
            + "SequenceType<Occurrence=ZeroOrMore>(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer))))"
    )]
    [Arguments(
        "$x instance of (xs:string | xs:integer)+",
        "InstanceOfExpression(VariableReference(x) "
            + "SequenceType<Occurrence=OneOrMore>(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer))))"
    )]
    [Arguments(
        "$x instance of map(xs:string, (xs:string | xs:integer)*)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedMapTest(AtomicType(xs:string) "
            + "SequenceType<Occurrence=ZeroOrMore>(ChoiceItemType(AtomicType(xs:string) AtomicType(xs:integer)))))"
            + ")"
    )]
    public async Task Parse_ChoiceItemType_BuildsTheChoiceNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "$x instance of map((xs:integer | xs:string), item()*)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedMapTest(ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string)) "
            + "SequenceType<Occurrence=ZeroOrMore>(AnyItemType))))"
    )]
    [Arguments(
        "$x instance of map((xs:integer|xs:string|xs:date), xs:string)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedMapTest(ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string) AtomicType(xs:date)) "
            + One
            + "(AtomicType(xs:string)))))"
    )]
    [Arguments(
        "$x instance of map(((xs:integer | xs:string) | xs:date), xs:string)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedMapTest(ChoiceItemType(ChoiceItemType(AtomicType(xs:integer) AtomicType(xs:string)) "
            + "AtomicType(xs:date)) "
            + One
            + "(AtomicType(xs:string)))))"
    )]
    public async Task Parse_ChoiceItemTypeAsMapKey_BuildsTheChoiceKey(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("item()", "AnyItemType")]
    [Arguments("enum('a')", "EnumerationType")]
    [Arguments("record(a)", "TypedRecordTest")]
    [Arguments("record(*)", "AnyRecordTest")]
    [Arguments("node()", "KindItemType")]
    [Arguments("element(a)", "KindItemType")]
    [Arguments("jnode()", "JNodeType")]
    [Arguments("fn(*)", "AnyFunctionTest")]
    [Arguments("function(xs:string) as item()", "TypedFunctionTest")]
    [Arguments("map(*)", "AnyMapTest")]
    [Arguments("map(item(), item())", "TypedMapTest")]
    [Arguments("array(*)", "AnyArrayTest")]
    [Arguments("array(item())", "TypedArrayTest")]
    [Arguments("(xs:string)", "ParenthesizedItemType")]
    [Arguments("(xs:string | node())", "ChoiceItemType")]
    public async Task Parse_AnyItemTypeAsMapKey_BuildsTheKey(string key, string node) =>
        await Assert
            .That(Tree($"$x instance of map({key}, item())", XPathVersion.V40))
            .Contains($"(TypedMapTest({node}", StringComparison.Ordinal);

    [Test]
    [Arguments("$x instance of map((xs:integer | xs:string), xs:string)", XPathVersion.V31)]
    [Arguments("$x instance of map((xs:integer | xs:string), xs:string)", XPathVersion.V30)]
    [Arguments("$x instance of map((xs:integer | xs:string))", XPathVersion.V40)]
    [Arguments("$x instance of map((xs:integer | xs:string, xs:string)", XPathVersion.V40)]
    [Arguments("$x instance of map((xs:integer | xs:string) xs:string)", XPathVersion.V40)]
    public async Task Parse_InvalidMapKeyType_FailsWithXPST0003(string text, XPathVersion version)
    {
        var diagnostic = Diagnose(text, version);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$x instance of (xs:string)", "ParenthesizedItemType(AtomicType(xs:string))")]
    [Arguments("$x instance of ((xs:string))", "ParenthesizedItemType(ParenthesizedItemType(AtomicType(xs:string)))")]
    public async Task Parse_ParenthesizedItemTypeWithOneAlternative_IsUnchanged(string text, string item) =>
        await Assert
            .That(Tree(text, XPathVersion.V40))
            .IsEqualTo("InstanceOfExpression(VariableReference(x) " + One + "(" + item + "))");

    [Test]
    [Arguments("$x instance of enum('a')", new[] { "a" })]
    [Arguments("$x instance of enum(\"a\", \"b\", \"c\")", new[] { "a", "b", "c" })]
    [Arguments("$x instance of enum('a','b')", new[] { "a", "b" })]
    [Arguments("$x instance of enum('')", new[] { "" })]
    [Arguments("$x instance of enum('it''s', \"say \"\"hi\"\"\")", new[] { "it's", "say \"hi\"" })]
    [Arguments("$x instance of enum('a b', 'a&b')", new[] { "a b", "a&b" })]
    [Arguments("$x treat as enum('a', 'b')", new[] { "a", "b" })]
    public async Task Parse_EnumerationType_KeepsTheValuesInTheOrderWritten(string text, string[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var parsed = XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var expression, out _);

        await Assert.That(parsed).IsTrue();
        var type = expression switch
        {
            InstanceOfExpression instance => instance.Type,
            TreatExpression treat => treat.Type,
            _ => throw new InvalidOperationException(),
        };
        var enumeration = (EnumerationType)type.ItemType!;
        await Assert.That(enumeration.Values.Count).IsEqualTo(values.Length);
        for (var i = 0; i < values.Length; i++)
        {
            await Assert.That(enumeration.Values[i]).IsEqualTo(values[i]);
        }
    }

    [Test]
    [Arguments(
        "$x instance of enum('a')?",
        "InstanceOfExpression(VariableReference(x) SequenceType<Occurrence=ZeroOrOne>(EnumerationType))"
    )]
    [Arguments(
        "$x instance of enum('a', 'b')*",
        "InstanceOfExpression(VariableReference(x) SequenceType<Occurrence=ZeroOrMore>(EnumerationType))"
    )]
    [Arguments(
        "$x instance of (xs:integer | enum('a', 'b'))",
        "InstanceOfExpression(VariableReference(x) " + One + "(ChoiceItemType(AtomicType(xs:integer) EnumerationType)))"
    )]
    [Arguments(
        "$x instance of (xs:NCName | enum(''))",
        "InstanceOfExpression(VariableReference(x) " + One + "(ChoiceItemType(AtomicType(xs:NCName) EnumerationType)))"
    )]
    public async Task Parse_EnumerationType_BuildsTheEnumerationNode(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$x instance of (xs:string | xs:integer)")]
    [Arguments("$x instance of (xs:string | xs:integer)*")]
    [Arguments("$x treat as (map(*) | array(*))")]
    [Arguments("$x instance of enum('a')")]
    [Arguments("$x instance of enum('a', 'b')?")]
    [Arguments("$x treat as enum('a')")]
    [Arguments("$x instance of map(xs:string, enum('a'))")]
    [Arguments("$x instance of map(xs:string, (xs:string | xs:integer))")]
    public async Task Parse_ChoiceAndEnumerationTypes_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$x instance of (xs:string | xs:integer)", XPathVersion.V30)]
    [Arguments("$x instance of enum('a')", XPathVersion.V30)]
    [Arguments("$x instance of (xs:string | xs:integer)", XPathVersion.V20)]
    [Arguments("$x instance of enum('a')", XPathVersion.V20)]
    public async Task Parse_ChoiceAndEnumerationTypes_InOlderVersions_FailWithXPST0003(
        string text,
        XPathVersion version
    )
    {
        var diagnostic = Diagnose(text, version);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$x instance of (xs:string | xs:integer")]
    [Arguments("$x instance of (xs:string |)")]
    [Arguments("$x instance of (| xs:integer)")]
    [Arguments("$x instance of (xs:string || xs:integer)")]
    [Arguments("$x instance of (xs:string | | xs:integer)")]
    [Arguments("$x instance of (xs:string xs:integer)")]
    [Arguments("$x instance of (xs:string , xs:integer)")]
    [Arguments("$x instance of (xs:string | 1)")]
    [Arguments("$x instance of ()")]
    [Arguments("$x instance of enum()")]
    [Arguments("$x instance of enum(a)")]
    [Arguments("$x instance of enum(1)")]
    [Arguments("$x instance of enum('a',)")]
    [Arguments("$x instance of enum('a' 'b')")]
    [Arguments("$x instance of enum('a' | 'b')")]
    [Arguments("$x instance of enum('a'")]
    [Arguments("$x instance of enum(*)")]
    public async Task Parse_MalformedChoiceOrEnumerationType_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("enum")]
    [Arguments("enum/a")]
    [Arguments("a/enum")]
    [Arguments("enum[1]")]
    [Arguments("enum('a')")]
    [Arguments("(1 | 2)")]
    [Arguments("(a | b)")]
    [Arguments("$x union (a | b)")]
    public async Task Parse_OutsideATypePosition_IsUnchangedInVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));
}
