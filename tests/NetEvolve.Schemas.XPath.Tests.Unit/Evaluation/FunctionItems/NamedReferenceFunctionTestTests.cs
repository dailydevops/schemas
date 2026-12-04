namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using static FunctionItemFixture;

/// <summary>
/// A function test against a named function reference (XPath 3.1, 2.5.5.7): the parameter types of the test are subtypes of the parameter
/// types of the function (contravariance) and the result type of the function is a subtype of the result type of the test (covariance).
/// The result types are those of the Functions and Operators signatures.
/// </summary>
public class NamedReferenceFunctionTestTests
{
    [Test]
    [Arguments("true#0 instance of function() as xs:boolean", "boolean:True")]
    [Arguments("false#0 instance of function() as xs:anyAtomicType", "boolean:True")]
    [Arguments("not#1 instance of function(item()*) as xs:boolean", "boolean:True")]
    [Arguments("boolean#1 instance of function(item()*) as xs:boolean", "boolean:True")]
    [Arguments("empty#1 instance of function(item()*) as xs:boolean", "boolean:True")]
    [Arguments("exists#1 instance of function(item()*) as xs:boolean", "boolean:True")]
    [Arguments("count#1 instance of function(item()*) as xs:integer", "boolean:True")]
    [Arguments("count#1 instance of function(xs:integer*) as xs:decimal", "boolean:True")]
    [Arguments("string-length#1 instance of function(xs:string?) as xs:integer", "boolean:True")]
    [Arguments("concat#2 instance of function(xs:anyAtomicType?, xs:anyAtomicType?) as xs:string", "boolean:True")]
    [Arguments("substring#2 instance of function(xs:string?, xs:double) as xs:string", "boolean:True")]
    [Arguments("upper-case#1 instance of function(xs:string?) as xs:string", "boolean:True")]
    [Arguments("contains#2 instance of function(xs:string?, xs:string?) as xs:boolean", "boolean:True")]
    [Arguments("number#1 instance of function(xs:anyAtomicType?) as xs:double", "boolean:True")]
    [Arguments("position#0 instance of function() as xs:integer", "boolean:True")]
    [Arguments("tokenize#2 instance of function(xs:string?, xs:string) as xs:string*", "boolean:True")]
    [Arguments("current-dateTime#0 instance of function() as xs:dateTime", "boolean:True")]
    public async Task ANamedReference_MatchesTheFunctionTestOfItsSignature(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("true#0 instance of function() as xs:string", "boolean:False")]
    [Arguments("count#1 instance of function(item()*) as xs:string", "boolean:False")]
    [Arguments("count#1 instance of function(item()*) as xs:integer?", "boolean:True")]
    [Arguments("string-length#1 instance of function(xs:integer) as xs:integer", "boolean:False")]
    [Arguments("string-length#1 instance of function(xs:string?, xs:string?) as xs:integer", "boolean:False")]
    [Arguments("tokenize#2 instance of function(xs:string?, xs:string) as xs:string", "boolean:False")]
    [Arguments("abs#1 instance of function(xs:double?) as xs:double?", "boolean:False")]
    public async Task ANamedReference_DoesNotMatchAWrongFunctionTest(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("function-lookup(xs:QName('fn:true'), 0) instance of function() as xs:boolean", "boolean:True")]
    [Arguments("function-lookup(xs:QName('fn:count'), 1) instance of function(item()*) as xs:integer", "boolean:True")]
    public async Task TheSignature_AppliesToTheLookupToo(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task AFunctionWithoutADeclaredResult_StillMatchesAnItemSequenceResult(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("abs#1 instance of function(xs:integer) as item()*")).IsEqualTo("boolean:True");
        await Assert.That(Run("abs#1 instance of function(xs:integer) as xs:integer")).IsEqualTo("boolean:False");
    }
}
