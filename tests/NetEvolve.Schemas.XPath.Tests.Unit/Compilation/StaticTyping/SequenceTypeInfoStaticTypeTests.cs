namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>The conversion of a bound sequence type to a static type.</summary>
public class SequenceTypeInfoStaticTypeTests
{
    [Test]
    [Arguments("xs:integer", "xs:integer")]
    [Arguments("xs:string?", "xs:string?")]
    [Arguments("xs:numeric", "(xs:decimal|xs:float|xs:double)")]
    [Arguments("xs:numeric*", "(xs:decimal|xs:float|xs:double)*")]
    [Arguments("empty-sequence()", "empty-sequence()")]
    [Arguments("item()+", "item()+")]
    [Arguments("node()*", "node()*")]
    [Arguments("element(a)", "element(*)")]
    [Arguments("attribute(*)", "attribute(*)")]
    [Arguments("document-node()", "document-node()")]
    [Arguments("processing-instruction()", "processing-instruction()")]
    [Arguments("text()", "text()")]
    [Arguments("comment()", "comment()")]
    [Arguments("namespace-node()", "namespace-node()")]
    [Arguments("function(*)", "function(*)")]
    [Arguments("function(xs:string) as xs:integer", "function(xs:string) as xs:integer")]
    [Arguments("map(*)", "map(*)")]
    [Arguments("map(xs:string, xs:integer)", "map(xs:string, xs:integer)")]
    [Arguments("array(*)", "array(*)")]
    [Arguments("array(xs:integer*)", "array(xs:integer*)")]
    public async Task ToStaticType_BoundSequenceType_GivesTheMatchingStaticType(string text, string expected) =>
        await Assert.That(DeclaredResultTypes.Bind(text).ToStaticType().ToString()).IsEqualTo(expected);
}
