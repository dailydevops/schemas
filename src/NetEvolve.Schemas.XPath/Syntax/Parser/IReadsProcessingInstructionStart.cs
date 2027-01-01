namespace NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// Implemented by a host language front end whose grammar reads <c>&lt;?</c> as the start of a processing instruction constructor wherever it
/// occurs (XQuery 4.0): the parser then reports XPST0003 for <c>&lt;?</c> after an operand instead of reading a comparison with a lookup.
/// </summary>
internal interface IReadsProcessingInstructionStart
{
    /// <summary>Gets a value indicating whether the host language level reads <c>&lt;?</c> as a processing instruction start after an operand.</summary>
    bool ReadsProcessingInstructionStart { get; }
}
