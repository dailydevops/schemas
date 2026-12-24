namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// Marks an XSLT instruction that the XSLT 4.0 draft adds: only the <c>xslt4</c> binding resolves it; under any other binding the
/// element is as unknown as before (not supported, or replaced by its <c>xsl:fallback</c>).
/// </summary>
internal interface IXsltXslt4Instruction : IXsltInstruction;
