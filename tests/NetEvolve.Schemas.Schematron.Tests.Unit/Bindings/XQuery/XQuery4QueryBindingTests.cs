namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.XQuery;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The <c>xquery4</c> binding (#3327): every expression is an XQuery 4.0 main module body without a prolog; the namespaces of the
/// schema and the <see langword="let"/> values are external variables of the static context.
/// </summary>
public class XQuery4QueryBindingTests
{
    private const string BaseUri = "file:///schema.sch";

    private static bool TryCompile(string text, out SchematronProblem problem) =>
        QueryBindingRegistry
            .Default["xquery4"]
            .TryCompile(
                text,
                QueryExpressionKind.Boolean,
                new QueryStaticScope([], [], BaseUri, SchematronEdition.Iso2016),
                out _,
                out problem
            );

    [Test]
    public async Task Registry_Default_ResolvesXquery4()
    {
        var ok = QueryBindingRegistry.Default.TryGet("XQuery4", out var binding);

        await Assert.That(ok).IsTrue();
        await Assert.That(binding).IsTypeOf<XQueryQueryBinding>();
        await Assert.That(binding.Name).IsEqualTo("xquery4");
        await Assert.That(binding.AllowsXsltInstructions).IsFalse();
    }

    // Each test reads the let variables $limit (10) and $prices inside a construct of XPath 4.0 or XQuery 4.0.
    [Test]
    [Arguments("() otherwise $limit eq 10")]
    [Arguments("($limit -> string(.)) eq '10'")]
    [Arguments("deep-equal(($limit, 2) =!> string(), ('10', '2'))")]
    [Arguments("(1 => fn($a) { $a + $limit }()) eq 11")]
    [Arguments("(1 ! fn { . + $limit }(.)) eq 11")]
    [Arguments("`n={$limit}` eq 'n=10'")]
    [Arguments("if ($limit gt 1) { true() }")]
    [Arguments("$limit = (let $($a, $b) := ($limit, 2) return $a)")]
    [Arguments("(for member $m in [ $limit, 2 ] return $m) = 10")]
    [Arguments("(for key $k value $v in $prices return $v + $limit) = 11")]
    public async Task Validate_Xquery40Construct_SeesTheLetVariables(string test, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = $"""
            <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xquery4">
              <sch:pattern>
                <sch:rule context="order">
                  <sch:let name="limit" value="10"/>
                  <sch:let name="prices" value="map {"{"} 'a': 1 {"}"}"/>
                  <sch:assert test="{test}">false</sch:assert>
                  <sch:report test="{test}">true</sch:report>
                </sch:rule>
              </sch:pattern>
            </sch:schema>
            """;
        var validator = await SchemaValidator.ForSchematron(schema).BuildAsync(cancellationToken);

        var result = await validator.ValidateAsync("<order/>".AsMemory(), "file:///order.xml", cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Message).IsEqualTo("true");
    }

    [Test]
    [Arguments("declare variable $v := 1; $v = 1")]
    [Arguments("xquery version \"4.0\"; 1 = 1")]
    public async Task Compile_PrologOrVersionDeclaration_IsAStaticError(string text)
    {
        var ok = TryCompile(text, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Constraint).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Xquery31_KeepsItsLevel_AndRejectsXquery40Syntax()
    {
        var binding = new XQueryQueryBinding("xquery31", XQueryVersion.V31);

        var ok = binding.TryCompile(
            "for member $m in [1] return $m",
            QueryExpressionKind.Value,
            new QueryStaticScope([], [], BaseUri, SchematronEdition.Iso2016),
            out _,
            out var problem
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }
}
