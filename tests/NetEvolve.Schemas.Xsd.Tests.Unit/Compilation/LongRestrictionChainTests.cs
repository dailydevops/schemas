namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>A long chain of restrictions is walked with a bounded stack (#1957).</summary>
public sealed class LongRestrictionChainTests
{
    private const int Depth = 20_000;

    private static string Chain(string elementAttributes)
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append("<xs:simpleType name=\"t0\"><xs:restriction base=\"xs:string\"/></xs:simpleType>");
        for (var i = 1; i <= Depth; i++)
        {
            _ = sb.Append("<xs:simpleType name=\"t")
                .Append(i)
                .Append("\"><xs:restriction base=\"t")
                .Append(i - 1)
                .Append("\"/></xs:simpleType>");
        }

        return sb.Append("<xs:element name=\"e\" type=\"t")
            .Append(Depth)
            .Append("\" ")
            .Append(elementAttributes)
            .Append("/></xs:schema>")
            .ToString();
    }

    [Test]
    [Arguments("")]
    [Arguments("default=\"x\"")]
    public async Task Validate_ARestrictionChainOf20000Types_IsValidWithABoundedStack(
        string attributes,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Chain(attributes).AsMemory(), "urn:test:chain.xsd")
            .BuildAsync(cancellationToken);

        var result = validator.Validate("<e>x</e>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_ARestrictionChainOfQNameTypes_ResolvesThePrefix(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append("<xs:simpleType name=\"t0\"><xs:restriction base=\"xs:QName\"/></xs:simpleType>");
        for (var i = 1; i <= Depth; i++)
        {
            _ = sb.Append("<xs:simpleType name=\"t")
                .Append(i)
                .Append("\"><xs:restriction base=\"t")
                .Append(i - 1)
                .Append("\"/></xs:simpleType>");
        }

        _ = sb.Append("<xs:element name=\"e\" type=\"t").Append(Depth).Append("\"/></xs:schema>");
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(sb.ToString().AsMemory(), "urn:test:chain.xsd")
            .BuildAsync(cancellationToken);

        var bound = validator.Validate("<e xmlns:p=\"urn:p\">p:a</e>".AsSpan(), "urn:test:i.xml", cancellationToken);
        var unbound = validator.Validate("<e>p:a</e>".AsSpan(), "urn:test:i.xml", cancellationToken);

        await Assert.That(bound.IsValid).IsTrue();
        await Assert.That(unbound.IsValid).IsFalse();
    }
}
