namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;

/// <summary>A schema with <c>queryBinding="xquery3"</c> compiles and validates end to end (#3251).</summary>
public class XQuery3BindingSchemaTests
{
    private const string Schema = """
        <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xquery3">
          <sch:ns prefix="p" uri="urn:p"/>
          <sch:pattern>
            <sch:rule context="p:order">
              <sch:let name="limit" value="100"/>
              <sch:let name="ids" value="string-join(p:item ! string(.), '-')"/>
              <sch:assert id="total-limit" test="xs:integer(@total) le $limit">The total <sch:value-of select="@total"/> exceeds <sch:value-of select="$limit"/>.</sch:assert>
              <sch:report id="ids" test="$ids || '!' = 'a-b!'">Items: <sch:value-of select="$ids || ';'"/></sch:report>
            </sch:rule>
          </sch:pattern>
        </sch:schema>
        """;

    [Test]
    public async Task Validate_XQuery3Schema_ReportsFailedAssertAndReport(CancellationToken cancellationToken)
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
        await Assert.That(result.Issues[1].Message).IsEqualTo("Items: a-b;");
    }

    [Test]
    public async Task Validate_XQuery3Schema_AcceptsAConformingInstance(CancellationToken cancellationToken)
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
