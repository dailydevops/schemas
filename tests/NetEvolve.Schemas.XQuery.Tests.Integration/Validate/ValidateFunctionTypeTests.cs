namespace NetEvolve.Schemas.XQuery.Tests.Integration.Validate;

using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// A node that <c>validate</c> returns matches <c>element(*, T)</c> as the parameter and the result of a user-declared function, as it does in
/// <c>instance of</c>, <c>treat as</c>, and a typed variable (#3725).
/// </summary>
public class ValidateFunctionTypeTests
{
    private const string HostSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:h" xmlns="urn:h" elementFormDefault="qualified">
          <xs:element name="hroot" type="xs:int"/>
        </xs:schema>
        """;

    private const string Prolog = "declare namespace h = 'urn:h'; ";
    private const string Validated = "validate strict { <h:hroot>5</h:hroot> }";

    // The query imports nothing; a schema resolver in the static context switches the schema-aware expressions on.
    private sealed class NoSchemas : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            schemaSource = null;
            return false;
        }
    }

    private static string Run(string query)
    {
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(new NoSchemas())
            .Build();
        var result = XQueryExpression.TryCompile(query, statics);
        if (result.Expression is not { } compiled)
        {
            return result.Diagnostic.Code;
        }

        using var context = new XQueryEvaluationContext
        {
            SchemaValidator = SchemaValidator
                .ForXsd()
                .AddSchema(HostSchema.AsMemory(), "file:///host.xsd")
                .Build()
                .ToXPathDocumentValidator(),
        };

        try
        {
            var value = compiled.Evaluate(context);
            var text = new StringBuilder();
            for (var i = 0; i < value.Count; i++)
            {
                _ = text.Append(i == 0 ? string.Empty : " ");
                _ =
                    value[i].TryGetBoolean(out var flag) ? text.Append(flag ? "true" : "false")
                    : value[i].TryGetInteger(out var number)
                        ? text.Append(number.ToString(CultureInfo.InvariantCulture))
                    : text.Append(value[i].ToString());
            }

            return text.ToString();
        }
        catch (XQueryException failure)
        {
            return failure.Code;
        }
    }

    [Test]
    public async Task Parameter_TypedElementOfAMatchingType_AcceptsTheValidatedNode() =>
        await Assert
            .That(Run(Prolog + "declare function local:f($x as element(*, xs:int)) { 1 }; local:f(" + Validated + ")"))
            .IsEqualTo("1");

    [Test]
    public async Task Result_TypedElementOfAMatchingType_AcceptsTheValidatedNode() =>
        await Assert
            .That(
                Run(
                    Prolog
                        + "declare function local:f() as element(*, xs:int) { "
                        + Validated
                        + " }; local:f() instance of element(*, xs:int)"
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task Parameter_TypedElementOfAnotherType_StaysRejected() =>
        await Assert
            .That(
                Run(Prolog + "declare function local:f($x as element(*, xs:string)) { 1 }; local:f(" + Validated + ")")
            )
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task Parameter_TypedElementAndAnUnvalidatedNode_StaysRejected() =>
        await Assert
            .That(
                Run(Prolog + "declare function local:f($x as element(*, xs:int)) { 1 }; local:f(<h:hroot>5</h:hroot>)")
            )
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task Result_TypedElementOfAnotherType_StaysRejected() =>
        await Assert
            .That(Run(Prolog + "declare function local:f() as element(*, xs:string) { " + Validated + " }; local:f()"))
            .IsEqualTo("XPTY0004");
}
