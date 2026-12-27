namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;

/// <summary>A schema with <c>queryBinding="xquery"</c> compiles and validates end to end (#2805).</summary>
public class XQueryBindingSchemaTests
{
    private const string Schema = """
        <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xquery">
          <sch:ns prefix="p" uri="urn:p"/>
          <sch:pattern>
            <sch:rule context="p:order">
              <sch:let name="limit" value="100"/>
              <sch:let name="items" value="count(p:item)"/>
              <sch:assert id="total-limit" test="xs:integer(@total) le $limit">The total <sch:value-of select="@total"/> exceeds <sch:value-of select="$limit"/>.</sch:assert>
              <sch:report id="many" test="some $i in 1 to $items satisfies $i = 3">Items: <sch:value-of select="for $i in p:item return string($i)"/>.</sch:report>
            </sch:rule>
          </sch:pattern>
        </sch:schema>
        """;

    [Test]
    public async Task Validate_XQuerySchema_ReportsFailedAssertAndReport(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(Schema).BuildAsync(cancellationToken);

        var result = await validator.ValidateAsync(
            """<p:order xmlns:p="urn:p" total="150"><p:item>a</p:item><p:item>b</p:item><p:item>c</p:item></p:order>""".AsMemory(),
            "file:///orders/1.xml",
            cancellationToken
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(2);
        await Assert.That(result.Issues[0].Message).IsEqualTo("The total 150 exceeds 100.");
        await Assert.That(result.Issues[1].Message).IsEqualTo("Items: a b c.");
    }

    [Test]
    public async Task Validate_XQuerySchema_AcceptsAConformingInstance(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(Schema).BuildAsync(cancellationToken);

        var result = await validator.ValidateAsync(
            """<p:order xmlns:p="urn:p" total="50"/>""".AsMemory(),
            "file:///orders/2.xml",
            cancellationToken
        );

        await Assert.That(result.IsValid).IsTrue();
    }
}
