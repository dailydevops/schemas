namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled XSLT content of one part of a property (#855). The message builder holds it without knowing what it is and hands it back to
/// <see cref="IEmbeddedContent.TryRunPropertyContent"/>, so the evaluation stays free of the XSLT folders.
/// </summary>
internal interface IPropertyContent
{
    /// <summary>Gets the slots of the scope of the rule that the content reads; the run binds them before the content starts.</summary>
    int[] ReferencedSlots { get; }
}
