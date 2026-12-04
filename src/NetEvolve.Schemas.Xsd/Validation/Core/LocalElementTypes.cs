namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Elements;

/// <summary>
/// The locally declared type of an element name within a complex type (Structures 1.1, 3.4.4.1): the declared type of the element
/// declaration of that name in the content model of the type, else the one of its base type, and so on.
/// </summary>
internal static class LocalElementTypes
{
    /// <summary>Collects the element declarations of a type and of its base types.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The type of each declared name, the nearest declaration first; <see langword="null"/> when no content model declares an element.</returns>
    internal static Dictionary<XPathQName, IXsdComponent>? Collect(ComplexTypeDefinition type)
    {
        Dictionary<XPathQName, IXsdComponent>? types = null;
        HashSet<ModelGroup>? seen = null;
        var current = (IXsdComponent?)type;
        while (current is ComplexTypeDefinition complex && !ReferenceEquals(complex, ComplexTypeDefinition.AnyType))
        {
            if (complex.ContentParticle is { } particle)
            {
                Collect(particle, ref types, ref seen);
            }

            current = complex.BaseType;
        }

        return types;
    }

    private static void Collect(
        Particle particle,
        ref Dictionary<XPathQName, IXsdComponent>? types,
        ref HashSet<ModelGroup>? seen
    )
    {
        var term = particle.Term is ModelGroupDefinition definition ? definition.ModelGroup : particle.Term;
        if (term is ElementDeclaration element)
        {
            types ??= [];
            var elementType = element.TypeDefinition ?? ComplexTypeDefinition.AnyType;
#if NETSTANDARD2_0
            // Dictionary.TryAdd does not exist on netstandard2.0: two lookups instead of one.
            if (!types.ContainsKey(element.Name))
            {
                types[element.Name] = elementType;
            }
#else
            _ = types.TryAdd(element.Name, elementType);
#endif
            return;
        }

        if (term is ModelGroup group && (seen ??= []).Add(group))
        {
            foreach (var member in group.Particles)
            {
                Collect(member, ref types, ref seen);
            }
        }
    }
}
