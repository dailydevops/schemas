namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Formatting;

using System;
using System.Globalization;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Xslt.Library.Formatting;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Core.CoreFixture;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Formatting.FormatFixture;

/// <summary>
/// The <c>exponent-separator</c> attribute of <c>xsl:decimal-format</c> (XSLT 3.0): merged like every attribute, accepted under the xslt3
/// binding only, and read by <c>format-number</c> because the xslt3 binding evaluates it with the 3.1 picture rules.
/// </summary>
public class DecimalFormatExponentSeparatorTests
{
    private static (bool Ok, XsltDecimalFormatTable Table, FormatFixture Fixture) Build(
        string binding,
        params (int, XmlElem)[] declarations
    )
    {
        var fixture = new FormatFixture(binding);
        var builder = new XsltDecimalFormatTableBuilder(binding == "xslt3");
        foreach (var (precedence, element) in declarations)
        {
            builder.Add(fixture.CompileOne(element)!, precedence);
        }

        var ok = builder.TryBuild(fixture.Problems, out var table);
        return (ok, table, fixture);
    }

    private static XPathDecimalFormat Get(XsltDecimalFormatTable table, string name)
    {
        _ = table.TryGetDecimalFormat(new XPathQName(string.Empty, name), out var format);
        return format!;
    }

    private static string Run(string binding, XsltDecimalFormatTable table, string number, string picture, string name)
    {
        using var context = new XPathEvaluationContext();
        context.Host.DecimalFormats = table;
        try
        {
            return RunIn(
                Scope(binding),
                context,
                "format-number",
                XdmItem.FromDouble(double.Parse(number, CultureInfo.InvariantCulture)),
                S(picture),
                S(name)
            );
        }
        catch (XPathException failure)
        {
            return $"error:{failure.Diagnostic.Code}";
        }
    }

    [Test]
    public async Task Build_DeclaredExponentSeparator_IsAppliedToTheFormat()
    {
        var (ok, table, _) = Build("xslt3", (1, Format("sci", 10, "exponent-separator", "x")));

        await Assert.That(ok).IsTrue();
        await Assert.That(Get(table, "sci").ExponentSeparator).IsEqualTo('x');
    }

    [Test]
    public async Task Build_NoExponentSeparator_KeepsTheDefault()
    {
        var (_, table, _) = Build("xslt3", (1, Format("sci", 10, "percent", "p")));

        await Assert.That(Get(table, "sci").ExponentSeparator).IsEqualTo('e');
    }

    [Test]
    public async Task Build_ConflictingExponentSeparators_AtOnePrecedence_AreXtse1290()
    {
        var (ok, _, fixture) = Build(
            "xslt3",
            (1, Format("sci", 10, "exponent-separator", "x")),
            (1, Format("sci", 20, "exponent-separator", "y"))
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(Codes(fixture.Problems)).IsEqualTo($"{SchematronDiagnosticCodes.LetDuplicate}/XTSE1290");
        await Assert.That(fixture.Problems.Problems[0].Message).Contains("exponent-separator");
    }

    [Test]
    public async Task Build_SameExponentSeparatorTwice_IsNoConflict()
    {
        var (ok, table, _) = Build(
            "xslt3",
            (1, Format("sci", 10, "exponent-separator", "x")),
            (1, Format("sci", 20, "exponent-separator", "x"))
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(Get(table, "sci").ExponentSeparator).IsEqualTo('x');
    }

    [Test]
    public async Task Build_ExponentSeparator_OfTheHigherPrecedence_Wins()
    {
        var (ok, table, _) = Build(
            "xslt3",
            (1, Format("sci", 10, "exponent-separator", "x")),
            (2, Format("sci", 20, "exponent-separator", "y"))
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(Get(table, "sci").ExponentSeparator).IsEqualTo('y');
    }

    // The 3.0 distinctness rule: the exponent separator differs from the other property characters (XTSE1300).
    [Test]
    [Arguments(".")]
    [Arguments(",")]
    [Arguments("%")]
    [Arguments("#")]
    [Arguments(";")]
    [Arguments("5")]
    public async Task Build_ExponentSeparator_ThatEqualsAnotherProperty_IsXtse1300(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var (ok, table, fixture) = Build("xslt3", (1, Format("sci", 10, "exponent-separator", value)));

        await Assert.That(ok).IsFalse();
        await Assert.That(table.Count).IsEqualTo(0);
        await Assert.That(Codes(fixture.Problems)).IsEqualTo($"{SchematronDiagnosticCodes.AttributeInvalid}/XTSE1300");
    }

    [Test]
    [Arguments("1.5", "0.0x0", "1.5x0")]
    [Arguments("1234.5678", "00.000x0", "12.346x2")]
    public async Task FormatNumber_UnderXslt3_UsesTheDeclaredExponentSeparator(
        string number,
        string picture,
        string expected
    )
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(picture);

        var (_, table, _) = Build("xslt3", (1, Format("sci", 10, "exponent-separator", "x")));

        await Assert.That(Run("xslt3", table, number, picture, "sci")).IsEqualTo($"string:{expected}");
    }

    [Test]
    public async Task FormatNumber_UnderXslt3_WithTheDefaultSeparator_FormatsAnExponent()
    {
        var (_, table, _) = Build("xslt3", (1, Format("sci", 10, "percent", "p")));

        await Assert.That(Run("xslt3", table, "1234.5678", "00.000e0", "sci")).IsEqualTo("string:12.346e2");
    }

    // Below xslt3 the function keeps the XSLT 2.0 rules: the picture has no exponent, so the letter is a passive character and the picture is invalid.
    [Test]
    public async Task FormatNumber_UnderXslt2_KeepsTheXslt20Rules()
    {
        var (_, table, _) = Build("xslt2", (1, Format("sci", 10, "percent", "p")));

        await Assert.That(Run("xslt2", table, "1.5", "0.0e0", "sci")).IsEqualTo("error:XTDE1310");
    }
}
