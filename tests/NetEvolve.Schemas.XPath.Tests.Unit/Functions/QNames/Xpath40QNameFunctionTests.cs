namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.QNames;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:parse-QName</c>, <c>fn:expanded-QName</c>, and <c>fn:in-scope-namespaces</c> (Functions and Operators 4.0).</summary>
public class Xpath40QNameFunctionTests
{
    private const string Element = "parse-xml('<a xmlns:r=\"R\" xmlns=\"D\"><b xmlns:s=\"S\" xmlns=\"\"/></a>')";

    [Test]
    [Arguments("banana", "'', 'banana'")]
    [Arguments(" \t banana \r\n ", "'', 'banana'")]
    [Arguments("Q{}banana", "'', 'banana'")]
    [Arguments("Q{urn:x}banana", "'urn:x', 'banana'")]
    [Arguments(" Q{  urn:x  }banana ", "'urn:x', 'banana'")]
    [Arguments("Q{urn:x}q:banana", "'urn:x', 'q:banana'")]
    [Arguments("p:banana", "'urn:p', 'p:banana'")]
    public async Task ParseQName_GivesTheNameOfAnEQName(string value, string expected) =>
        await Assert
            .That(
                Run(
                    $"for $n in parse-QName('{value}'), $e in QName({expected}) return "
                        + "($n eq $e, string(prefix-from-QName($n)) eq string(prefix-from-QName($e)))"
                )
            )
            .IsEqualTo(Run("(true(), true())"));

    [Test]
    [Arguments("parse-QName(())")]
    [Arguments("expanded-QName(())")]
    public async Task TheEmptySequence_GivesTheEmptySequence(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo("()");

    [Test]
    [Arguments("parse-QName('')", "FOCA0002")]
    [Arguments("parse-QName('a:b:c')", "FOCA0002")]
    [Arguments("parse-QName('a b')", "FOCA0002")]
    [Arguments("parse-QName('.a')", "FOCA0002")]
    [Arguments("parse-QName('Q{urn:x')", "FOCA0002")]
    [Arguments("parse-QName('Q{a{3}}b')", "FOCA0002")]
    [Arguments("parse-QName('Q{urn:x}')", "FOCA0002")]
    [Arguments("parse-QName('Q{}p:b')", "FOCA0002")]
    [Arguments("parse-QName('Q{ }p:b')", "FOCA0002")]
    [Arguments("parse-QName('zz:b')", "FONS0004")]
    [Arguments("parse-QName#1('zz:b')", "FONS0004")]
    [Arguments("expanded-QName('a')", "XPTY0004")]
    [Arguments("in-scope-namespaces(200)", "XPTY0004")]
    [Arguments("in-scope-namespaces(parse-xml('<a/>'))", "XPTY0004")]
    [Arguments("in-scope-namespaces(parse-xml('<a b=\"\"/>')/*/@b)", "XPTY0004")]
    public async Task AnInvalidArgument_RaisesTheErrorOfTheDraft(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("parse-QName#1('p:b') eq QName('urn:p', 'b')")]
    [Arguments("function-lookup(xs:QName('fn:parse-QName'), 1)('p:b') eq QName('urn:p', 'b')")]
    [Arguments("expanded-QName(QName('urn:x', 'p:person')) eq 'Q{urn:x}person'")]
    [Arguments("expanded-QName(QName('', 'person')) eq 'Q{}person'")]
    [Arguments("expanded-QName(QName('a{3} b', 'c')) eq 'Q{a{3} b}c'")]
    [Arguments($"deep-equal(sort(map:keys(in-scope-namespaces({Element}//*:b))), ('r', 's', 'xml'))")]
    [Arguments($"in-scope-namespaces({Element}/*)('') eq 'D'")]
    [Arguments($"in-scope-namespaces({Element}/*)?r instance of xs:anyURI")]
    [Arguments($"every $k in map:keys(in-scope-namespaces({Element}/*))[. ne ''] satisfies $k instance of xs:NCName")]
    [Arguments("in-scope-namespaces(parse-xml('<a/>')/*)?xml eq 'http://www.w3.org/XML/1998/namespace'")]
    public async Task TheFunctions_GiveTheValuesOfTheDraft(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("parse-QName('a')")]
    [Arguments("expanded-QName(())")]
    [Arguments("in-scope-namespaces(parse-xml('<a/>')/*)")]
    public async Task TheFunctions_AreUnknownBeforeXPath40(string expression)
    {
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("p1 ")]
    [Arguments(" p1")]
    [Arguments("1p")]
    [Arguments("p:q")]
    public async Task NamespaceUriForPrefix_APrefixThatIsNoNCName_IsXPTY0004UnderXPath40(string prefix) =>
        await Assert
            .That(Code($"namespace-uri-for-prefix('{prefix}', parse-xml('<a xmlns:p1=\"urn:x\"/>')/*)"))
            .IsEqualTo("XPTY0004");

    [Test]
    [Arguments("p1 ")]
    [Arguments("1p")]
    public async Task NamespaceUriForPrefix_APrefixThatIsNoNCName_GivesTheEmptySequenceBeforeXPath40(string prefix) =>
        await Assert
            .That(
                Code($"namespace-uri-for-prefix('{prefix}', parse-xml('<a xmlns:p1=\"urn:x\"/>')/*)", XPathVersion.V31)
            )
            .IsEqualTo(string.Empty);

    [Test]
    [Arguments("'p1'", "urn:x")]
    [Arguments("'unbound'", "")]
    [Arguments("''", "urn:d")]
    [Arguments("()", "urn:d")]
    public async Task NamespaceUriForPrefix_AnNCNameOrTheEmptyPrefix_IsLookedUpUnderXPath40(
        string prefix,
        string expected
    ) =>
        await Assert
            .That(
                Run(
                    $"string(namespace-uri-for-prefix({prefix}, parse-xml('<a xmlns:p1=\"urn:x\" xmlns=\"urn:d\"/>')/*))"
                )
            )
            .IsEqualTo($"string:{expected}");

    private static string Run(string expression)
    {
        var compiled = Compile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string Code(string expression, XPathVersion version = XPathVersion.V40)
    {
        var compiled = Compile(expression, version, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static CompiledExpression? Compile(string expression, XPathVersion version, out XPathDiagnostic diagnostic)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("p", "urn:p")
            .Build();
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled;
    }
}
