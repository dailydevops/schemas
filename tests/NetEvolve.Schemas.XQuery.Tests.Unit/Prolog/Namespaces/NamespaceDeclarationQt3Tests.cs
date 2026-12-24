namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces.PrologQt3Check;

/// <summary>
/// Cases of the W3C QT3 sets <c>prod-NamespaceDecl</c> and <c>prod-DefaultNamespaceDecl</c> of the pinned catalog that need only a main module
/// body and the prolog: no constructor, no function or variable declaration, no environment source. The expected result is the string value
/// (<c>=</c>) or the error code (<c>!</c>) of the catalog. The cases that expect an error code before the body is read (the body of those
/// holds a constructor or a function declaration that other work packages add) show that the prolog is checked first.
/// </summary>
public class NamespaceDeclarationQt3Tests
{
    [Test]
    // prod-NamespaceDecl
    [Arguments(
        "namespaceDecl-1",
        "declare namespace foo = \"http://www.example.com/examples\"; declare namespace foo = \"http://www.example.com/examples\"; a",
        "!XQST0033"
    )]
    [Arguments(
        "namespaceDecl-3",
        "declare namespace xml = \"http://www.w3.org/XML/1998/namespace\"; \"a\"",
        "!XQST0070"
    )]
    [Arguments(
        "namespaceDecl-4",
        "declare namespace foo = \"http://www.w3.org/XML/1998/namespace\"; \"a\"",
        "!XQST0070"
    )]
    [Arguments("namespaceDecl-5", "declare namespace xmlns = \"http://example.com/examples\"; \"a\"", "!XQST0070")]
    [Arguments(
        "K-NamespaceProlog-1",
        "(::)declare(::)namespace(::)ncname(::)=(::)'http://example.com/';(::)1(::)eq(::)1(::)",
        "=true"
    )]
    [Arguments(
        "K-NamespaceProlog-2",
        "(::)declare(::)namespace(::)ncname(::)=(::)\"http://example.com/\"(::);(::)1(::)eq(::)1(::)",
        "=true"
    )]
    [Arguments(
        "K2-NamespaceProlog-1",
        "declare namespace myPrefix = \"http://example.com/\"; declare namespace myPrefix = \"\"; 1",
        "!XQST0033"
    )]
    [Arguments(
        "K2-NamespaceProlog-2",
        "declare namespace myPrefix = \"\"; declare namespace myPrefix = \"http://example.com/\"; 1",
        "!XQST0033"
    )]
    [Arguments(
        "K2-NamespaceProlog-3",
        "declare namespace myPrefix = \"http://example.com/\"; declare namespace myPrefix = \"http://example.com/TheSecondOne\"; declare namespace myPrefix = \"\"; 1",
        "!XQST0033"
    )]
    [Arguments("K2-NamespaceProlog-4", "declare namespace xs = \"\"; xs:integer(1)", "!XPST0081")]
    [Arguments("K2-NamespaceProlog-5", "declare namespace thisPrefixIsNotBoundExampleCom = \"\"; true()", "=true")]
    [Arguments("K2-NamespaceProlog-6", "declare namespace xml = \"\"; 1", "!XQST0070")]
    [Arguments("K2-NamespaceProlog-7", "declare namespace xmlns = \"\"; 1", "!XQST0070")]
    [Arguments("K2-NamespaceProlog-9", "declare namespace xs = \"\"; xs:untypedAtomic(\"string\")", "!XPST0081")]
    [Arguments("K2-NamespaceProlog-10", "declare namespace local = \"\"; local:untypedAtomic(\"string\")", "!XPST0081")]
    [Arguments("K2-NamespaceProlog-11", "declare namespace fn = \"\"; fn:untypedAtomic(\"string\")", "!XPST0081")]
    [Arguments("K2-NamespaceProlog-12", "declare namespace xsi = \"\"; xsi:untypedAtomic(\"string\")", "!XPST0081")]
    [Arguments("K2-NamespaceProlog-15", "declare namespace xml = \"http://example.com/\"; 1", "!XQST0070")]
    // prod-DefaultNamespaceDecl
    [Arguments(
        "defaultnamespacedeclerr-1",
        "declare default element namespace \"http://example.org/names\"; declare default element namespace \"http://someexample.org/names\"; \"abc\"",
        "!XQST0066"
    )]
    [Arguments(
        "defaultnamespacedeclerr-2",
        "declare default function namespace \"http://example.org/names\"; declare default function namespace \"http://someexample.org/names\"; \"abc\"",
        "!XQST0066"
    )]
    [Arguments(
        "defaultnamespacedeclerr-3",
        "declare default element namespace \"http://www.w3.org/XML/1998/namespace\"; <a/>",
        "!XQST0070"
    )]
    [Arguments(
        "defaultnamespacedeclerr-4",
        "declare default function namespace \"http://www.w3.org/XML/1998/namespace\"; declare function go() {3}; go()",
        "!XQST0070"
    )]
    [Arguments(
        "defaultnamespacedeclerr-5",
        "declare default element namespace \"http://www.w3.org/2000/xmlns/\"; <a/>",
        "!XQST0070"
    )]
    [Arguments(
        "defaultnamespacedeclerr-6",
        "declare default function namespace \"http://www.w3.org/2000/xmlns/\"; declare function go() {3}; go()",
        "!XQST0070"
    )]
    [Arguments(
        "defaultnamespacedeclerr-7",
        "declare default element namespace \"http&#x3a;//www.w3.org/2000/xmlns/\"; <a/>",
        "!XQST0070"
    )]
    [Arguments(
        "defaultnamespacedeclerr-8",
        "declare default function namespace \"http&#x3a;//www.w3.org/2000/xmlns/\"; declare function go() {3}; go()",
        "!XQST0070"
    )]
    [Arguments(
        "K-DefaultNamespaceProlog-1",
        "declare(:..:)default(:..:)element(:..:)namespace(:..:)'http://example.com/'(:..:);(:..:)1(:..:)eq(:..:)1(:..:)",
        "=true"
    )]
    [Arguments(
        "K-DefaultNamespaceProlog-2",
        "declare(:..:)default(:..:)element(:..:)namespace(:..:)\"http://example.com/\"(:..:);(:..:)1(:..:)eq(:..:)1(:..:)",
        "=true"
    )]
    [Arguments(
        "K-DefaultNamespaceProlog-3",
        "declare(:..:)default(:..:)function(:..:)namespace(:..:)'http://example.com/'(:..:);(:..:)1(:..:)eq(:..:)1(:..:)",
        "=true"
    )]
    [Arguments(
        "K-DefaultNamespaceProlog-4",
        "declare(:..:)default(:..:)function(:..:)namespace(:..:)\"http://example.com/\"(:..:);(:..:)1(:..:)eq(:..:)1(:..:)",
        "=true"
    )]
    [Arguments(
        "K-DefaultNamespaceProlog-5",
        "declare(:..:)default(:..:)function(:..:)namespace(:..:)\"http://example.com/\"(:..:);(:..:)boolean(1)(:..:)",
        "!XPST0017"
    )]
    public async Task Case_FromQt3_GivesTheExpectedResult(string id, string query, string expected) =>
        await Assert.That(Actual(query)).IsEqualTo(Expected(expected)).Because(id);
}
