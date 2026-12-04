namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays.ArrayFixture;

/// <summary>The array, map, and fn functions of XPath 3.1 as named function references and through <c>fn:function-lookup</c>.</summary>
public class BuiltInNamespaceReferenceTests
{
    private const string Arrays = "'http://www.w3.org/2005/xpath-functions/array'";
    private const string Maps = "'http://www.w3.org/2005/xpath-functions/map'";

    [Test]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'append'), 2)([], 3))", "integer:1")]
    [Arguments(
        "array:size(function-lookup(fn:QName("
            + Arrays
            + ", 'filter'), 2)([1, 'a', 2], function($z) {$z instance of xs:integer}))",
        "integer:2"
    )]
    [Arguments(
        "array:size(function-lookup(fn:QName("
            + Arrays
            + ", 'for-each-pair'), 3)([1, 2], [3, 4], function($x, $y) {$x + $y}))",
        "integer:2"
    )]
    [Arguments(
        "array:size(function-lookup(fn:QName(" + Arrays + ", 'for-each'), 2)([1, 2], function($z) {$z + 1}))",
        "integer:2"
    )]
    [Arguments(
        "array:size(function-lookup(fn:QName(" + Arrays + ", 'insert-before'), 3)(['a', 'b'], 2, ('x', 'y')))",
        "integer:3"
    )]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'join'), 1)(([1, 2], [3, 4])))", "integer:4")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'put'), 3)(['a', 'b'], 2, 'x'))", "integer:2")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'remove'), 2)(['a', 'b'], 1))", "integer:1")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'reverse'), 1)(['a', 'b']))", "integer:2")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'sort'), 1)([3, 1, 2]))", "integer:3")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'subarray'), 2)(['a', 'b', 'c'], 2))", "integer:2")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'subarray'), 3)([1, 2, 3], 3, 0))", "integer:0")]
    [Arguments("array:size(function-lookup(fn:QName(" + Arrays + ", 'tail'), 1)([5, 6, 7]))", "integer:2")]
    [Arguments(
        "Q{http://www.w3.org/2005/xpath-functions/map}size(function-lookup(fn:QName(" + Maps + ", 'entry'), 2)(3, 5))",
        "integer:1"
    )]
    [Arguments(
        "Q{http://www.w3.org/2005/xpath-functions/map}size(function-lookup(fn:QName("
            + Maps
            + ", 'remove'), 2)(map{}, 1))",
        "integer:0"
    )]
    [Arguments("exists(Q{http://www.w3.org/2005/xpath-functions}trace#1)", "boolean:True")]
    [Arguments("Q{http://www.w3.org/2005/xpath-functions}trace#1(1)", "integer:1")]
    public async Task ABuiltInFunction_IsFoundByLookupAndByReference(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("fn:exists(attribute#0)")]
    [Arguments("fn:exists(comment#0)")]
    [Arguments("fn:exists(document-node#0)")]
    [Arguments("fn:exists(element#0)")]
    [Arguments("fn:exists(node#0)")]
    [Arguments("fn:exists(processing-instruction#0)")]
    [Arguments("fn:exists(schema-attribute#0)")]
    [Arguments("fn:exists(schema-element#0)")]
    public async Task AReservedFunctionName_IsNotAFunctionReference(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V30, XPathVersion.V31 })
        {
            await Assert.That(XPathParser.TryParse(expression.AsSpan(), version, out _, out var diagnostic)).IsFalse();
            await Assert.That(diagnostic.QName.LocalName).IsEqualTo("XPST0003");
        }
    }

    [Test]
    public async Task TheOneArgumentTrace_IsAFunctionOfXPath31Only(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FunctionItemFixture.Code("trace#1")).IsEqualTo("XPST0017");
        await Assert.That(FunctionItemFixture.Code("trace#2")).IsEmpty();
    }
}
