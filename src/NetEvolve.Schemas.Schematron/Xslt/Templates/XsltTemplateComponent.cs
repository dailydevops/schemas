namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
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
        decimal? priority = null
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
    }

    /// <summary>Gets the expanded name, or <see langword="null"/> for a template that has only a <see langword="match"/> attribute.</summary>
    internal XPathQName? Name { get; }

    /// <summary>Gets the match pattern, or <see langword="null"/> for a template that has only a <see langword="name"/> attribute.</summary>
    internal CompiledPattern? Match { get; }

    /// <summary>Gets the explicit <see langword="priority"/>, or <see langword="null"/> when the default priority of the matching alternative applies.</summary>
    internal decimal? Priority { get; }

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
