namespace NetEvolve.Schemas.XPath.Abstractions;

using System;

/// <summary>One <c>xsl:import-schema</c> declaration with the schema document that its <c>schema-location</c> resolved to.</summary>
public sealed class SchematronSchemaImportRequest
{
    /// <summary>Initializes a new instance of the <see cref="SchematronSchemaImportRequest"/> class.</summary>
    /// <param name="namespaceName">The <see langword="namespace"/> attribute of the declaration, or <see langword="null"/> when it has none.</param>
    /// <param name="systemId">The absolute system identifier of the schema document.</param>
    /// <param name="content">The bytes of the schema document.</param>
    /// <exception cref="ArgumentNullException"><paramref name="systemId"/> is <see langword="null"/>.</exception>
    public SchematronSchemaImportRequest(string? namespaceName, string systemId, ReadOnlyMemory<byte> content)
    {
        ArgumentNullException.ThrowIfNull(systemId);

        NamespaceName = namespaceName;
        SystemId = systemId;
        Content = content;
    }

    /// <summary>Gets the <see langword="namespace"/> attribute of the declaration, or <see langword="null"/> when it has none.</summary>
    public string? NamespaceName { get; }

    /// <summary>Gets the absolute system identifier of the schema document, also the base URI for its own references.</summary>
    public string SystemId { get; }

    /// <summary>Gets the bytes of the schema document.</summary>
    public ReadOnlyMemory<byte> Content { get; }
}
