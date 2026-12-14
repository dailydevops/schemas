#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the XPath integration (design #52, phase 4)

namespace NetEvolve.Schemas.Xsd;

using System;
using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// The XSD implementation of <see cref="ISchematronSchemaImporter"/> (<c>xsl:import-schema</c>, #23): it compiles the imported schema
/// document and hands out its named simple types through <see cref="XsdXPathExtensions.ToXPathSchemaProvider"/>.
/// </summary>
/// <remarks>
/// Limitation: the schema document is compiled alone; an <c>xs:include</c> or <c>xs:import</c> inside it is not fetched, because the
/// importer has no resolver of its own.
/// </remarks>
public sealed class XsdSchemaImporter : ISchematronSchemaImporter
{
    /// <inheritdoc />
    public IXPathSchemaProvider Import(SchematronSchemaImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return SchemaValidator.ForXsd().AddSchema(request.Content, request.SystemId).Build().ToXPathSchemaProvider();
    }
}
