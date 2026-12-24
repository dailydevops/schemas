namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Setters;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces.PrologQt3Check;

/// <summary>
/// Cases of the W3C QT3 sets of the prolog setters (<c>prod-BaseURIDecl</c>, <c>prod-BoundarySpaceDecl</c>, <c>prod-ConstructionDecl</c>,
/// <c>prod-CopyNamespacesDecl</c>, <c>prod-DefaultCollationDecl</c>, <c>prod-EmptyOrderDecl</c>, <c>prod-OrderingModeDecl</c>, and
/// <c>prod-OptionDecl</c>) of the pinned catalog that need only a main module body and the prolog. A case with several accepted results is
/// left out. The expected result is the string value (<c>=</c>) or the error code (<c>!</c>) of the catalog.
/// </summary>
public class SetterDeclarationQt3Tests
{
    [Test]
    // prod-BaseURIDecl
    [Arguments(
        "base-URI-1",
        "declare base-uri \"http://example.org\"; declare base-uri \"http://example.org\"; \"aaa\"",
        "!XQST0032"
    )]
    [Arguments("base-URI-4", "declare base-uri \"http://www.example.com/abc&amp;\"; \"aaa\"", "=aaa")]
    [Arguments("base-URI-6", "declare base-uri \"http://www.example.com/abc&apos;\"; \"aaa\"", "=aaa")]
    [Arguments(
        "base-URI-7",
        "declare base-uri \"http://www.example.com/\"; fn:string(fn:resolve-uri(\"examples\"))",
        "=http://www.example.com/examples"
    )]
    [Arguments(
        "base-URI-9",
        "declare base-uri \"http://example.org\"; fn:string(fn:static-base-uri())",
        "=http://example.org"
    )]
    [Arguments(
        "base-URI-11",
        "declare base-uri \"http://www.example.com/abc123\"; fn:string(fn:static-base-uri())",
        "=http://www.example.com/abc123"
    )]
    [Arguments(
        "base-URI-13",
        "declare base-uri 'http://www.example.com/abc'''; fn:string(fn:static-base-uri())",
        "=http://www.example.com/abc'"
    )]
    [Arguments("base-URI-15", "declare base-uri \"http://A\"; fn:string(fn:static-base-uri())", "=http://A")]
    [Arguments(
        "base-URI-21",
        "declare base-uri \"http://www.BASE-URI.com\"; fn:string(fn:static-base-uri())",
        "=http://www.BASE-URI.com"
    )]
    [Arguments(
        "base-URI-22",
        "declare base-uri \" http://www.example.org/examples\"; fn:string(fn:static-base-uri())",
        "=http://www.example.org/examples"
    )]
    [Arguments(
        "base-URI-23",
        "declare base-uri \"http://www.example.org/examples \"; fn:string(fn:static-base-uri())",
        "=http://www.example.org/examples"
    )]
    [Arguments(
        "base-uri-25",
        "declare base-uri \"http://www.example.org/%20%20examples\"; fn:string(fn:static-base-uri())",
        "=http://www.example.org/%20%20examples"
    )]
    [Arguments(
        "K-BaseURIProlog-1",
        "declare(::)base-uri(::)\"http://example.com/declareBaseURITest\"; static-base-uri() eq 'http://example.com/declareBaseURITest'",
        "=true"
    )]
    [Arguments(
        "K-BaseURIProlog-2",
        "declare(::)base-uri(::)\"http://example.com/declareBaseURITest\"; declare(::)base-uri(::)\"http://example.com/declareBaseURITest2\"; 1 eq 1",
        "!XQST0032"
    )]
    [Arguments(
        "K-BaseURIProlog-3",
        "declare(::)base-uri(::)\"http://example.com/declareBaseURITest\"(::); declare(::)base-uri(::)\"http://example.com/declareBaseURITest\"(::); 1 eq 1",
        "!XQST0032"
    )]
    // prod-BoundarySpaceDecl
    [Arguments(
        "boundaryspacedeclerr-1",
        "declare boundary-space preserve; declare boundary-space strip; \"abc\"",
        "!XQST0068"
    )]
    [Arguments("K-BoundarySpaceProlog-1", "(::)declare(::)boundary-space(::)strip(::); 1 eq 1", "=true")]
    [Arguments(
        "K-BoundarySpaceProlog-3",
        "(::)declare(::)boundary-space(::)strip(::); (::)declare(::)boundary-space(::)preserve(::); 1 eq 1",
        "!XQST0068"
    )]
    // prod-ConstructionDecl
    [Arguments("constprolog-1", "declare construction strip; declare construction strip; \"abc\"", "!XQST0067")]
    [Arguments("K-ConstructionProlog-1", "(::)declare(::)construction(::)preserve(::);(::)1(::)eq(::)1(::)", "=true")]
    [Arguments("K-ConstructionProlog-3", "declare(::)construction(::)strip;(::)1(::)eq(::)1", "=true")]
    [Arguments(
        "K-ConstructionProlog-4",
        "declare(::)construction(::)strip; declare(::)construction(::)strip;1(::)eq(::)1",
        "!XQST0067"
    )]
    // prod-CopyNamespacesDecl
    [Arguments(
        "copynamespace-1",
        "declare copy-namespaces preserve, no-inherit; declare copy-namespaces no-preserve, no-inherit; declare variable $input-context1 external; \"aaa\"",
        "!XQST0055"
    )]
    [Arguments(
        "K-CopyNamespacesProlog-1",
        "declare copy-namespaces preserve, no-inherit; declare copy-namespaces no-preserve, no-inherit; 1 eq 1",
        "!XQST0055"
    )]
    [Arguments("K-CopyNamespacesProlog-2", "declare copy-namespaces no-preserve, no-inherit; 1 eq 1", "=true")]
    [Arguments("K-CopyNamespacesProlog-3", "declare copy-namespaces preserve, inherit; 1 eq 1", "=true")]
    // prod-DefaultCollationDecl
    [Arguments(
        "defaultcolldecl-1",
        "declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; declare variable $input-context1 external; \"aaa\"",
        "!XQST0038"
    )]
    [Arguments(
        "defaultcolldecl-2",
        "declare default collation \"http://nonexistentcollition.org/ifsupportedwoooayouarethebestQueryimplementation/makeitharder\"; declare variable $input-context1 external; \"aaa\"",
        "!XQST0038"
    )]
    [Arguments(
        "K-CollationProlog-1",
        "declare base-uri \"http://www.w3.org/2005/xpath-functions/\"; declare default collation \"collation/codepoint\"; default-collation() eq \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"",
        "=true"
    )]
    [Arguments(
        "K-CollationProlog-2",
        "declare base-uri \"http://example.com/\"; declare default collation \"collation/codepoint/DOESNOTEXIT/Testing\"; 1",
        "!XQST0038"
    )]
    [Arguments(
        "K-CollationProlog-3",
        "declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; default-collation() eq \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"",
        "=true"
    )]
    [Arguments(
        "K-CollationProlog-5",
        "declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint2\"; default-collation() eq \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"",
        "!XQST0038"
    )]
    // prod-EmptyOrderDecl
    [Arguments(
        "emptyorderdecl-1",
        "declare default order empty least; declare default order empty greatest; \"aaa\"",
        "!XQST0069"
    )]
    [Arguments(
        "emptyorderdecl-8",
        "declare default order empty greatest; for $i in (1,4,0 div 0E0,7) return $i",
        "=1 4 NaN 7"
    )]
    [Arguments(
        "emptyorderdecl-9",
        "declare default order empty least; for $i in (1,4,0 div 0E0,7) return $i",
        "=1 4 NaN 7"
    )]
    [Arguments("K-EmptyOrderProlog-1", "declare(::)default order empty(::)greatest; 1 eq 1", "=true")]
    [Arguments("K-EmptyOrderProlog-2", "declare(::)default order empty(::)least; 1 eq 1", "=true")]
    [Arguments(
        "K-EmptyOrderProlog-3",
        "declare(::)default order empty(::)greatest; declare(::)default order empty(::)least; 1 eq 1",
        "!XQST0069"
    )]
    // prod-OrderingModeDecl
    [Arguments("orderDecl-1", "declare ordering unordered; declare ordering ordered; \"aa\"", "!XQST0065")]
    [Arguments("K-DefaultOrderingProlog-1", "declare(::)ordering ordered; 1 eq 1", "=true")]
    [Arguments("K-DefaultOrderingProlog-2", "declare(::)ordering unordered; 1 eq 1", "=true")]
    [Arguments(
        "K-DefaultOrderingProlog-3",
        "declare(::)ordering unordered; declare(::)ordering ordered; 1 eq 1",
        "!XQST0065"
    )]
    // prod-OptionDecl
    [Arguments(
        "optiondeclprolog-1",
        "declare namespace exq = \"http://example.org/XQueryImplementation\"; declare option exq:java-class \"math = java.lang.Math\"; \"aaa\"",
        "=aaa"
    )]
    [Arguments("optiondeclprolog-2", "declare option exq:java-class \"math = java.lang.Math\"; \"aaa\"", "!XPST0081")]
    [Arguments("K-OptionDeclarationProlog-1", "declare option myopt \"option value\"; 1", "!XPST0081")]
    [Arguments(
        "K-OptionDeclarationProlog-2",
        "declare(::)option(::)local:opt(::)\"option value\"(::); declare(::)option(::)local:opt(::)\"option value\"(::); 1 eq 1",
        "=true"
    )]
    [Arguments("K-OptionDeclarationProlog-3", "declare(::)option(::)local:opt\"option value\"; 1 eq 1", "=true")]
    [Arguments("K-OptionDeclarationProlog-4", "declare(::)option(::)local:opt'option value'; 1 eq 1", "=true")]
    [Arguments(
        "K-OptionDeclarationProlog-5",
        "declare option prefixnotdeclared:opt 'option value'; 1 eq 1",
        "!XPST0081"
    )]
    public async Task Case_FromQt3_GivesTheExpectedResult(string id, string query, string expected) =>
        await Assert.That(Actual(query)).IsEqualTo(Expected(expected)).Because(id);
}
