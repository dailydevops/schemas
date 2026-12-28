namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A compiled template (XSLT 2.0 sections 6 and 10.1): the optional expanded name, the optional match pattern with its explicit
/// priority, the parameters, and the body. It is immutable and holds no run
/// state, so one component serves every run. Like a function, it owns the slots from <see cref="SlotBase"/> on, above every slot of the
/// schema, phase, pattern, and rule blocks, and a call saves and restores them.
/// </summary>
internal sealed class XsltTemplateComponent
{
    private readonly int[] _referencedSlots;

    internal XsltTemplateComponent(
        XPathQName? name,
        string displayName,
        IReadOnlyList<XsltTemplateParameter> parameters,
        XsltExecutable body,
        int slotBase,
        int slotCount,
        int[] referencedSlots,
        DocumentLocation location,
        XsltTemplateContextItem? contextItem = null,
        CompiledPattern? match = null,
        decimal? priority = null,
        string[]? modes = null,
        XsltSequenceType? resultType = null
    )
    {
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfLessThan(slotBase, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(slotCount, parameters.Count);
        ArgumentNullException.ThrowIfNull(referencedSlots);

        Name = name;
        DisplayName = displayName;
        Parameters = parameters;
        Body = body;
        SlotBase = slotBase;
        SlotCount = slotCount;
        _referencedSlots = referencedSlots;
        Location = location;
        ContextItem = contextItem;
        Match = match;
        Priority = priority;
        Modes = modes;
        ResultType = resultType;
    }

    /// <summary>Gets the expanded name, or <see langword="null"/> for a template that has only a <see langword="match"/> attribute.</summary>
    internal XPathQName? Name { get; }

    /// <summary>
    /// Gets or sets the owner of the declaration: the empty string for the principal module and the modules it includes or imports, and
    /// the system identifier of the package for a template of a used package (DEF-13). The merge of the modules sets it once.
    /// </summary>
    internal string Owner { get; set; } = string.Empty;

    /// <summary>Gets the match pattern, or <see langword="null"/> for a template that has only a <see langword="name"/> attribute.</summary>
    internal CompiledPattern? Match { get; }

    /// <summary>Gets the explicit <see langword="priority"/>, or <see langword="null"/> when the default priority of the matching alternative applies.</summary>
    internal decimal? Priority { get; }

    /// <summary>Gets the mode keys of the <see langword="mode"/> attribute, or <see langword="null"/> for a template of the unnamed mode only.</summary>
    internal string[]? Modes { get; }

    /// <summary>Gets the <see langword="as"/> type of the result, or <see langword="null"/> when the result is not converted.</summary>
    internal XsltSequenceType? ResultType { get; }

    /// <summary>Gets or sets the key of the enclosing <c>xsl:mode</c> that holds the template (XSLT 4.0 draft), or <see langword="null"/> for a template at the top level.</summary>
    internal string? EnclosingMode { get; set; }

    /// <summary>
    /// Gets or sets why the template is not guaranteed to be streamable, <see langword="null"/> when it is (#2509). The analysis of a
    /// streaming build clears it, so a template that was not analyzed is not streamable.
    /// </summary>
    internal string? NotStreamableReason { get; set; } = "the template was not analyzed";

    /// <summary>Gets or sets the modes that the template applies to streamed nodes (#2509).</summary>
    internal IReadOnlyList<string> AppliedModes { get; set; } = [];

    /// <summary>Tells whether the template belongs to a mode.</summary>
    /// <param name="mode">The key of the mode.</param>
    /// <returns><see langword="true"/> when the template lists the mode or <c>#all</c>.</returns>
    internal bool AppliesTo(string mode)
    {
        if (Modes is null)
        {
            return string.Equals(mode, XsltModes.Default, StringComparison.Ordinal);
        }

        foreach (var key in Modes)
        {
            if (
                string.Equals(key, XsltModes.All, StringComparison.Ordinal)
                || string.Equals(key, mode, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the name as written, for messages.</summary>
    internal string DisplayName { get; }

    /// <summary>Gets the parameters in order.</summary>
    internal IReadOnlyList<XsltTemplateParameter> Parameters { get; }

    /// <summary>Gets the compiled sequence constructor.</summary>
    internal XsltExecutable Body { get; }

    /// <summary>Gets the first variable slot of the template.</summary>
    internal int SlotBase { get; }

    /// <summary>Gets the number of slots of the parameters and local variables.</summary>
    internal int SlotCount { get; }

    /// <summary>Gets the schema-level slots the body and the defaults read directly, which the call binds at entry.</summary>
    internal ReadOnlySpan<int> ReferencedSlots => _referencedSlots;

    /// <summary>Gets the <c>xsl:context-item</c> declaration, or <see langword="null"/> when the template has none.</summary>
    internal XsltTemplateContextItem? ContextItem { get; }

    /// <summary>Gets the location of the <c>xsl:template</c> element.</summary>
    internal DocumentLocation Location { get; }
}
