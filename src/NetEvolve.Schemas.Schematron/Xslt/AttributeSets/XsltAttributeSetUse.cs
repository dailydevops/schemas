namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The compile step of the instructions that name attribute sets: <c>xsl:element</c>, <c>xsl:copy</c>, and the literal result element (#34).</summary>
internal static class XsltAttributeSetUse
{
    /// <summary>Expands the value of a <c>use-attribute-sets</c> attribute into the attributes that the instruction runs first.</summary>
    /// <param name="context">The compile context of the instruction; it gives the sets and receives the problems.</param>
    /// <param name="value">The value of the attribute, or <see langword="null"/> when the instruction has none.</param>
    /// <param name="attributes">The compiled attributes, or <see langword="null"/> when there are none to run.</param>
    /// <param name="slotEnd">The first slot above every slot the attributes use.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryCompile(
        XsltCompileContext context,
        string? value,
        out XsltExecutable? attributes,
        out int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        attributes = null;
        var names = new List<string>(context.Scope.VariableNames);
        slotEnd = names.Count;
        if (value is null)
        {
            return true;
        }

        var sets = context.AttributeSets ?? XsltAttributeSets.Empty;
        var ok = sets.TryCompile(context.Element, value, names, context.Problems, null, out var body);
        slotEnd = names.Count;
        attributes = ok ? body : null;
        return ok;
    }
}
