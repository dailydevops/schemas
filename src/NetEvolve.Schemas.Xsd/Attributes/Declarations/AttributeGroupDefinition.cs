namespace NetEvolve.Schemas.Xsd.Attributes.Declarations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// An attribute group definition (Structures section 3.6). References to nested groups stay by name until
/// <see cref="Resolve"/> runs once; it flattens the uses, reports cycles and duplicate uses, and intersects the wildcards of the
/// nested groups in document order and then the own wildcard through <see cref="IWildcard.Intersect"/>.
/// </summary>
internal sealed partial class AttributeGroupDefinition : IXsdComponent
{
    private readonly AttributeGroupReference[] _references;
    private readonly IWildcard? _ownWildcard;
    private ResolveState _state;
    private AttributeUse[] _uses;

    private AttributeGroupDefinition(
        XPathQName name,
        DocumentLocation location,
        AttributeUse[] uses,
        AttributeGroupReference[] references,
        IWildcard? wildcard
    )
    {
        Name = name;
        Location = location;
        _uses = uses;
        _references = references;
        _ownWildcard = wildcard;
        AttributeWildcard = wildcard;
    }

    private enum ResolveState
    {
        Unresolved = 0,
        Resolving = 1,
        Resolved = 2,
    }

    /// <inheritdoc />
    public XsdComponentKind Kind => XsdComponentKind.AttributeGroup;

    /// <inheritdoc />
    public XPathQName Name { get; }

    /// <inheritdoc />
    public DocumentLocation Location { get; }

    /// <summary>Gets the uses: the direct ones, and after <see cref="Resolve"/> those of the nested groups, in document order.</summary>
    public IReadOnlyList<AttributeUse> Uses => _uses;

    /// <summary>Gets the attribute wildcard, complete after <see cref="Resolve"/>; <see langword="null"/> for none.</summary>
    public IWildcard? AttributeWildcard { get; private set; }

    /// <summary>Defines a group with unresolved references.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="location">The location of the definition.</param>
    /// <param name="uses">The direct uses in document order.</param>
    /// <param name="references">The nested group references in document order.</param>
    /// <param name="wildcard">The own attribute wildcard, <see langword="null"/> for none.</param>
    /// <returns>The definition.</returns>
    internal static AttributeGroupDefinition Create(
        XPathQName name,
        DocumentLocation location,
        IReadOnlyList<AttributeUse> uses,
        IReadOnlyList<AttributeGroupReference> references,
        IWildcard? wildcard
    )
    {
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(references);

        var directUses = new AttributeUse[uses.Count];
        for (var i = 0; i < directUses.Length; i++)
        {
            directUses[i] = uses[i];
        }

        var nested = new AttributeGroupReference[references.Count];
        for (var i = 0; i < nested.Length; i++)
        {
            nested[i] = references[i];
        }

        return new(name, location, directUses, nested, wildcard);
    }

    /// <summary>Resolves the nested references of this group, and of the groups it reaches, exactly once.</summary>
    /// <param name="registry">The registry that holds the groups.</param>
    /// <param name="reporter">The reporter for unresolved references, cycles, duplicate uses, and wildcard intersections.</param>
    /// <param name="version">The XSD version; a cycle of attribute group references is an error in XSD 1.0 only.</param>
    internal void Resolve(IComponentRegistry registry, XsdIssueReporter reporter, XsdVersion version) =>
        ResolveAt(registry, reporter, version, 1);

    // The depth is the length of the chain of references that is on the call stack; past the ceiling the group keeps its direct uses.
    private void ResolveAt(IComponentRegistry registry, XsdIssueReporter reporter, XsdVersion version, int depth)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(reporter);

        if (_state != ResolveState.Unresolved)
        {
            return;
        }

        if (depth > NestingLimit.MaxDepth)
        {
            NestingLimit.Report(reporter, Location);
            _state = ResolveState.Resolved;
            return;
        }

        if (version >= XsdVersion.V11)
        {
            // Structures 1.1, 3.6.2.1: "Circular reference is not disallowed." A cycle maps to components that all reflect
            // every attribute and wildcard of the cycle, so the groups are resolved by strongly connected component.
            Visit(this, registry, reporter, [], [], depth);
            return;
        }

        _state = ResolveState.Resolving;

        var all = new List<AttributeUse>(_uses.Length);
        var declarations = new Dictionary<XPathQName, AttributeDeclaration>();
        AddUses(_uses, all, declarations, reporter, direct: true);

        IWildcard? wildcard = null;
        var failed = false;
        for (var i = 0; i < _references.Length; i++)
        {
            var reference = _references[i];
            if (
                !registry.TryGet(XsdComponentKind.AttributeGroup, reference.Name, out var component)
                || component is not AttributeGroupDefinition nested
            )
            {
                reporter.Report(
                    XsdRuleCodes.SrcResolve,
                    reference.Location,
                    "The referenced attribute group is not declared."
                );
                continue;
            }

            if (nested._state == ResolveState.Resolving)
            {
                reporter.Report(
                    XsdRuleCodes.SrcAttributeGroup,
                    reference.Location,
                    "The attribute group reference is circular."
                );
                continue;
            }

            nested.ResolveAt(registry, reporter, version, depth + 1);
            AddUses(nested._uses, all, declarations, reporter, direct: false);
            Intersect(ref wildcard, ref failed, nested.AttributeWildcard, reporter);
        }

        Intersect(ref wildcard, ref failed, _ownWildcard, reporter);

        _uses = all.ToArray();
        AttributeWildcard = wildcard;
        _state = ResolveState.Resolved;
    }

    // Tarjan over the reference graph: walk[group] holds the index, the low link, and whether the group is on the stack. A group that
    // is resolved already is a leaf of the walk.
    private static void Visit(
        AttributeGroupDefinition group,
        IComponentRegistry registry,
        XsdIssueReporter reporter,
        Dictionary<AttributeGroupDefinition, int[]> walk,
        List<AttributeGroupDefinition> stack,
        int depth
    )
    {
        var entry = new[] { walk.Count, walk.Count, 1 };
        walk[group] = entry;
        stack.Add(group);
        for (var i = 0; i < group._references.Length; i++)
        {
            if (
                !registry.TryGet(XsdComponentKind.AttributeGroup, group._references[i].Name, out var component)
                || component is not AttributeGroupDefinition nested
                || nested._state == ResolveState.Resolved
            )
            {
                continue;
            }

            if (!walk.TryGetValue(nested, out var other))
            {
                if (depth >= NestingLimit.MaxDepth)
                {
                    NestingLimit.Report(reporter, nested.Location);
                    nested._state = ResolveState.Resolved;
                    continue;
                }

                Visit(nested, registry, reporter, walk, stack, depth + 1);
                entry[1] = Math.Min(entry[1], walk[nested][1]);
            }
            else if (other[2] == 1)
            {
                entry[1] = Math.Min(entry[1], other[0]);
            }
        }

        if (entry[1] != entry[0])
        {
            return;
        }

        var start = stack.IndexOf(group);
        var members = stack.GetRange(start, stack.Count - start);
        stack.RemoveRange(start, stack.Count - start);
        for (var i = 0; i < members.Count; i++)
        {
            walk[members[i]][2] = 0;
        }

        Complete(members, registry, reporter);
    }

    // The uses and the wildcard of a component: those of its members, and of the groups outside it that the members reach.
    private static void Complete(
        List<AttributeGroupDefinition> members,
        IComponentRegistry registry,
        XsdIssueReporter reporter
    )
    {
        var all = new List<AttributeUse>();
        var declarations = new Dictionary<XPathQName, AttributeDeclaration>();
        IWildcard? wildcard = null;
        var failed = false;
        for (var m = 0; m < members.Count; m++)
        {
            var member = members[m];
            var own = new List<AttributeUse>(member._uses.Length);
            AddUses(member._uses, own, [], reporter, direct: true);
            AddUses(own.ToArray(), all, declarations, reporter, direct: false);
            for (var i = 0; i < member._references.Length; i++)
            {
                var reference = member._references[i];
                if (
                    !registry.TryGet(XsdComponentKind.AttributeGroup, reference.Name, out var component)
                    || component is not AttributeGroupDefinition nested
                )
                {
                    reporter.Report(
                        XsdRuleCodes.SrcResolve,
                        reference.Location,
                        "The referenced attribute group is not declared."
                    );
                    continue;
                }

                if (members.Contains(nested))
                {
                    continue;
                }

                AddUses(nested._uses, all, declarations, reporter, direct: false);
                member.Intersect(ref wildcard, ref failed, nested.AttributeWildcard, reporter);
            }

            member.Intersect(ref wildcard, ref failed, member._ownWildcard, reporter);
        }

        var uses = all.ToArray();
        for (var m = 0; m < members.Count; m++)
        {
            members[m]._uses = uses;
            members[m].AttributeWildcard = wildcard;
            members[m]._state = ResolveState.Resolved;
        }
    }

    private static void AddUses(
        AttributeUse[] source,
        List<AttributeUse> all,
        Dictionary<XPathQName, AttributeDeclaration> declarations,
        XsdIssueReporter reporter,
        bool direct
    )
    {
        for (var i = 0; i < source.Length; i++)
        {
            var use = source[i];
            if (!declarations.TryGetValue(use.Name, out var existing))
            {
                declarations.Add(use.Name, use.Declaration);
                all.Add(use);
            }
            else if (direct || !ReferenceEquals(existing, use.Declaration))
            {
                reporter.Report(
                    XsdRuleCodes.AgPropsCorrect,
                    use.Location,
                    "Two attribute uses have the same name and target namespace."
                );
            }
        }
    }

    private void Intersect(ref IWildcard? wildcard, ref bool failed, IWildcard? next, XsdIssueReporter reporter)
    {
        if (next is null || failed)
        {
            return;
        }

        if (wildcard is null)
        {
            wildcard = next;
            return;
        }

        wildcard = wildcard.Intersect(next);
        if (wildcard is null)
        {
            reporter.Report(
                XsdRuleCodes.CosAwIntersect,
                Location,
                "The attribute wildcards of the group have no expressible intersection."
            );
            failed = true;
        }
    }
}
