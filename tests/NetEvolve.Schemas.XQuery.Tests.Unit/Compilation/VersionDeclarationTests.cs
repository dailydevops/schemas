namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class VersionDeclarationTests
{
    [Test]
    [Arguments("xquery version \"1.0\"; 1 + 1", "2")]
    [Arguments("xquery version '1.0'; 1 + 1", "2")]
    [Arguments("xquery version \"1.0\" ; (1, 2)", "1 2")]
    [Arguments("xquery version \"1.0\" encoding \"utf-8\"; 1", "1")]
    [Arguments("xquery version \"1.0\" encoding \"ISO-8859-1\"; 1", "1")]
    [Arguments("xquery version \"1.0\" encoding \"US-ASCII\"; 1", "1")]
    [Arguments("xquery version \"1.0\" encoding \"a.b_c-9\"; 1", "1")]
    [Arguments("(: lead :) xquery version \"1.0\"; 1", "1")]
    [Arguments("xquery (: inner (: nested :) :) version \"1.0\" (: x :) ; 1", "1")]
    [Arguments("xquery version '1&#x2e;0' encoding 'UTF&#x2d;8'; true()", "true")]
    public async Task VersionDeclaration_Accepted_RunsTheBody(string query, string expected)
    {
        var (value, code) = Run(query);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xquery version \"3.0\"; 1")]
    [Arguments("xquery version \"3.1\"; 1")]
    [Arguments("xquery version \"2.0\"; 1")]
    [Arguments("xquery version \"abc\"; 1")]
    [Arguments("xquery version '-1.0'; 1")]
    [Arguments("xquery version \"\"; 1")]
    [Arguments("xquery version \"1.00\"; 1")]
    [Arguments("xquery version \"3.0\" encoding \"utf-8\"; 1")]
    public async Task VersionDeclaration_UnsupportedVersion_RaisesXQST0031(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0031");

    [Test]
    [Arguments("xquery version \"1.0\" encoding \"999-UTF-8-*\"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"UTF-8 \"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"ISO-8859-1|\"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"\"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"-utf\"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"utf 8\"; 1")]
    [Arguments("xquery version \"1.0\" encoding \"ünï\"; 1")]
    public async Task VersionDeclaration_MalformedEncodingName_RaisesXQST0087(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XQST0087");

    [Test]
    [Arguments("xquery encoding \"utf-8\"; 1")] // XQuery 1.0 has no declaration without a version (it is XQuery 3.0)
    [Arguments("xquery encoding \"utf-8\" version \"1.0\"; 1")]
    [Arguments("xquery version; 1")]
    [Arguments("xquery version \"1.0\" default; 1")]
    [Arguments("xquery version \"1.0\" encoding; 1")]
    [Arguments("xquery version \"1.0\" 1")]
    [Arguments("xquery version \"1.0\"")]
    [Arguments("xquery version 1.0; 1")]
    [Arguments("xquery version \"1.0\" encoding utf-8; 1")]
    [Arguments("xquery version \"1.0\"; xquery version \"1.0\"; 1")]
    [Arguments("declare boundary-space preserve; xquery version \"1.0\"; 1")]
    [Arguments("xquery version \"1.0\"; ")]
    [Arguments("xquery version \"1.0\"; (: only a comment :)")]
    [Arguments("xquery version \"1.0\" (: unterminated ; 1")]
    [Arguments("")]
    public async Task VersionDeclaration_SyntaxViolation_RaisesXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("xquery gt xquery", "XPDY0002")] // `xquery` alone is a name test, not a declaration
    [Arguments("encoding :localName", "XPST0003")]
    public async Task XqueryAsAName_IsNotADeclaration(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);

    [Test]
    public async Task TryCompile_VersionAndEncoding_AreKeptOnTheModule()
    {
        var module = XQueryCompiler.Compile("xquery version '1&#x2e;0' encoding 'UTF-8'; 1").Module;

        await Assert.That(module.VersionDeclaration).IsNotNull();
        await Assert.That(module.VersionDeclaration!.Version).IsEqualTo("1.0");
        await Assert.That(module.VersionDeclaration.Encoding).IsEqualTo("UTF-8");
    }

    [Test]
    public async Task TryCompile_VersionWithoutEncoding_HasNoEncoding()
    {
        var module = XQueryCompiler.Compile("xquery version \"1.0\"; 1").Module;

        await Assert.That(module.VersionDeclaration!.Encoding).IsNull();
    }

    [Test]
    public async Task Diagnostic_Xqst0031_PointsAtTheVersionLiteral()
    {
        const string query = "xquery version \"3.0\"; 1";

        var result = XQueryCompiler.TryCompile(query);

        await Assert.That(result.Diagnostic.Offset).IsEqualTo(query.IndexOf('"', StringComparison.Ordinal));
        await Assert.That(result.Diagnostic.Length).IsEqualTo(5);
    }
}
