namespace NetEvolve.Schemas.Xsd.SimpleTypes.Checks;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xsd.SchemaDocuments;

/// <summary>
/// Resolves the value of an <c>enumeration</c> facet of <c>QName</c> or <c>NOTATION</c> with the namespace declarations in scope at the
/// facet element (Datatypes 1.0, 3.2.18 and 3.2.19), so that the listed names are compared by expanded name.
/// </summary>
/// <remarks>
/// Limitation: an unprefixed value takes the default namespace declaration in scope, as the datatype defines it; the chameleon rule of
/// component references does not apply to the value of a facet.
/// </remarks>
internal static class QNameLiteral
{
    /// <summary>Resolves the lexical value of a facet declaration.</summary>
    /// <param name="declaration">The facet declaration.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="ignoreDefaultNamespace"><see langword="true"/> to leave an unprefixed value in no namespace (switch <c>EnumerateUnprefixedQNameWithoutNamespace</c>).</param>
    /// <returns><see langword="false"/> when the declaration has no element, or the value is malformed or has an unbound prefix.</returns>
    internal static bool TryResolve(
        in FacetDeclaration declaration,
        out XsdQName name,
        bool ignoreDefaultNamespace = false
    )
    {
        name = default;
        if (declaration.Node is not { } node)
        {
            return false;
        }

        // The whitespace facet of QName and NOTATION is collapse; a name holds no inner whitespace.
        var parsed = XsdQName.Parse(
            declaration.Value.Trim(' ', '\t', '\r', '\n').AsSpan(),
            new NodeContext(node, ignoreDefaultNamespace)
        );
        if (parsed.Error != DatatypeError.None)
        {
            return false;
        }

        name = parsed.Value;
        return true;
    }

    private sealed class NodeContext(SchemaSyntaxNode node, bool ignoreDefaultNamespace) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            if (ignoreDefaultNamespace && prefix.IsEmpty)
            {
                namespaceName = null;
                return false;
            }

            var found = node.TryResolvePrefix(prefix.ToString(), out var uri);
            namespaceName = uri;
            return found;
        }
    }
}
