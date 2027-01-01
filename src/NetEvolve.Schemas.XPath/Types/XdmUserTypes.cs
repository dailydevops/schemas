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
/// provider or a type view, so a provider stays collectable. The views of the anonymous types, which have no name to look them up
/// by, are kept per provider instance and collect with it. Limitation: the data of a handle lives for the process, which is a few
/// words per distinct type of every provider instance that was ever compiled against; a host that creates a provider per request
/// should share the provider instead.
/// </para>
/// </remarks>
internal static class XdmUserTypes
{
    /// <summary>The first handle of a user-defined type.</summary>
    internal const int FirstHandle = 1 << 24;

    private const int MaxDerivationDepth = 128;

    /// <summary>The number of anonymous types one provider can register; a further type is not given a handle and keeps its built-in ancestor.</summary>
    internal const int MaxAnonymousTypes = 1 << 16;

    private static readonly object Gate = new();
    private static readonly ConditionalWeakTable<IXPathSchemaProvider, ProviderTypes> ByProvider = new();
    private static Entry[] _entries = new Entry[16];
    private static int _count;

    /// <summary>Gets the number of user-defined type handles that were given out in this process.</summary>
    internal static int RegisteredCount
    {
        get
        {
            lock (Gate)
            {
                return _count;
            }
        }
    }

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

    /// <summary>Registers an anonymous atomic type of a provider, which has no name to resolve it by.</summary>
    /// <param name="provider">The provider that owns the type.</param>
    /// <param name="identity">The object that identifies the type definition; the same object gets the same handle.</param>
    /// <param name="parent">The handle of the base type: a built-in type, or a named or anonymous type of the provider.</param>
    /// <param name="view">The view of the type, which validates a lexical form.</param>
    /// <param name="id">The handle.</param>
    /// <returns><see langword="true"/> when the type has a handle; <see langword="false"/> when <paramref name="parent"/> is not an atomic type or the provider holds <see cref="MaxAnonymousTypes"/> anonymous types already.</returns>
    internal static bool TryRegisterAnonymous(
        IXPathSchemaProvider provider,
        object identity,
        XdmTypeId parent,
        IXPathSchemaType view,
        out XdmTypeId id
    )
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(view);

        id = default;
        lock (Gate)
        {
            var known = ByProvider.GetOrCreateValue(provider);
            if (known.Anonymous.TryGetValue(identity, out id))
            {
                return true;
            }

            if (parent.Value < 1 || !XdmTypes.IsAtomic(parent) || known.Anonymous.Count >= MaxAnonymousTypes)
            {
                return false;
            }

            if (_count == _entries.Length)
            {
                Array.Resize(ref _entries, _entries.Length * 2);
            }

            _entries[_count] = new Entry(default, parent.Value, BuiltInAncestor(parent).Value);
            id = new XdmTypeId(FirstHandle + _count);
            _count++;
            known.Anonymous[identity] = id;
            known.Views[id.Value] = view;
            return true;
        }
    }

    /// <summary>Gets the view of an anonymous type that a provider registered.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="id">The handle.</param>
    /// <param name="view">The view.</param>
    /// <returns><see langword="true"/> when the provider registered the handle.</returns>
    internal static bool TryGetAnonymousView(IXPathSchemaProvider provider, XdmTypeId id, out IXPathSchemaType? view)
    {
        ArgumentNullException.ThrowIfNull(provider);

        view = null;
        lock (Gate)
        {
            return ByProvider.TryGetValue(provider, out var known) && known.Views.TryGetValue(id.Value, out view);
        }
    }

    /// <summary>Determines whether a handle is a user-defined type without a name.</summary>
    /// <param name="id">The handle.</param>
    /// <returns><see langword="true"/> for an anonymous type.</returns>
    internal static bool IsAnonymous(XdmTypeId id) => TryGet(id.Value, out var entry) && entry.Name == default;

    /// <summary>Gets the nearest type that has a name: the type itself, or the closest named ancestor of an anonymous type.</summary>
    /// <param name="id">The handle.</param>
    /// <returns>The handle of a built-in or named type.</returns>
    internal static XdmTypeId NearestNamed(XdmTypeId id)
    {
        while (TryGet(id.Value, out var entry) && entry.Name == default)
        {
            id = new XdmTypeId(entry.Parent);
        }

        return id;
    }

    internal static int ParentOf(int handle) => TryGet(handle, out var entry) ? entry.Parent : 0;

    /// <summary>Gets the expanded name of a user-defined type.</summary>
    /// <param name="id">The handle.</param>
    /// <param name="name">The name when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the handle is a user-defined type; the name is <see langword="default"/> for an anonymous type, see <see cref="IsAnonymous"/>.</returns>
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

        var known = ByProvider.GetOrCreateValue(provider).Named;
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

    // The data of one provider instance; the registry methods hold the gate while they read or write it.
    private sealed class ProviderTypes
    {
        public Dictionary<XPathQName, XdmTypeId> Named { get; } = [];

        public Dictionary<object, XdmTypeId> Anonymous { get; } = new(ReferenceIdentityComparer.Instance);

        public Dictionary<int, IXPathSchemaType> Views { get; } = [];
    }

    private readonly struct Entry(XPathQName name, int parent, int builtIn)
    {
        public XPathQName Name { get; } = name;

        public int Parent { get; } = parent;

        public int BuiltIn { get; } = builtIn;
    }
}
