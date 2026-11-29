namespace NetEvolve.Schemas.Schematron.Xslt.Embedding;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled XSLT instruction of one part of a property (#855) and the slots of the scope of its rule that it reads. Immutable and
/// shared by every run.
/// </summary>
internal sealed class XsltPropertyContent : IPropertyContent
{
    internal XsltPropertyContent(XsltExecutable executable, int[] referencedSlots)
    {
        ArgumentNullException.ThrowIfNull(executable);
        ArgumentNullException.ThrowIfNull(referencedSlots);

        Executable = executable;
        ReferencedSlots = referencedSlots;
    }

    /// <summary>Gets the compiled instruction.</summary>
    internal XsltExecutable Executable { get; }

    /// <inheritdoc />
    public int[] ReferencedSlots { get; }
}
