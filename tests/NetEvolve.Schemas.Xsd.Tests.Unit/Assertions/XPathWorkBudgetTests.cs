namespace NetEvolve.Schemas.Xsd.Tests.Unit.Assertions;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>The XPath evaluations of assertions, assertion facets, and type alternatives are bounded and can be canceled (#1901).</summary>
public sealed class XPathWorkBudgetTests
{
    private const string Heavy = "every $a in 1 to 1000000, $b in 1 to 1000000 satisfies $a + $b gt 0";

    private static string Schema(string body) =>
        $"""<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">{body}</xs:schema>""";

    private static readonly string[] Schemas =
    [
        $"""<xs:element name="r"><xs:complexType><xs:sequence/><xs:assert test="{Heavy}"/></xs:complexType></xs:element>""",
        $"""
        <xs:simpleType name="t"><xs:restriction base="xs:string"><xs:assertion test="{Heavy}"/></xs:restriction></xs:simpleType>
        <xs:element name="r" type="t"/>
        """,
        $"""
        <xs:element name="r" type="xs:anyType">
          <xs:alternative test="{Heavy}" type="xs:string"/>
        </xs:element>
        """,
    ];

    private static async Task<IXsdValidator> BuildAsync(int index, CancellationToken cancellationToken) =>
        await SchemaValidator
            .ForXsd()
            .AddSchema(Schema(Schemas[index]).AsMemory(), "urn:test:a.xsd")
            .BuildAsync(cancellationToken);

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Validate_AnUnboundedExpression_EndsWithTheWorkLimit(
        int index,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await BuildAsync(index, cancellationToken);
        var watch = Stopwatch.StartNew();

        var result = validator.Validate("<r/>".AsSpan(), "urn:test:i.xml", cancellationToken);
        watch.Stop();

        await Assert.That(watch.Elapsed).IsLessThan(TimeSpan.FromSeconds(60));
        if (index != 2)
        {
            await Assert.That(result.IsValid).IsFalse();
            await Assert.That(result.Issues.Any(i => i.Message.Contains("XP0010", StringComparison.Ordinal))).IsTrue();
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Validate_AnUnboundedExpression_CanBeCanceled(int index, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await BuildAsync(index, cancellationToken);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(TimeSpan.FromMilliseconds(100));
        var token = source.Token;

        await Assert
            .That(() => validator.Validate("<r/>".AsSpan(), "urn:test:i.xml", token))
            .Throws<OperationCanceledException>();
    }
}
