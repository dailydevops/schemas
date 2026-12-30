namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;

/// <summary>A schema with <c>queryBinding="xquery31"</c> compiles and validates end to end (#3252).</summary>
public class XQuery31BindingSchemaTests
{
    private const string Schema = """
        <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xquery31">
          <sch:ns prefix="p" uri="urn:p"/>
          <sch:pattern>
            <sch:rule context="p:order">
              <sch:let name="limit" value="100"/>
              <sch:let name="prices" value="map { 'a': 1, 'b': 2 }"/>
              <sch:assert id="total-limit" test="xs:integer(@total) le $limit">The total <sch:value-of select="@total"/> exceeds <sch:value-of select="$limit"/>.</sch:assert>
              <sch:report id="keys" test="$prices?b = count(p:item)">Keys: <sch:value-of select="string-join(map:keys($prices) ! string(.), ',')"/>, size <sch:value-of select="array:size([p:item])"/>.</sch:report>
            </sch:rule>
          </sch:pattern>
        </sch:schema>
        """;

    [Test]
    public async Task Validate_XQuery31Schema_ReportsFailedAssertAndReport(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator.ForSchematron(Schema).BuildAsync(cancellationToken);

        var result = await validator.ValidateAsync(
            """<p:order xmlns:p="urn:p" total="150"><p:item>a</p:item><p:item>b</p:item></p:order>""".AsMemory(),
            "file:///orders/1.xml",
            cancellationToken
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(2);
        await Assert.That(result.Issues[0].Message).IsEqualTo("The total 150 exceeds 100.");
        await Assert.That(result.Issues[1].Message).IsEqualTo("Keys: a,b, size 1.");
    }

    [Test]
    public async Task Validate_XQuery31Schema_AcceptsAConformingInstance(CancellationToken cancellationToken)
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
