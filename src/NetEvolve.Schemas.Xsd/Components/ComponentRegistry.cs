namespace NetEvolve.Schemas.Xsd.Components;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// The mutable registry used while components are built: one dictionary per symbol space, keyed by expanded name.
/// <see cref="Freeze"/> ends the build phase and returns the immutable <see cref="XsdSchemaSet"/>.
/// </summary>
/// <remarks>
/// Only named components of a kind that has a symbol space are registered; anonymous components and kinds such as particles
/// are reached through their owners. A duplicate is reported and the first component stays registered.
/// </remarks>
internal sealed class ComponentRegistry : IComponentRegistry
{
    private readonly Dictionary<XPathQName, IXsdComponent>[] _spaces;
    private readonly List<IXsdComponent> _components = [];
    private readonly XsdIssueReporter _reporter;
    private readonly XsdSchemaSet? _parent;
    private bool _isFrozen;

    /// <summary>Initializes a new instance of the <see cref="ComponentRegistry"/> class.</summary>
    /// <param name="reporter">The reporter for the issues of the registry.</param>
    /// <param name="parent">The set whose components the lookups find before the own ones, <see langword="null"/> for none (design #146 DP-22).</param>
    internal ComponentRegistry(XsdIssueReporter reporter, XsdSchemaSet? parent = null)
    {
        ArgumentNullException.ThrowIfNull(reporter);

        _reporter = reporter;
        _parent = parent;
        _spaces = new Dictionary<XPathQName, IXsdComponent>[XsdSymbolSpaces.Count];
        for (var i = 0; i < _spaces.Length; i++)
        {
            _spaces[i] = [];
        }
    }

    /// <inheritdoc />
    public int Count => _components.Count;

    /// <summary>Gets the registered components in registration order.</summary>
    internal IReadOnlyList<IXsdComponent> Components => _components;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The registry is frozen.</exception>
    public void Add(IXsdComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        if (_isFrozen)
        {
            throw new InvalidOperationException("The component registry is frozen.");
        }

        if (!XsdSymbolSpaces.TryOf(component.Kind, out var space) || component.Name.LocalName.Length == 0)
        {
            return;
        }

        var map = _spaces[(int)space];
        if (map.TryGetValue(component.Name, out var first))
        {
            _reporter.Report(
                XsdRuleLookup.SchPropsCorrect,
                component.Location,
                $"The {space} component '{component.Name}' is already declared at {first.Location}.",
                "sch-props-correct.2"
            );
            return;
        }

        map.Add(component.Name, component);
        _components.Add(component);
    }

    /// <inheritdoc />
    public bool TryGet(XsdComponentKind kind, XPathQName name, out IXsdComponent? component)
    {
        if (XsdSymbolSpaces.TryOf(kind, out var space))
        {
            return TryGet(space, name, out component);
        }

        component = null;
        return false;
    }

    /// <inheritdoc />
    public IEnumerable<XPathQName> NamesOf(XsdComponentKind kind)
    {
        if (!XsdSymbolSpaces.TryOf(kind, out var space))
        {
            return [];
        }

        var names = new HashSet<XPathQName>(_spaces[(int)space].Keys);
        if (_parent is not null)
        {
            names.UnionWith(_parent.NamesOf(kind));
        }

        return names;
    }

    /// <summary>Looks a component up in a symbol space.</summary>
    /// <param name="space">The space.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="component">The component when found.</param>
    /// <returns><see langword="true"/> when found.</returns>
    internal bool TryGet(XsdSymbolSpace space, XPathQName name, out IXsdComponent? component)
    {
        if (_parent is not null && _parent.TryGet(space, name, out component))
        {
            return true;
        }

        var found = _spaces[(int)space].TryGetValue(name, out var value);
        component = value;
        return found;
    }

    /// <summary>Gets a value indicating whether the built-in temporal types of the registry are the big ones.</summary>
    internal bool UnboundedTemporal { get; set; }

    /// <summary>Ends the build phase; the registry accepts no further component.</summary>
    /// <param name="version">The XSD version of the set.</param>
    /// <returns>The immutable schema set.</returns>
    internal XsdSchemaSet Freeze(XsdVersion version)
    {
        _isFrozen = true;
        return new XsdSchemaSet(version, _spaces, _components.Count) { UnboundedTemporal = UnboundedTemporal };
    }
}
