namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Annotations.AnnotationFixture;

/// <summary>Annotations on function and variable declarations and on inline functions (XQuery 3.0, section 4.15 and 4.16) with synthetic queries.</summary>
public class AnnotationTests
{
    private const string Eg = "declare namespace eg = \"http://example.com\"; ";

    [Test]
    [Arguments(Eg + "declare %eg:sequential function local:f() { 'bar' }; local:f()", "bar")]
    [Arguments(Eg + "declare %eg:sequential variable $v := 'bar'; $v", "bar")]
    [Arguments(Eg + "%eg:sequential function () { 'bar' } ()", "bar")]
    [Arguments(Eg + "declare %eg:i(1234) %eg:d(12.34) %eg:e(12e34) %eg:s('a', 1) variable $v := 0; $v", "0")]
    [Arguments(Eg + "declare %eg:one%eg:two (: c :) %eg:three(1) function local:f($a) { $a }; local:f(0)", "0")]
    [Arguments("declare %Q{http://example.com}bar variable $v := 0; $v", "0")]
    [Arguments("declare % Q{http://example.com}bar function local:f() { 0 }; local:f()", "0")]
    [Arguments("declare %local:x variable $v := 'bar'; $v", "bar")]
    [Arguments(Eg + "% Q{http://example.com}sequential('abc', 3) function () { 'bar' } ()", "bar")]
    [Arguments(Eg + "%eg:a('abc', 3) %eg:memo function () { 'bar' } ()", "bar")]
    [Arguments(Eg + "declare %eg:t('true') %eg:t('false') function local:f() { 'bar' }; local:f()", "bar")]
    [Arguments(Eg + "declare %eg:t('true') %eg:t('false') variable $v := 'bar'; $v", "bar")]
    [Arguments("declare %public function local:f() { 1 }; local:f()", "1")]
    [Arguments("declare %private function local:f() { 1 }; local:f()", "1")]
    [Arguments("declare %public variable $v := 1; $v", "1")]
    [Arguments("declare %private variable $v := 1; $v", "1")]
    [Arguments("declare %Q{http://www.w3.org/2012/xquery}private variable $v := 1; $v", "1")]
    [Arguments(
        "declare namespace o = \"http://www.w3.org/2012/xquery\"; declare %o:public function local:f() { 1 }; local:f()",
        "1"
    )]
    [Arguments(
        "declare default function namespace \"http://example.com\"; declare %private function lt() as item()* { () }; ()",
        ""
    )]
    public async Task Annotation_OfAnotherNamespaceOrPublicPrivate_IsAcceptedAndIgnored(string query, string value) =>
        await Assert.That(Run30(query)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare %xml:x function local:f() { 1 }; 1")]
    [Arguments("declare %Q{http://www.w3.org/XML/1998/namespace}x variable $v := 1; 1")]
    [Arguments("declare %xs:x function local:f() { 1 }; 1")]
    [Arguments("declare %Q{http://www.w3.org/2001/XMLSchema}x variable $v := 1; 1")]
    [Arguments("declare %xsi:x function local:f() { 1 }; 1")]
    [Arguments("declare %Q{http://www.w3.org/2001/XMLSchema-instance}x variable $v := 1; 1")]
    [Arguments("declare %fn:x function local:f() { 1 }; 1")]
    [Arguments("declare %Q{http://www.w3.org/2005/xpath-functions}x variable $v := 1; 1")]
    [Arguments(
        "declare namespace m = \"http://www.w3.org/2005/xpath-functions/math\"; declare %m:x function local:f() { 1 }; 1"
    )]
    [Arguments("declare %Q{http://www.w3.org/2005/xpath-functions/math}x variable $v := 1; 1")]
    [Arguments("declare namespace o = \"http://www.w3.org/2012/xquery\"; declare %o:x function local:f() { 1 }; 1")]
    [Arguments("declare %Q{http://www.w3.org/2012/xquery}x variable $v := 1; 1")]
    [Arguments("declare %x variable $v := 1; 1")]
    [Arguments("declare default function namespace \"http://example.com\"; declare %x variable $v := 1; 1")]
    [Arguments("%x function () { 1 } ()")]
    [Arguments("() instance of %xml:x function(*)")]
    [Arguments("() instance of %Q{http://www.w3.org/2001/XMLSchema}x function(*)")]
    [Arguments("() instance of %xs:x function(*)")]
    [Arguments("() instance of %xsi:x function(*)")]
    [Arguments("() instance of %fn:x function(*)")]
    [Arguments(
        "declare namespace m = \"http://www.w3.org/2005/xpath-functions/math\"; () instance of %m:x function(*)"
    )]
    [Arguments("declare namespace o = \"http://www.w3.org/2012/xquery\"; () instance of %o:x function(*)")]
    [Arguments("() instance of %private:x function(*)", "XPST0081")]
    public async Task Annotation_InAReservedNamespace_IsXQST0045(string query, string code = "XQST0045") =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("declare %nope:x function local:f() { 1 }; 1")]
    [Arguments("declare %nope:x variable $v := 1; 1")]
    [Arguments("%nope:x function () { 1 } ()")]
    public async Task Annotation_WithAnUnboundPrefix_IsXPST0081(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0081");

    [Test]
    [Arguments("declare %public %private function local:f() { 1 }; 1")]
    [Arguments("declare %private %public function local:f() { 1 }; 1")]
    [Arguments("declare %public %public function local:f() { 1 }; 1")]
    [Arguments("declare %private %private function local:f() { 1 }; 1")]
    [Arguments("declare %private %Q{http://www.w3.org/2012/xquery}private function local:f() { 1 }; 1")]
    public async Task FunctionDeclaration_WithMoreThanOneVisibility_IsXQST0106(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0106");

    [Test]
    [Arguments("declare %public %private variable $v := 1; 1")]
    [Arguments("declare %private %public variable $v := 1; 1")]
    [Arguments("declare %public %public variable $v := 1; 1")]
    [Arguments("declare %private %private variable $v := 1; 1")]
    public async Task VariableDeclaration_WithMoreThanOneVisibility_IsXQST0116(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0116");

    [Test]
    [Arguments("%public function () { 1 } ()")]
    [Arguments("%private function () { 1 } ()")]
    [Arguments("%Q{http://www.w3.org/2012/xquery}public function () { 1 } ()")]
    [Arguments("declare function local:f() { %private function () { 1 } () }; 1")]
    [Arguments("declare variable $v := %public function () { 1 }; 1")]
    public async Task InlineFunction_WithAVisibility_IsXQST0125(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XQST0125");

    [Test]
    [Arguments(Eg + "() instance of %eg:x function(*)")]
    [Arguments(Eg + "() instance of %eg:x('foo') function(*)")]
    [Arguments(Eg + "() instance of %eg:x(1234) function(*)")]
    [Arguments(Eg + "() instance of %eg:x(12.34) function(*)")]
    [Arguments(Eg + "() instance of %eg:x(12e34) function(*)")]
    [Arguments(Eg + "() instance of %eg:x('abc', 12e34, 567) function(*)")]
    [Arguments("() instance of %Q{http://example.com}x function(*)")]
    [Arguments(Eg + "() instance of %eg:x %eg:y%eg:z %eg:w(1) function(*)")]
    [Arguments(Eg + "() instance of %eg:x function(xs:integer) as xs:string")]
    [Arguments(Eg + "() instance of %eg:x(1) %eg:x(2) function(xs:integer) as xs:string")]
    [Arguments("() instance of %public %private function(*)")]
    [Arguments("() instance of %public function(*)")]
    public async Task FunctionTest_WithAnnotationAssertions_IsParsedAndAccepted(string query) =>
        await Assert.That(Run30(query)).IsEqualTo(("false", string.Empty));

    [Test]
    [Arguments("declare function local:f($p as %xs:x function(*)) { 1 }; 1")]
    [Arguments("declare function local:f() as %xs:x function(*) { () }; 1")]
    [Arguments("declare variable $v as %xs:x function(*)? := (); 1")]
    [Arguments("1 treat as %xs:x function(*)?")]
    [Arguments("typeswitch (1) case %xs:x function(*) return 1 default return 2")]
    [Arguments("1 castable as %xs:x function(*)", "XPST0003")]
    public async Task FunctionTest_InAnyTypePosition_IsCheckedStatically(string query, string code = "XQST0045") =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("%eg:x(1+2) function () { 0 } ()")]
    [Arguments("%eg:x(true()) function () { 0 } ()")]
    [Arguments("%eg:x(-1) function () { 0 } ()")]
    [Arguments("%eg:x() function () { 0 } ()")]
    [Arguments("%eg:x(1,) function () { 0 } ()")]
    [Arguments("declare %eg:x(1+2) function local:f() { 0 }; 1")]
    [Arguments("declare %eg:x(1+2) variable $v := 0; 1")]
    [Arguments("declare % function local:f() { 0 }; 1")]
    [Arguments("declare %eg:x declare function local:f() { 0 }; 1")]
    [Arguments("declare %eg:x namespace n = 'urn:n'; 1")]
    [Arguments("%eg:x 1")]
    [Arguments("%eg:x for $i in 1 return 1")]
    [Arguments("() instance of %eg:x item()")]
    public async Task Annotation_WithoutTheGrammar_IsXPST0003(string query) =>
        await Assert.That(Run30(Eg + query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("declare %public function local:f() { 1 }; 1")]
    [Arguments("declare %private variable $v := 1; 1")]
    [Arguments("%eg:x function () { 1 } ()")]
    [Arguments("() instance of %eg:x function(*)")]
    public async Task Annotation_UnderVersion10_IsXPST0003(string query) =>
        await Assert.That(Run(Eg + query).Code).IsEqualTo("XPST0003");
}
