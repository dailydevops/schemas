namespace NetEvolve.Schemas.Schematron;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The collector behind <see cref="ISchematronExtensionRegistry"/>.</summary>
internal sealed class SchematronExtensionRegistry : ISchematronExtensionRegistry
{
    private const string XsltNamespace = "http://www.w3.org/1999/XSL/Transform";
    private const string SchematronNamespace = "http://purl.oclc.org/dsdl/schematron";

    private readonly Dictionary<XPathQName, SchematronExtensionInstruction> _instructions = [];

    /// <summary>Copies the registrations.</summary>
    internal Dictionary<XPathQName, SchematronExtensionInstruction> Snapshot() => new(_instructions);

    /// <inheritdoc />
    public ISchematronExtensionRegistry Add(
        string namespaceName,
        string localName,
        SchematronExtensionInstruction instruction
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(namespaceName);
        ArgumentException.ThrowIfNullOrEmpty(localName);
        ArgumentNullException.ThrowIfNull(instruction);

        ArgumentOutOfRangeException.ThrowIfEqual(namespaceName, XsltNamespace);
        ArgumentOutOfRangeException.ThrowIfEqual(namespaceName, SchematronNamespace);

        _instructions[new XPathQName(namespaceName, localName)] = instruction;
        return this;
    }
}
