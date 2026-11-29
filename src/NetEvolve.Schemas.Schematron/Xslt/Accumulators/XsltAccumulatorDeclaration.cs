namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The compiled form of an <c>xsl:accumulator</c> declaration: it carries the component and produces no output.</summary>
internal sealed class XsltAccumulatorDeclaration : XsltExecutable
{
    internal XsltAccumulatorDeclaration(XsltAccumulatorComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        Component = component;
    }

    /// <summary>Gets the accumulator.</summary>
    internal XsltAccumulatorComponent Component { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
