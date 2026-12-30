namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The atomic types that a schema provider defines, by handle (DEF-40, #52): the handles of a user-defined type start at
/// <see cref="FirstHandle"/>, far above the built-in table of <see cref="XdmTypes"/>, which falls through to this registry for them.
/// </summary>
/// <remarks>
/// <para>
/// A type has one handle per provider instance and expanded name; the registry holds plain data only (names and handles), never the
/// provider or a type view, so a provider stays collectable. Limitation: the data of a handle lives for the process, which is a few
/// words per distinct type of every provider instance that was ever compiled against; a host that creates a provider per request
/// should share the provider instead.
/// </para>
/// </remarks>
internal static class XdmUserTypes
{
    /// <summary>The first handle of a user-defined type.</summary>
    internal const int FirstHandle = 1 << 24;

    private const int MaxDerivationDepth = 128;

    private static readonly object Gate = new();
    private static readonly ConditionalWeakTable<IXPathSchemaProvider, Dictionary<XPathQName, XdmTypeId>> ByProvider =
        new();
    private static Entry[] _entries = new Entry[16];
    private static int _count;

    /// <summary>Resolves the name of an atomic type that a provider defines; a built-in name is not resolved here.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="id">The handle.</param>
    /// <param name="type">The view the provider gave for the type, kept by the compiled expression for the validation at run time.</param>
    /// <returns><see langword="true"/> when the provider defines an atomic type of that name whose chain of base types ends in a built-in atomic type.</returns>
    internal static bool TryResolve(
        IXPathSchemaProvider provider,
        in XPathQName name,
        out XdmTypeId id,
        out IXPathSchemaType? type
    )
    {
        ArgumentNullException.ThrowIfNull(provider);

        lock (Gate)
        {
            return TryResolveCore(provider, name, 0, out id, out type);
        }
    }

    /// <summary>Gets the built-in type a handle derives from; a built-in handle is returned unchanged.</summary>
    /// <param name="id">The handle.</param>
    /// <returns>The nearest built-in ancestor type of a user-defined handle.</returns>
    internal static XdmTypeId BuiltInAncestor(XdmTypeId id) =>
        id.Value >= FirstHandle && TryGet(id.Value, out var entry) ? new XdmTypeId(entry.BuiltIn) : id;

    internal static int ParentOf(int handle) => TryGet(handle, out var entry) ? entry.Parent : 0;

    /// <summary>Gets the expanded name of a user-defined type.</summary>
    /// <param name="id">The handle.</param>
    /// <param name="name">The name when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the handle is a user-defined type.</returns>
    internal static bool TryGetName(XdmTypeId id, out XPathQName name)
    {
        var found = TryGet(id.Value, out var entry);
        name = entry.Name;
        return found;
    }

    private static bool TryGet(int handle, out Entry entry)
    {
        var index = handle - FirstHandle;
        var entries = Volatile.Read(ref _entries);
        if (index >= 0 && index < entries.Length && entries[index].Parent != 0)
        {
            entry = entries[index];
            return true;
        }

        entry = default;
        return false;
    }

    // The chain of base types is resolved first, so a handle exists only when it derives from a built-in atomic type.
    private static bool TryResolveCore(
        IXPathSchemaProvider provider,
        in XPathQName name,
        int depth,
        out XdmTypeId id,
        out IXPathSchemaType? type
    )
    {
        id = default;
        type = null;
        if (depth > MaxDerivationDepth)
        {
            return false;
        }

        var known = ByProvider.GetOrCreateValue(provider);
        if (!provider.TryGetSimpleType(name, out type) || type is null || type.Variety != XPathSchemaTypeVariety.Atomic)
        {
            type = null;
            return false;
        }

        if (known.TryGetValue(name, out id))
        {
            return true;
        }

        var baseName = type.BaseTypeName;
        int parent;
        int builtIn;
        if (XdmTypes.TryGet(baseName.NamespaceName, baseName.LocalName, out var builtInBase))
        {
            if (!XdmTypes.IsAtomic(builtInBase))
            {
                type = null;
                return false;
            }

            parent = builtIn = builtInBase.Value;
        }
        else if (TryResolveCore(provider, baseName, depth + 1, out var baseId, out _))
        {
            parent = baseId.Value;
            builtIn = BuiltInAncestor(baseId).Value;
        }
        else
        {
            type = null;
            return false;
        }

        // The derivation could have been registered by the recursion through a cycle of the provider; a cycle ends at the depth limit above.
        if (known.TryGetValue(name, out id))
        {
            return true;
        }

        if (_count == _entries.Length)
        {
            Array.Resize(ref _entries, _entries.Length * 2);
        }

        _entries[_count] = new Entry(name, parent, builtIn);
        id = new XdmTypeId(FirstHandle + _count);
        _count++;
        known[name] = id;
        return true;
    }

    private readonly struct Entry(XPathQName name, int parent, int builtIn)
    {
        public XPathQName Name { get; } = name;

        public int Parent { get; } = parent;

        public int BuiltIn { get; } = builtIn;
    }
}
