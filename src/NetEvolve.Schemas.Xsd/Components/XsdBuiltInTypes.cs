namespace NetEvolve.Schemas.Xsd.Components;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The built-in types of a version: <c>anyType</c> plus every datatype of the Xml package registry. They are created once
/// per version and shared by every registry, because they are immutable.
/// </summary>
internal static class XsdBuiltInTypes
{
    private static readonly Lazy<IReadOnlyList<IXsdComponent>> V10 = new(static () => Create(XsdVersion.V10));
    private static readonly Lazy<IReadOnlyList<IXsdComponent>> V11 = new(static () => Create(XsdVersion.V11));

    private static readonly Lazy<IReadOnlyList<IXsdComponent>> UnboundedV10 = new(static () =>
        CreateUnbounded(XsdVersion.V10)
    );
    private static readonly Lazy<IReadOnlyList<IXsdComponent>> UnboundedV11 = new(static () =>
        CreateUnbounded(XsdVersion.V11)
    );

    /// <summary>Gets the built-in types of a version; the same list on every call.</summary>
    /// <param name="version">The XSD version.</param>
    /// <param name="unboundedTemporal">Whether the date, time, and duration types are over the big value types.</param>
    /// <returns>The types, base types before the types derived from them.</returns>
    internal static IReadOnlyList<IXsdComponent> For(XsdVersion version, bool unboundedTemporal = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        if (unboundedTemporal)
        {
            return version == XsdVersion.V10 ? UnboundedV10.Value : UnboundedV11.Value;
        }

        return version == XsdVersion.V10 ? V10.Value : V11.Value;
    }

    /// <summary>Registers the built-in types of a version.</summary>
    /// <param name="registry">The registry.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="unboundedTemporal">Whether the date, time, and duration types are over the big value types.</param>
    internal static void Register(IComponentRegistry registry, XsdVersion version, bool unboundedTemporal = false)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var types = For(version, unboundedTemporal);
        for (var i = 0; i < types.Count; i++)
        {
            registry.Add(types[i]);
        }
    }

    // The other types stay the same instances, so reference comparisons with anySimpleType and anyAtomicType hold.
    private static List<IXsdComponent> CreateUnbounded(XsdVersion version)
    {
        var registry = BuiltInDatatypes.For(version, unboundedTemporal: true);
        var replaced = new Dictionary<IXsdComponent, XsdBuiltInType>();
        var all = new List<IXsdComponent>(For(version));
        for (var i = 0; i < all.Count; i++)
        {
            if (
                all[i] is XsdBuiltInType { Kind: XsdComponentKind.SimpleType } type
                && registry.TryGet(type.Name.LocalName, out var descriptor)
                && descriptor is IDatatypeDescriptor<XsdBigDateTime> or IDatatypeDescriptor<XsdBigDuration>
            )
            {
                // Base types come first, so a derived type finds its replaced base.
                var baseType = replaced.TryGetValue(type.BaseType!, out var big) ? big : type.BaseType!;
                var replacement = new XsdBuiltInType(
                    XsdComponentKind.SimpleType,
                    type.Name.LocalName,
                    descriptor,
                    baseType
                );
                replaced.Add(type, replacement);
                all[i] = replacement;
            }
        }

        return all;
    }

    private static List<IXsdComponent> Create(XsdVersion version)
    {
        var registry = BuiltInDatatypes.For(version);
        var anyType = ComplexTypeDefinition.AnyType;
        var anySimpleDescriptor = registry.Get("anySimpleType");
        var anySimpleType = new XsdBuiltInType(
            XsdComponentKind.SimpleType,
            "anySimpleType",
            anySimpleDescriptor,
            anyType
        );
        var byName = new Dictionary<string, XsdBuiltInType>(StringComparer.Ordinal)
        {
            ["anySimpleType"] = anySimpleType,
        };
        var all = new List<IXsdComponent> { anyType, anySimpleType };
        foreach (var descriptor in registry.All)
        {
            // The datatype contract leaves the base of a primitive type empty; every simple type derives from anySimpleType.
            var baseType =
                descriptor.BaseType is not null && byName.TryGetValue(descriptor.BaseType.Name, out var found)
                    ? found
                    : anySimpleType;
            if (byName.ContainsKey(descriptor.Name))
            {
                continue;
            }

            var type = new XsdBuiltInType(XsdComponentKind.SimpleType, descriptor.Name, descriptor, baseType);
            byName.Add(descriptor.Name, type);
            all.Add(type);
        }

        return all;
    }
}
