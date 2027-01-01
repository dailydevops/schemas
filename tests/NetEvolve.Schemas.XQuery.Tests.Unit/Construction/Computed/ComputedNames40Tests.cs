namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using System;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;

/// <summary>The XQuery 4.0 syntax of the names in computed constructors: a keyword name is a QName literal (<c>#name</c>), the old form stays below 4.0.</summary>
public class ComputedNames40Tests
{
    // The local name, namespace, and string value of a constructed element or attribute, or the target of a processing instruction.
    private static string Describe(string constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return constructor.StartsWith("processing-instruction", StringComparison.Ordinal)
            ? $"name({constructor})"
            : $"let $n := ({constructor}) return string-join((local-name($n), namespace-uri($n), string($n)), '|')";
    }

    [Test]
    [Arguments("element #div {1}", "div||1")]
    [Arguments("element #return {1}", "return||1")]
    [Arguments("element #for {}", "for||")]
    [Arguments("element #p:div {1}", "div|urn:p|1")]
    [Arguments("element #Q{urn:x}and {1}", "and|urn:x|1")]
    [Arguments("element #a {1}", "a||1")]
    [Arguments("attribute #if {1}", "if||1")]
    [Arguments("attribute #p:mod {1}", "mod|urn:p|1")]
    public async Task Element_OrAttribute_WithAQNameLiteral_UnderV40_IsConstructed(string query, string expected) =>
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    // A name that is no keyword may stay as it was written before.
    [Test]
    [Arguments("element a {1}", "a||1")]
    [Arguments("element p:a {1}", "a|urn:p|1")]
    [Arguments("element p:div {1}", "div|urn:p|1")]
    [Arguments("element ancestor {1}", "ancestor||1")]
    [Arguments("element if {1}", "if||1")]
    [Arguments("element text {1}", "text||1")]
    [Arguments("attribute in {1}", "in||1")]
    [Arguments("processing-instruction at {'x'}", "at")]
    [Arguments("attribute a {1}", "a||1")]
    [Arguments("element {'a'} {1}", "a||1")]
    public async Task Element_OrAttribute_WithAPlainName_UnderV40_IsConstructed(string query, string expected) =>
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("for $n in element return {()} return 1")]
    [Arguments("for $n in attribute return {()} return 1")]
    [Arguments("for $n in processing-instruction return {()} return 1")]
    [Arguments("element #1a {1}")]
    [Arguments("element #{1}")]
    [Arguments("processing-instruction #p:t {1}")]
    [Arguments("processing-instruction #Q{urn:x}t {1}")]
    public async Task Constructor_WithAReservedClauseWordOrABrokenLiteral_UnderV40_IsXPST0003(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40).Code).IsEqualTo("XPST0003");

    // A reserved word after the keyword reads as the operator that it is: the keyword is a name test, so the empty braces are a map.
    [Test]
    [Arguments("element div {}")]
    [Arguments("attribute mod {}")]
    [Arguments("processing-instruction idiv {}")]
    [Arguments("element and {}")]
    [Arguments("namespace mod {}")]
    public async Task Constructor_WithAReservedWord_UnderV40_IsReadAsAnOperator(string query)
    {
        var code = Eval(query, WithPrefixes(), XQueryVersion.V40).Code;
        await Assert.That(code is "XPDY0002" or "XPTY0004").IsTrue();
    }

    // The unreserved-name constraint of the pinned draft also lists `but` and `trace`: the bare word is no constructor name, so the keyword is a name
    // test that a second name follows, which is a syntax error.
    [Test]
    [Arguments("element trace {}")]
    [Arguments("element but {}")]
    [Arguments("element trace {1}")]
    [Arguments("attribute trace {1}")]
    [Arguments("attribute but {1}")]
    [Arguments("processing-instruction trace {'x'}")]
    public async Task Constructor_WithTheReservedWordButOrTrace_UnderV40_IsXPST0003(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("element #trace {1}", "trace||1")]
    [Arguments("element #but {1}", "but||1")]
    [Arguments("element p:trace {1}", "trace|urn:p|1")]
    [Arguments("element Q{urn:x}trace {1}", "trace|urn:x|1")]
    [Arguments("attribute #trace {1}", "trace||1")]
    public async Task Constructor_WithAMarkedOrQualifiedButOrTrace_UnderV40_IsConstructed(
        string query,
        string expected
    ) =>
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element trace {1}", "trace||1", XQueryVersion.V31)]
    [Arguments("element but {1}", "but||1", XQueryVersion.V31)]
    [Arguments("attribute trace {1}", "trace||1", XQueryVersion.V30)]
    public async Task Constructor_WithTheWordButOrTrace_BelowV40_StaysConstructed(
        string query,
        string expected,
        XQueryVersion version
    ) => await Assert.That(Eval(Describe(query), WithPrefixes(), version)).IsEqualTo((expected, string.Empty));

    // The namespace constructor is read by the XPath parser: a marked or a plain prefix is constructed, a reserved word is not.
    [Test]
    [Arguments("string(element e { namespace #div {'urn:x'} })")]
    [Arguments("string(element e { namespace #return {'urn:x'} })")]
    [Arguments("string(element e { namespace p {'urn:x'} })")]
    [Arguments("string(element e { namespace if {'urn:x'} })")]
    public async Task NamespaceConstructor_WithAMarkedOrPlainPrefix_UnderV40_IsConstructed(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40)).IsEqualTo((string.Empty, string.Empty));

    [Test]
    [Arguments("string(element e { namespace #div {'urn:x'} })")]
    public async Task NamespaceConstructor_WithAMarkedPrefix_BelowV40_IsXPST0003(string query) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V31).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task Constructor_WithAReservedWord_UnderV40_DividesTheStepByTheMap() =>
        await Assert
            .That(
                Eval(
                    "string(<_><attribute>10</attribute></_>/(attribute div {} ! (map:size(.) + 2)))",
                    WithPrefixes(),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(("5", string.Empty));

    [Test]
    [Arguments("processing-instruction #return {'x'}", "return")]
    [Arguments("processing-instruction #xml-stylesheet {'x'}", "xml-stylesheet")]
    [Arguments("processing-instruction t {'x'}", "t")]
    public async Task ProcessingInstruction_WithAMarkedTarget_UnderV40_IsConstructed(string query, string expected) =>
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    // Below 4.0 the old forms stay, and the hash is no part of a name.
    [Test]
    [Arguments("element return {1}", "return||1")]
    [Arguments("element div {1}", "div||1")]
    [Arguments("attribute if {1}", "if||1")]
    [Arguments("processing-instruction for {'x'}", "for")]
    public async Task Constructor_WithAKeywordName_BelowV40_IsStillConstructed(string query, string expected)
    {
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V10)).IsEqualTo((expected, string.Empty));
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V30)).IsEqualTo((expected, string.Empty));
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V31)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    [Arguments("element #return {1}")]
    [Arguments("attribute #if {1}")]
    [Arguments("processing-instruction #for {1}")]
    public async Task Constructor_WithAQNameLiteral_BelowV40_IsXPST0003(string query)
    {
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V10).Code).IsEqualTo("XPST0003");
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    // The name expression follows the coercion rules: an xs:anyURI is accepted from 4.0 on and is a type error before.
    [Test]
    [Arguments("element {xs:anyURI('a')} {1}", "a||1")]
    [Arguments("attribute {xs:anyURI('a')} {1}", "a||1")]
    [Arguments("processing-instruction {xs:anyURI('t')} {'x'}", "t")]
    [Arguments("element {xs:QName('a')} {1}", "a||1")]
    [Arguments("element {xs:untypedAtomic('a')} {1}", "a||1")]
    public async Task NameExpression_UnderV40_AcceptsAnAnyUri(string query, string expected) =>
        await Assert.That(Eval(Describe(query), WithPrefixes(), XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element {xs:anyURI('a')} {1}")]
    [Arguments("attribute {xs:anyURI('a')} {1}")]
    public async Task NameExpression_BelowV40_RejectsAnAnyUri(string query)
    {
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V10).Code).IsEqualTo("XPTY0004");
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V31).Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("element {1} {1}", "XPTY0004")]
    [Arguments("element {('a', 'b')} {1}", "XPTY0004")]
    [Arguments("element {'a b'} {1}", "XQDY0074")]
    [Arguments("element {xs:anyURI('a b')} {1}", "XQDY0074")]
    [Arguments("attribute {'1a'} {1}", "XQDY0074")]
    public async Task NameExpression_UnderV40_RejectsAWrongNameWithTheCodeOfTheDraft(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes(), XQueryVersion.V40).Code).IsEqualTo(code);
}
