namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.DateTime;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;

/// <summary><c>fn:civil-timezone</c> (Functions and Operators 4.0).</summary>
public class CivilTimezoneTests
{
    [Test]
    [Arguments("civil-timezone(xs:dateTime('2024-12-31T23:59:59'), 'America/New_York')", "-PT5H")]
    [Arguments("civil-timezone(xs:dateTime('2024-06-30T23:59:59'), 'America/New_York')", "-PT4H")]
    [Arguments("civil-timezone(xs:dateTime('2024-11-05T12:00:00Z'), 'Europe/Paris')", "PT1H")]
    [Arguments("civil-timezone(xs:dateTime('2024-05-05T12:00:00Z'), 'Europe/Paris')", "PT2H")]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00'), 'Asia/Kolkata')", "PT5H30M")]
    [Arguments("civil-timezone(place := 'America/Lima', value := xs:dateTime('2024-01-01T12:00:00Z'))", "-PT5H")]
    // The default place follows the implicit timezone, UTC unless the context says otherwise.
    [Arguments("civil-timezone(xs:dateTime('2024-07-01T09:00:00+02:00'))", "PT0S")]
    [Arguments("civil-timezone(xs:dateTime('2024-07-01T09:00:00'), ())", "PT0S")]
    public async Task GivesTheOffsetInUseAtThePlace(string expression, string expected) =>
        await Assert.That(Run($"string({expression})")).Contains(expected);

    [Test]
    // Paris changes to summer time at 2024-03-31T01:00:00Z: a value without a timezone is read in the implicit one.
    [Arguments(0, "civil-timezone(xs:dateTime('2024-03-31T02:00:00'), 'Europe/Paris')", "PT2H")]
    [Arguments(300, "civil-timezone(xs:dateTime('2024-03-31T02:00:00'), 'Europe/Paris')", "PT1H")]
    [Arguments(300, "civil-timezone(xs:dateTime('2024-03-31T02:00:00Z'))", "PT5H")]
    public async Task ReadsTheImplicitTimezone(int minutes, string expression, string expected) =>
        await Assert.That(Run($"string({expression})", minutes)).Contains(expected);

    [Test]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'), 'North/Pole')")]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'), '')")]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'), 'W. Europe Standard Time')")]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'), '/etc/localtime')")]
    [Arguments("civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'), 'Europe/../Europe/Paris')")]
    [Arguments("civil-timezone(xs:dateTime('12000-01-01T12:00:00Z'), 'Europe/Paris')")]
    [Arguments("civil-timezone(xs:dateTime('-0001-01-01T12:00:00Z'), 'Europe/Paris')")]
    public async Task WithoutTimezoneInformation_RaisesFODT0004(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("FODT0004");

    [Test]
    public async Task IsUnknownBeforeXPath40()
    {
        const string expression = "civil-timezone(xs:dateTime('2024-01-01T12:00:00Z'))";

        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(Code(expression)).IsEqualTo(string.Empty);
    }

    private static string Run(string expression, int implicitTimezoneMinutes = 0)
    {
        var compiled = Compile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext { ImplicitTimezoneMinutes = implicitTimezoneMinutes };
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
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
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
