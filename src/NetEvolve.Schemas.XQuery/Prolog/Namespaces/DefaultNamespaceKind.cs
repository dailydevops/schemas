namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

/// <summary>The component of the static context that a default namespace declaration sets.</summary>
internal enum DefaultNamespaceKind
{
    /// <summary>The default element namespace, which unprefixed element names and types use.</summary>
    Element,

    /// <summary>The default function namespace, which unprefixed function names use.</summary>
    Function,
}
