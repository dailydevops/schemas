namespace NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// The diagnostic codes a host assigns to the problems of the XInclude engine, so the engine is bound to no code range of its host.
/// </summary>
internal sealed class XIncludeCodes
{
    internal XIncludeCodes(
        DiagnosticCode includeCycle,
        DiagnosticCode moduleInvalid,
        DiagnosticCode unsupported,
        DiagnosticCode attributeInvalid,
        DiagnosticCode attributeMissing,
        DiagnosticCode elementMisplaced,
        DiagnosticCode elementUnknown
    )
    {
        IncludeCycle = includeCycle;
        ModuleInvalid = moduleInvalid;
        Unsupported = unsupported;
        AttributeInvalid = attributeInvalid;
        AttributeMissing = attributeMissing;
        ElementMisplaced = elementMisplaced;
        ElementUnknown = elementUnknown;
    }

    /// <summary>Gets the code of an inclusion cycle.</summary>
    internal DiagnosticCode IncludeCycle { get; }

    /// <summary>Gets the code of an included document that is invalid: not well formed, a bad pointer, or no single top-level element.</summary>
    internal DiagnosticCode ModuleInvalid { get; }

    /// <summary>Gets the code of a construct the engine does not support, a fragment identifier in <c>href</c>.</summary>
    internal DiagnosticCode Unsupported { get; }

    /// <summary>Gets the code of an attribute with an invalid value.</summary>
    internal DiagnosticCode AttributeInvalid { get; }

    /// <summary>Gets the code of a missing required attribute.</summary>
    internal DiagnosticCode AttributeMissing { get; }

    /// <summary>Gets the code of an element of the XInclude namespace in a wrong place.</summary>
    internal DiagnosticCode ElementMisplaced { get; }

    /// <summary>Gets the code of an unknown element of the XInclude namespace.</summary>
    internal DiagnosticCode ElementUnknown { get; }
}
