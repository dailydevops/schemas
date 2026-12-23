namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>Record types of XPath 4.0: the simple record type <c>record(a as T, b)</c> and the abstract <c>record(*)</c>.</summary>
public class XPath40RecordTypeParserTests
{
    private const string Xs = "AtomicType(xs:string)";
    private const string One = "SequenceType<Occurrence=ExactlyOne>";

    [Test]
    [Arguments("$x instance of record(*)", "InstanceOfExpression(VariableReference(x) " + One + "(AnyRecordTest))")]
    [Arguments("$x instance of record()", "InstanceOfExpression(VariableReference(x) " + One + "(TypedRecordTest))")]
    [Arguments(
        "$x instance of record(a)",
        "InstanceOfExpression(VariableReference(x) " + One + "(TypedRecordTest(RecordFieldDeclaration<Name=a>)))"
    )]
    [Arguments(
        "$x instance of record(a as xs:string)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedRecordTest(RecordFieldDeclaration<Name=a>("
            + One
            + "("
            + Xs
            + ")))))"
    )]
    [Arguments(
        "$x instance of record(a as xs:string, b, 'c d' as xs:string*)",
        "InstanceOfExpression(VariableReference(x) "
            + One
            + "(TypedRecordTest("
            + "RecordFieldDeclaration<Name=a>("
            + One
            + "("
            + Xs
            + ")) "
            + "RecordFieldDeclaration<Name=b> "
            + "RecordFieldDeclaration<Name=c d>(SequenceType<Occurrence=ZeroOrMore>("
            + Xs
            + ")))))"
    )]
    [Arguments(
        "$x instance of record(a as record(b))?",
        "InstanceOfExpression(VariableReference(x) SequenceType<Occurrence=ZeroOrOne>"
            + "(TypedRecordTest(RecordFieldDeclaration<Name=a>("
            + One
            + "(TypedRecordTest(RecordFieldDeclaration<Name=b>))))))"
    )]
    [Arguments(
        "$x treat as record(a)",
        "TreatExpression(VariableReference(x) " + One + "(TypedRecordTest(RecordFieldDeclaration<Name=a>)))"
    )]
    public async Task Parse_RecordType_BuildsTheTypeNodes(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$x instance of record(*)")]
    [Arguments("$x instance of record()")]
    [Arguments("$x instance of record(a)")]
    [Arguments("$x instance of record(a as xs:string)")]
    [Arguments("$x treat as record(a)")]
    [Arguments("$x instance of map(xs:string, record(a))")]
    public async Task Parse_RecordType_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("$x instance of record(a, a)")]
    [Arguments("$x instance of record(a, 'a' as xs:string)")]
    public async Task Parse_RecordTypeWithDuplicateFields_FailsWithXPST0021(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0021);
    }

    [Test]
    [Arguments("$x instance of record(a,)")]
    [Arguments("$x instance of record(a as)")]
    [Arguments("$x instance of record(a, *)")]
    [Arguments("$x instance of record(1)")]
    [Arguments("$x instance of record(a b)")]
    [Arguments("$x instance of record(a?)")]
    [Arguments("$x instance of record(*, a)")]
    [Arguments("$x instance of record(a")]
    public async Task Parse_MalformedRecordType_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("record")]
    [Arguments("record/a")]
    [Arguments("a/record")]
    [Arguments("record[1]")]
    public async Task Parse_RecordAsAName_IsStillANameTestInVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(Tree(text, XPathVersion.V31));

    [Test]
    public async Task Parse_RecordCallOutsideATypePosition_IsStillAFunctionCall() =>
        await Assert.That(Tree("record(1)", XPathVersion.V40)).IsEqualTo(Tree("record(1)", XPathVersion.V31));
}
