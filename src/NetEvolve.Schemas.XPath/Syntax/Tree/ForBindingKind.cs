namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The kinds of <see langword="for"/> binding that XPath 4.0 adds to the items of a sequence (ForMemberBinding and ForEntryBinding).</summary>
internal enum ForBindingKind
{
    /// <summary><c>for member $m in $array</c>: the variable takes each member of an array.</summary>
    Member,

    /// <summary><c>for key $k in $map</c>: the variable takes the key of each entry of a map.</summary>
    Key,

    /// <summary><c>for value $v in $map</c>: the variable takes the value of each entry of a map.</summary>
    Value,

    /// <summary><c>for key $k value $v in $map</c>: the variables take the key and the value of each entry of a map.</summary>
    KeyValue,
}
