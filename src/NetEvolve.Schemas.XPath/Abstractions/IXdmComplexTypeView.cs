namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A read-only view of a complex type of a schema, for <c>fn:node-type-annotation</c> and <c>fn:schema-type</c>.</summary>
/// <remarks>
/// Internal on purpose: the public <see cref="IXPathSchemaProvider"/> and <see cref="IXPathTypedDocument"/> expose no
/// complex type, and a host that implements them keeps its behavior. A provider or typed document that implements
/// <see cref="IXdmSchemaTypeSource"/> or <see cref="IXdmNodeTypeSource"/> opts in (#3422).
/// </remarks>
internal interface IXdmComplexTypeView
{
    /// <summary>Gets the expanded name of the type, <see langword="default"/> for an anonymous type.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the object that identifies the type definition; two views of the same type share it.</summary>
    object Identity { get; }

    /// <summary>Gets the variety: <c>empty</c>, <c>simple</c>, <c>element-only</c>, or <c>mixed</c>.</summary>
    string Variety { get; }

    /// <summary>Gets the base type, from which this type is derived by restriction or extension.</summary>
    XdmTypeRef BaseType { get; }

    /// <summary>Gets the simple type of the content of a type with the variety <c>simple</c>, absent for every other variety.</summary>
    XdmTypeRef SimpleContentType { get; }
}
