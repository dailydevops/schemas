namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A reference to a type of a schema, by its complex view, its name, or its handle.</summary>
internal readonly struct XdmTypeRef
{
    /// <summary>Initializes a new instance of the <see cref="XdmTypeRef"/> struct for a complex type.</summary>
    /// <param name="complex">The complex type.</param>
    public XdmTypeRef(IXdmComplexTypeView complex) => Complex = complex;

    /// <summary>Initializes a new instance of the <see cref="XdmTypeRef"/> struct for a named type of the schema namespace or of the provider.</summary>
    /// <param name="name">The expanded name.</param>
    public XdmTypeRef(XPathQName name) => Name = name;

    /// <summary>Initializes a new instance of the <see cref="XdmTypeRef"/> struct for an anonymous atomic type.</summary>
    /// <param name="id">The handle.</param>
    public XdmTypeRef(XdmTypeId id) => Id = id;

    /// <summary>Gets the complex type, <see langword="null"/> for a reference by name or handle.</summary>
    public IXdmComplexTypeView? Complex { get; }

    /// <summary>Gets the expanded name, <see langword="default"/> for a reference by view or handle.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets the handle, <see langword="default"/> for a reference by view or name.</summary>
    public XdmTypeId Id { get; }
}
