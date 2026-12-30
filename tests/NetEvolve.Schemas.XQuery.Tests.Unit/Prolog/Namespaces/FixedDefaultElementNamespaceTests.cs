namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary><c>declare fixed default element namespace</c> (XQuery 4.0 draft, "Default Namespace Declaration").</summary>
public class FixedDefaultElementNamespaceTests
{
    private const string Fixed = "declare fixed default element namespace 'urn:a'; ";
    private const string Normal = "declare default element namespace 'urn:a'; ";

    // A name test inside a constructor that has an xmlns attribute.
    private const string NameTest = "let $d := <root><c/></root> return string(<r xmlns='urn:b'>{ count($d/c) }</r>)";

    private const string NestedNameTest =
        "let $d := <root><c/></root> return string(<r xmlns='urn:b'><s>{ count($d/c) }</s></r>)";

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    [Test]
    [Arguments(Fixed + NameTest, "1")]
    [Arguments(Normal + NameTest, "0")]
    [Arguments(Fixed + NestedNameTest, "1")]
    [Arguments(Normal + NestedNameTest, "0")]
    // The attribute still names the constructed elements.
    [Arguments(Fixed + "string(namespace-uri(<r xmlns='urn:b'/>))", "urn:b")]
    [Arguments(Fixed + "string(namespace-uri(<r xmlns='urn:b'><s/></r>/*:s))", "urn:b")]
    [Arguments(Fixed + "string(namespace-uri(<r xmlns='urn:b'><s>{<t/>}</s></r>/*:s/*:t))", "urn:b")]
    [Arguments(Fixed + "string(namespace-uri(<r xmlns=''/>))", "")]
    [Arguments(Fixed + "string(namespace-uri(<r/>))", "urn:a")]
    // A computed constructor takes the fixed default, and the one of the attribute otherwise.
    [Arguments(Fixed + "string(namespace-uri(<r xmlns='urn:b'>{ element k {} }</r>/*:k))", "urn:a")]
    [Arguments(Normal + "string(namespace-uri(<r xmlns='urn:b'>{ element k {} }</r>/*:k))", "urn:b")]
    // A function body keeps the setting.
    [Arguments(
        Fixed
            + "declare function local:f($d) { <r xmlns='urn:b'>{ count($d/c) }</r> }; string(local:f(<root><c/></root>))",
        "1"
    )]
    // The keyword has no effect on the default function namespace.
    [Arguments("declare fixed default function namespace 'http://www.w3.org/2005/xpath-functions'; true()", "true")]
    public async Task FixedDefault_IsNotChangedByAnXmlnsAttribute(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(Fixed + "1", XQueryVersion.V31, "XPST0003")]
    [Arguments("declare fixed namespace p = 'urn:a'; 1", XQueryVersion.V40, "XPST0003")]
    [Arguments(Fixed + Normal + "1", XQueryVersion.V40, "XQST0066")]
    public async Task Fixed_IsRejected(string query, XQueryVersion level, string code) =>
        await Assert.That(RunAt(query, level).Code).IsEqualTo(code);
}
