namespace NetEvolve.Schemas.Tests.PublicApi.Xml;

using System;
using System.Linq;
using System.Reflection;
using NetEvolve.Schemas.Tests.PublicApi.Shared;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Reader.Pipeline;

/// <summary>Pins the public API of the Xml assembly per library target framework; any unapproved change fails the verification.</summary>
public class XmlPublicApiTests
{
    private const string AssemblyName = "NetEvolve.Schemas.Xml";

    // The whole assembly: the DTD entry point lives in NetEvolve.Schemas (design #103, AP-2 and AP-3), so no narrower prefix selects it.
    [Test]
    public async Task PublicApi_MatchesVerifiedFile() =>
        await PublicApiHarness.VerifyAsync(
            typeof(XmlSymbol).Assembly,
            AssemblyName,
            ["NetEvolve.Schemas", "Microsoft.Extensions.DependencyInjection"]
        );

    [Test]
    public async Task Entry_Builder_Validator_LiveInXmlAssembly()
    {
        var assembly = typeof(XmlSymbol).Assembly;

        await Assert.That(assembly.GetName().Name).IsEqualTo(AssemblyName);
        await Assert.That(typeof(IDtdValidator).Assembly).IsEqualTo(assembly);
        await Assert.That(typeof(DtdValidatorBuilder).Assembly).IsEqualTo(assembly);
        await Assert.That(typeof(DtdSchemaValidatorExtensions).Assembly).IsEqualTo(assembly);
    }

    // The API snapshot does not print the anti-constraint, so it is pinned here: the sink parameter of the span,
    // sequence and tree pumps and of the reader contract allows ref structs on net10.0 and later only. The net9.0 test
    // run references the netstandard2.0 library, which keeps the plain constraint.
    [Test]
    [Arguments(typeof(IXmlReader))]
    [Arguments(typeof(XmlPipelineReader))]
    [Arguments(typeof(XmlSequenceReader))]
    [Arguments(typeof(XmlTreePump))]
    public async Task Pump_SinkTypeParameter_AllowsRefStructOnModernTargetsOnly(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var pump = type.GetMethods()
            .Single(m =>
                m.Name == "Pump" && m.IsGenericMethodDefinition && m.GetParameters().Any(p => p.ParameterType.IsByRef)
            );
        var attributes = pump.GetGenericArguments()[0].GenericParameterAttributes;
#if NET10_0_OR_GREATER
        await Assert.That(attributes.HasFlag(GenericParameterAttributes.AllowByRefLike)).IsTrue();
#else
        await Assert.That(attributes.HasFlag((GenericParameterAttributes)0x20)).IsFalse();
#endif
    }
}
