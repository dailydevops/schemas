namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static FunctionItemFixture;

/// <summary>Function parameter types are invariant under XPath 4.0 (qt4cg/qtspecs pull request 3100) and contravariant before.</summary>
public class InvariantParameterTypesTests
{
    [Test]
    [Arguments("fn:count#1 instance of fn(item()*) as xs:integer", "boolean:True")]
    [Arguments("fn:name#1 instance of fn(node()?) as xs:string", "boolean:True")]
    [Arguments("fn:name#1 instance of fn(element(A)?) as xs:string", "boolean:False")]
    [Arguments("fn:count#1 instance of fn(xs:string*) as item()", "boolean:False")]
    [Arguments(
        "(function($a as xs:decimal) as item()* { $a }) instance of function(xs:integer) as item()*",
        "boolean:False"
    )]
    [Arguments(
        "(function($a as xs:decimal) as item()* { $a }) instance of function(xs:decimal) as item()*",
        "boolean:True"
    )]
    [Arguments(
        "(function($a as xs:integer) as item()* { $a }) instance of function(xs:decimal) as item()*",
        "boolean:False"
    )]
    [Arguments(
        "(function($a as xs:string?) as item()* { $a }) instance of function(xs:string) as item()*",
        "boolean:False"
    )]
    [Arguments(
        "(function($a as xs:integer) as xs:integer { $a }) instance of function(xs:integer) as xs:decimal",
        "boolean:True"
    )]
    [Arguments(
        "(function($f as function(xs:integer) as item()*) as item()* { 1 }) instance of function(function(xs:decimal) as item()*) as item()*",
        "boolean:False"
    )]
    [Arguments(
        "(function($f as function(xs:integer) as item()*) as item()* { 1 }) instance of function(function(xs:integer) as item()*) as item()*",
        "boolean:True"
    )]
    public async Task InstanceOf_UnderV40_RequiresTheSameParameterTypes(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:count#1 instance of function(xs:string*) as item()", "boolean:True")]
    [Arguments(
        "(function($a as xs:decimal) as item()* { $a }) instance of function(xs:integer) as item()*",
        "boolean:True"
    )]
    [Arguments(
        "(function($a as xs:string?) as item()* { $a }) instance of function(xs:string) as item()*",
        "boolean:True"
    )]
    public async Task InstanceOf_BeforeV40_KeepsContravariantParameterTypes(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V31)).IsEqualTo(expected);
    }

    // The function item with the more general parameter type is not an instance of the required type; coercion wraps it, so the
    // argument is converted to the required parameter type first.
    [Test]
    [Arguments(XPathVersion.V40, "boolean:True")]
    [Arguments(XPathVersion.V31, "boolean:False")]
    public async Task Coercion_OfAMoreGeneralFunction_WrapsItOnlyUnderV40(
        XPathVersion version,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Query =
            "(function($f as function(xs:integer) as item()*) as item()* { $f(xs:untypedAtomic('1')) })"
            + "(function($a as xs:decimal) as item()* { $a instance of xs:integer })";

        await Assert.That(Run(Query, version: version)).IsEqualTo(expected);
    }

    [Test]
    public async Task Coercion_OfAMatchingFunction_ReturnsItUnchangedUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Query =
            "(function($f as function(xs:decimal) as item()*) as item()* { $f(xs:untypedAtomic('1')) })"
            + "(function($a as xs:decimal) as item()* { $a instance of xs:integer })";

        await Assert.That(Run(Query, version: XPathVersion.V40)).IsEqualTo("boolean:False");
    }
}
