namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The in-scope named item types of a static context (XPath 4.0, <c>in-scope named item types</c>): a host language declares a name for an
/// item type, and the name is then usable wherever an item type may appear. The item type is kept with the static context of its
/// declaration, because its prefixes bind there and not at the place of use.
/// </summary>
internal interface IXPathNamedItemTypes
{
    /// <summary>Looks a named item type up.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="itemType">The item type when the result is <see langword="true"/>.</param>
    /// <param name="declaration">The static context of the declaration, which resolves the names inside <paramref name="itemType"/>.</param>
    /// <returns><see langword="true"/> when the name is a named item type.</returns>
    bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration);
}
