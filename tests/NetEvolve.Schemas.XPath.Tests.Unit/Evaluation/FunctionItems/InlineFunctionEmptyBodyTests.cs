namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using static FunctionItemFixture;

/// <summary>The function body of an inline function expression may be empty in XPath 3.1 (3.1.7, EnclosedExpr ::= "{" Expr? "}"); its value is the empty sequence.</summary>
public class InlineFunctionEmptyBodyTests
{
    [Test]
    [Arguments("function() {}()", "()")]
    [Arguments("(function() { })()", "()")]
    [Arguments("(function($a) {})(1)", "()")]
    [Arguments("function() as empty-sequence() {}()", "()")]
    [Arguments("function() as xs:integer? {}()", "()")]
    [Arguments("count(function() as item()* {}())", "integer:0")]
    [Arguments("(function($a, $b) {})(?, 2)(1)", "()")]
    [Arguments("function() as empty-sequence() {} instance of function() as empty-sequence()", "boolean:True")]
    [Arguments("function-arity(function($a, $b) {})", "integer:2")]
    public async Task Calling_ReturnsTheEmptySequence(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, version: XPathVersion.V31)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("function() as xs:integer {}()")]
    [Arguments("function() as xs:integer+ {}()")]
    public async Task ARequiredResultType_RejectsTheEmptyBody(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version: XPathVersion.V31)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("function() {}")]
    [Arguments("function($a) as xs:integer? {}")]
    public async Task InXPath30_TheBodyIsRequired(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parsed = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V30, out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.QName.LocalName).IsEqualTo("XPST0003");
    }
}
