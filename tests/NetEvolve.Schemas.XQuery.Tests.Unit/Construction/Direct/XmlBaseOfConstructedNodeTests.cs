namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>The base URI of a constructed element that carries an <c>xml:base</c> attribute (Functions and Operators 1.0, 14.5).</summary>
public class XmlBaseOfConstructedNodeTests
{
    // A value that is a valid URI but not a valid HTTP URL: the result is the value unchanged, or the empty sequence (QT3 K2-BaseURIFunc-29).
    [Test]
    [Arguments("http:\\\\example.test\\\\examples")]
    [Arguments("http://example.test/ok/")]
    public async Task BaseUri_OfUnusualXmlBase_IsTheValueUnchangedOrEmpty(string value)
    {
        var query = $"let $i := fn:base-uri(<e xml:base=\"{value}\">x</e>) return $i eq \"{value}\" or empty($i)";
        var compiled = XQueryCompiler.TryCompile(
            query,
            XPathStaticContext.Default.ToBuilder().WithBaseUri(new Uri("file:///suite/fn/base-uri.xml")).Build()
        );
        await Assert.That(compiled.Success).IsTrue();

        using var evaluation = new XPathEvaluationContext();
        var result = compiled.Program!.Evaluate(evaluation);

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result[0].TryGetBoolean(out var answer) && answer).IsTrue();
    }
}
