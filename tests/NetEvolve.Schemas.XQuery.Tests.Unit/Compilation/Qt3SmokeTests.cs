namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// A smoke selection of the W3C QT3 sets for the version declaration (<c>prod-VersionDecl</c>) and for string literals (the pinned catalog has
/// no <c>prod-StringLiteral</c>; the literal cases live in <c>prod-Literal</c>), run through the XQuery entry. It lists the cases of the
/// selection that need only a main module body and the version declaration, with an XQuery 1.0 processor: the expected result is the string
/// value (<c>=</c>) or the error code (<c>!</c>). The full run with baselines is work package #2791.
/// </summary>
public class Qt3SmokeTests
{
    // prod-VersionDecl
    [Test]
    [Arguments(
        "prod-VersionDecl",
        "version_declaration-009",
        "declare boundary-space preserve; xquery version \"1.0\"; 1,2",
        "!XPST0003"
    )]
    [Arguments("prod-VersionDecl", "version_declaration-020", "xquery version; 1", "!XPST0003")]
    [Arguments("prod-VersionDecl", "K2-VersionProlog-3", "xquery version \"1.0\" default; 1", "!XPST0003")]
    [Arguments(
        "prod-VersionDecl",
        "version_declaration-022-v1",
        "xquery encoding \"utf-8\" version \"1.0\"; 1",
        "!XPST0003"
    )]
    [Arguments("prod-VersionDecl", "version_declaration-023-v1", "xquery encoding \"utf-8\"; 1", "!XPST0003")]
    [Arguments(
        "prod-VersionDecl",
        "K-VersionProlog-1",
        "(:encoding \"UTF-8XX\":)xquery version \"1.0\" encoding \"UTF-8\"; 1 eq 1",
        "=true"
    )]
    [Arguments(
        "prod-VersionDecl",
        "version_declaration-001",
        "xquery version \"1.0\" (:encoding \"utf-8xx\":); 1,2",
        "=1 2"
    )]
    [Arguments("prod-VersionDecl", "version_declaration-007", "xquery version '-1.0'; 2 + 2", "!XQST0031")]
    [Arguments("prod-VersionDecl", "version_declaration-008", "xquery version \"abc\"; 1,2", "!XQST0031")]
    [Arguments("prod-VersionDecl", "version_declaration-021", "xquery version \"2.0\"; 1.2", "!XQST0031")]
    [Arguments(
        "prod-VersionDecl",
        "VersionDecl-v1-processor-and-v3-query",
        "xquery version \"3.0\"; <bib/>",
        "!XQST0031"
    )]
    [Arguments(
        "prod-VersionDecl",
        "version_declaration-010",
        "xquery version \"1.0\" encoding \"999-UTF-8-*\"; \"ABC\"",
        "!XQST0087"
    )]
    [Arguments("prod-VersionDecl", "K-VersionProlog-3", "xquery version \"1.0\" encoding \"UTF-8 \"; 1", "!XQST0087")]
    [Arguments(
        "prod-VersionDecl",
        "K-VersionProlog-4",
        "xquery version \"1.0\" encoding \"ISO-8859-1|\"; 1",
        "!XQST0087"
    )]
    [Arguments("prod-VersionDecl", "K-VersionProlog-2", "xquery version \"1.0\" ; 1 eq 1", "=true")]
    [Arguments("prod-VersionDecl", "prolog-version-4", "xquery version \"1.0\"; 1,2", "=1 2")]
    [Arguments("prod-VersionDecl", "prolog-version-1", "xquery version \"1.0\" encoding \"utf-8\"; 1,2", "=1 2")]
    [Arguments("prod-VersionDecl", "prolog-version-3", "xquery version \"1.0\" encoding \"US-ASCII\"; 1,2", "=1 2")]
    [Arguments(
        "prod-VersionDecl",
        "K2-VersionProlog-1",
        "'xquery version \"1.0\" encoding \"UTF-8|#%\";' eq 'xquery version \"1.0\" encoding \"UTF-8|#%\";'",
        "=true"
    )]
    [Arguments(
        "prod-VersionDecl",
        "K2-VersionProlog-2",
        "\"xquery version '1.0' encoding 'UTF-8|#%';\" eq \"xquery version '1.0' encoding 'UTF-8|#%';\"",
        "=true"
    )]
    [Arguments(
        "prod-VersionDecl",
        "K2-VersionProlog-3-v4",
        "xquery version '1&#x2e;0' encoding 'UTF-8'; true()",
        "=true"
    )]
    [Arguments("prod-VersionDecl", "K2-VersionProlog-4", "encoding :localName", "!XPST0003")]
    [Arguments("prod-VersionDecl", "K2-VersionProlog-5", "xquery gt xquery", "!XPDY0002")]
    [Arguments("prod-VersionDecl", "K2-VersionProlog-6", "xquery version '1.0' encoding 'UTF&#x2d;8'; true()", "=true")]
    // prod-Literal, the string literal cases
    [Arguments("prod-Literal", "Literals001", "\"test\"", "=test")]
    [Arguments("prod-Literal", "Literals002", "'test'", "=test")]
    [Arguments("prod-Literal", "Literals006", "\"test", "!XPST0003")]
    [Arguments("prod-Literal", "Literals007", "'test", "!XPST0003")]
    [Arguments("prod-Literal", "Literals008", "'test\"", "!XPST0003")]
    [Arguments("prod-Literal", "Literals009", "\"test'", "!XPST0003")]
    [Arguments("prod-Literal", "Literals056", "\"&amp;\"", "=&")]
    [Arguments("prod-Literal", "Literals057", "\"&quot;\"", "=\"")]
    [Arguments("prod-Literal", "Literals058", "\"&apos;\"", "='")]
    [Arguments("prod-Literal", "Literals059", "\"&lt;\"", "=<")]
    [Arguments("prod-Literal", "Literals060", "\"&gt;\"", "=>")]
    [Arguments("prod-Literal", "Literals061", "\"&#8364;\"", "=\u20ac")]
    [Arguments("prod-Literal", "Literals062", "\"\"\"\"", "=\"")]
    [Arguments("prod-Literal", "Literals063", "''''", "='")]
    [Arguments(
        "prod-Literal",
        "Literals064",
        "\"He said, \"\"I don't like it.\"\"\"",
        "=He said, \"I don't like it.\""
    )]
    [Arguments("prod-Literal", "Literals065", "'He said, \"I don''t like it.\"'", "=He said, \"I don't like it.\"")]
    [Arguments("prod-Literal", "K-Literals-1", "'fo''o' eq 'fo''o'", "=true")]
    [Arguments("prod-Literal", "K-Literals-2", "'foo' eq \"foo\"", "=true")]
    [Arguments("prod-Literal", "K-Literals-3", "'f'oo'", "!XPST0003")]
    [Arguments("prod-Literal", "K-Literals-4", "\"\"\"\" eq '\"'", "=true")]
    [Arguments("prod-Literal", "K-Literals-5", "'''' eq \"'\"", "=true")]
    public async Task Case_RunsAsTheCatalogExpects(string set, string name, string query, string expected)
    {
        var (value, code) = Run(query);
        var actual = code.Length > 0 ? "!" + code : "=" + value;

        await Assert.That(actual).IsEqualTo(expected);
        await Assert.That(set + "/" + name).IsNotEmpty();
    }
}
