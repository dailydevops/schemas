namespace NetEvolve.Schemas.Xsd.TypeAlternatives;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;

internal sealed partial class TypeTable : IXsdTypeTable
{
    private IXsdTypeAlternative? _implicitDefault;

    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.TypeTable;

    XPathQName IXsdSchemaComponent.Name => default;

    DocumentLocation IXsdSchemaComponent.Location =>
        Default?.Location ?? (_alternatives.Length > 0 ? _alternatives[0].Location : default);

    IReadOnlyList<IXsdTypeAlternative> IXsdTypeTable.Alternatives => _alternatives;

    // Without an alternative that has no test, the default type definition is the type of the element itself (Structures 3.12.1); the table
    // does not know its element, so the view stands for it with xs:anyType.
    IXsdTypeAlternative IXsdTypeTable.DefaultTypeDefinition =>
        Default ?? _implicitDefault ?? (_implicitDefault = new AnyTypeAlternative());

    private sealed class AnyTypeAlternative : IXsdTypeAlternative
    {
        public XsdSchemaComponentKind Kind => XsdSchemaComponentKind.TypeAlternative;

        public XPathQName Name => default;

        public DocumentLocation Location => default;

        public string? Test => null;

        public IXsdTypeDefinition TypeDefinition => ComplexTypeDefinition.AnyType;
    }
}
