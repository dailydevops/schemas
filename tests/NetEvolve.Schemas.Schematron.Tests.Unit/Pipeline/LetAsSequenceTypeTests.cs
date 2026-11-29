namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see langword="as"/> attribute of <see langword="let"/> takes any built-in XPath 2.0 sequence type, not only the four atomic
/// ones (#392): the value is converted by the function conversion rules and matched against the type, at run time.
/// </summary>
public class LetAsSequenceTypeTests
{
    private const string Attributes = " queryBinding=\"xslt2\" schematronEdition=\"2025\"";
    private const string Ns = "<ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static ValidationResult Run(string let, string test, string xml = "<doc><a>1</a><a>2</a></doc>")
    {
        var schema = Wrap(
            Ns + let + $"<pattern><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            Attributes
        );

        return Validate(Build(schema), xml);
    }

    private static string Messages(ValidationResult result) => string.Join("; ", result.Issues.Select(i => i.Message));

    [Test]
    [Arguments("xs:integer*", "(1, 2, 3)", "count($v) = 3")]
    [Arguments("xs:integer+", "(1, 2)", "count($v) = 2")]
    [Arguments("xs:integer?", "()", "empty($v)")]
    [Arguments("xs:string?", "'a'", "$v = 'a'")]
    [Arguments("xs:decimal", "1.5", "$v = 1.5")]
    [Arguments("xs:date", "xs:date('2020-01-01')", "year-from-date($v) = 2020")]
    [Arguments("xs:dateTime", "xs:dateTime('2020-01-01T00:00:00')", "year-from-dateTime($v) = 2020")]
    [Arguments("xs:anyAtomicType*", "(1, 'a')", "count($v) = 2")]
    [Arguments("item()*", "(1, 'a')", "count($v) = 2")]
    [Arguments("node()*", "/doc/a", "count($v) = 2")]
    [Arguments("element(a)+", "/doc/a", "count($v) = 2")]
    [Arguments("element()", "/doc", "name($v) = 'doc'")]
    [Arguments("attribute()*", "/doc/@*", "empty($v)")]
    [Arguments("xs:double*", "(1, 2.5)", "$v[1] = 1 and $v[2] = 2.5")]
    [Arguments("xs:integer*", "/doc/a", "sum($v) = 3")]
    public async Task Value_ThatMatches_IsBound(string type, string value, string test)
    {
        ArgumentNullException.ThrowIfNull(type);
        var result = Run($"<let name=\"v\" as=\"{type}\" value=\"{value}\"/>", test);

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    [Test]
    [Arguments("xs:integer*", "(1, 'a')")]
    [Arguments("xs:integer+", "()")]
    [Arguments("xs:integer?", "(1, 2)")]
    [Arguments("xs:date", "'2020-01-01'")]
    [Arguments("element(b)", "/doc")]
    [Arguments("node()*", "(1, 2)")]
    [Arguments("xs:integer*", "/doc/a[1], 'x'")]
    public async Task Value_ThatDoesNotMatch_IsLetType(string type, string value)
    {
        ArgumentNullException.ThrowIfNull(type);
        var result = Run($"<let name=\"v\" as=\"{type}\" value=\"{value}\"/>", "count($v) >= 0");

        await Assert.That(result.Issues.Select(i => i.Code)).Contains(SchematronDiagnosticCodes.LetType);
    }

    [Test]
    public async Task Value_WithADifferentPrefixForTheSchemaNamespace_IsResolvedByNamespace()
    {
        var schema = Wrap(
            "<ns prefix=\"t\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<let name=\"v\" as=\"t:integer*\" value=\"(1, 2)\"/>"
                + "<pattern><rule context=\"doc\"><assert test=\"count($v) = 2\">Failed.</assert></rule></pattern>",
            Attributes
        );

        var result = Validate(Build(schema), "<doc/>");

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    [Test]
    [Arguments("xs:nonsense*")]
    [Arguments("foo:integer")]
    [Arguments("xs:integer xs:integer")]
    [Arguments("element(")]
    public async Task UnknownType_IsRejectedAtBuild(string type)
    {
        var schema = Wrap(
            Ns
                + $"<let name=\"v\" as=\"{type}\" value=\"1\"/>"
                + "<pattern><rule context=\"doc\"><assert test=\"true()\">Ok.</assert></rule></pattern>",
            Attributes
        );

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues.Select(i => i.Code)).Contains(SchematronDiagnosticCodes.Unsupported);
    }

    [Test]
    public async Task ContentLet_WithASequenceType_ConvertsTheChildNodes()
    {
        var result = Run("<let name=\"v\" as=\"element()*\"><x/><y/></let>", "count($v) = 2 and name($v[2]) = 'y'");

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    [Test]
    public async Task ContentLet_WithAnAtomicSequenceType_AtomizesTheChild()
    {
        var result = Run("<let name=\"v\" as=\"xs:integer\"><x>7</x></let>", "$v = 7");

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    [Test]
    public async Task ContentLet_ThatDoesNotMatchTheSequenceType_IsLetType()
    {
        var result = Run("<let name=\"v\" as=\"element()\"><x/><y/></let>", "count($v) >= 0");

        await Assert.That(result.Issues.Select(i => i.Code)).Contains(SchematronDiagnosticCodes.LetType);
    }

    [Test]
    [Arguments("<let name=\"v\" as=\"xs:integer\" value=\"1\"/>")]
    [Arguments("<let name=\"v\" as=\"xs:integer\"><x>7</x></let>")]
    public async Task PrefixXsBoundToAnotherNamespace_IsRejectedAtBuild(string let)
    {
        ArgumentNullException.ThrowIfNull(let);
        var schema = Wrap(
            "<ns prefix=\"xs\" uri=\"urn:other\"/>"
                + let
                + "<pattern><rule context=\"doc\"><assert test=\"true()\">Ok.</assert></rule></pattern>",
            Attributes
        );

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues.Select(i => i.Code)).Contains(SchematronDiagnosticCodes.Unsupported);
    }

    [Test]
    public async Task ContentLet_WithWhitespaceAroundTheAtomicType_ConvertsTheChild()
    {
        var result = Run("<let name=\"v\" as=\" xs:integer \"><x>7</x></let>", "$v = 7");

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }
}
