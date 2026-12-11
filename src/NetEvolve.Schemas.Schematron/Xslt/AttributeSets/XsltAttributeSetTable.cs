namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The <c>xsl:attribute-set</c> declarations of the modules by expanded name (XSLT 2.0 section 7.1, #34). Declarations of one name
/// are kept in ascending import precedence and document order, so that the attributes of a later declaration override those of an
/// earlier one when they are applied in this order. A declaration whose name does not resolve is not in the table; the compile of the
/// declaration reports it.
/// </summary>
internal sealed class XsltAttributeSetTable
{
    private readonly Dictionary<string, List<Entry>> _byName;
    private readonly Dictionary<string, string> _accepted;

    private XsltAttributeSetTable(Dictionary<string, List<Entry>> byName, Dictionary<string, string> accepted)
    {
        _byName = byName;
        _accepted = accepted;
    }

    /// <summary>Builds the table of the declarations of a module set.</summary>
    /// <param name="modules">The linked modules.</param>
    /// <returns>The table.</returns>
    internal static XsltAttributeSetTable Create(XsltModuleSet modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        var byName = new Dictionary<string, List<Entry>>(StringComparer.Ordinal);
        foreach (var declaration in modules.Declarations)
        {
            if (
                XsltElementReader.IsXslt(declaration.Element.Node, "attribute-set")
                && XsltElementReader.TryGetAttribute(declaration.Element, "name", out var name)
                && TryKey(declaration.Element, name, out var key)
            )
            {
                key = OwnerKey(declaration.Owner, key);
                if (!byName.TryGetValue(key, out var entries))
                {
                    entries = [];
                    byName.Add(key, entries);
                }

                entries.Add(
                    new Entry(declaration.Element, declaration.SystemId, declaration.Precedence, declaration.Owner)
                );
            }
        }

        foreach (var entries in byName.Values)
        {
            // The walk order is the document order within one level, so a stable insertion sort by precedence keeps it.
            for (var i = 1; i < entries.Count; i++)
            {
                var entry = entries[i];
                var j = i - 1;
                while (j >= 0 && entries[j].Precedence > entry.Precedence)
                {
                    entries[j + 1] = entries[j];
                    j--;
                }

                entries[j + 1] = entry;
            }
        }

        // The sets that an owner accepted from a used package (#2344): the name under the owner leads to the key under the package that declared it.
        var accepted = new Dictionary<string, string>(StringComparer.Ordinal);
        if (modules.Packages is { } packages)
        {
            foreach (var owner in packages.Owners)
            {
                foreach (var component in packages.ViewOf(owner))
                {
                    if (component.Kind == XsltComponentKind.AttributeSet)
                    {
                        var name = VariableKey.Of(component.Name.NamespaceName, component.Name.LocalName);
                        accepted[OwnerKey(owner, name)] = OwnerKey(component.Owner, name);
                    }
                }
            }
        }

        return new XsltAttributeSetTable(byName, accepted);
    }

    /// <summary>
    /// Gives the key under which a name that an owner writes is held: the set the owner declares, else the set it accepted from a used
    /// package (the owner keeps no set of the same name next to an accepted one, XTSE3050), else the owner's key, which is unknown.
    /// </summary>
    /// <param name="owner">The owner that writes the name; the originals of a package write it like the package.</param>
    /// <param name="key">The key of the expanded name.</param>
    /// <returns>The key under the owner that declares the set.</returns>
    internal string Resolve(string owner, string key)
    {
        var own = OwnerKey(XsltPackageViews.PackageOf(owner), key);
        return !_byName.ContainsKey(own) && _accepted.TryGetValue(own, out var found) ? found : own;
    }

    /// <summary>Gives the key of a set in the name space of its owner: a package sees its own sets, so two packages do not meet.</summary>
    /// <param name="owner">The owner of the declaration, empty for the stylesheet.</param>
    /// <param name="key">The key of the expanded name.</param>
    /// <returns>The key under the owner.</returns>
    internal static string OwnerKey(string owner, string key) => owner.Length == 0 ? key : owner + "\u0001" + key;

    /// <summary>Finds the declarations of a name.</summary>
    /// <param name="key">The key of the expanded name, see <see cref="TryKey"/>.</param>
    /// <param name="entries">The declarations, lowest precedence first.</param>
    /// <returns><see langword="true"/> when the name is declared.</returns>
    internal bool TryGet(string key, out IReadOnlyList<Entry> entries)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_byName.TryGetValue(key, out var found))
        {
            entries = found;
            return true;
        }

        entries = [];
        return false;
    }

    /// <summary>
    /// Expands a QName written in an attribute of an element: an unprefixed name is in no namespace, a prefix is looked up in the
    /// namespaces in scope of the element.
    /// </summary>
    /// <param name="element">The element that holds the name.</param>
    /// <param name="text">The QName as written.</param>
    /// <param name="key">The key of the expanded name.</param>
    /// <returns><see langword="false"/> when the text is not a QName or its prefix is not bound.</returns>
    internal static bool TryKey(XPathNode element, string text, out string key)
    {
        key = string.Empty;
        if (!XsltElementReader.TryParseQName(text, out var prefix, out var local))
        {
            return false;
        }

        var uri = string.Empty;
        if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out uri))
        {
            return false;
        }

        key = VariableKey.Of(uri, local);
        return true;
    }

    /// <summary>One declaration: its element, the module that holds it, and its import precedence.</summary>
    internal sealed class Entry
    {
        internal Entry(XPathNode element, string? systemId, int precedence, string owner)
        {
            Element = element;
            SystemId = systemId;
            Precedence = precedence;
            Owner = owner;
        }

        internal XPathNode Element { get; }

        internal string? SystemId { get; }

        internal int Precedence { get; }

        /// <summary>Gets the owner whose names the declaration writes: its package, empty for the stylesheet.</summary>
        internal string Owner { get; }
    }
}
