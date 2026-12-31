namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An element declaration of a compiled schema, which also knows a complex declared type. <c>schema-element()</c> matches through it under XPath 4.0;
/// lower versions keep raising XPST0008 for it.
/// </summary>
internal interface IXdmElementDeclaration : IXPathElementDeclaration
{
    /// <summary>Gets a value indicating whether the declared type is a complex type other than <c>xs:anyType</c>.</summary>
    bool HasComplexType { get; }

    /// <summary>Gets a value indicating whether the declared type is a simple type.</summary>
    bool HasSimpleType { get; }

    /// <summary>Gets the handle of an atomic declared type, also of an anonymous one; <see langword="default"/> for any other type.</summary>
    XdmTypeId SimpleHandle { get; }

    /// <summary>Determines whether a node's complex type is the declared type or derived from it.</summary>
    /// <param name="nodeType">The complex type of the node.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    bool AcceptsType(IXdmComplexTypeView nodeType);
}
