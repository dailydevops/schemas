namespace NetEvolve.Schemas.Schematron.Patterns;

/// <summary>The form of an item pattern (XSLT 4.0 draft, section "Patterns", <c>ItemPattern</c>).</summary>
internal enum ItemPatternKind : byte
{
    /// <summary>The context item pattern <c>.</c>.</summary>
    AnyItem = 0,

    /// <summary><c>atomic(T1 | T2)</c>.</summary>
    Atomic = 1,

    /// <summary><c>{...}</c> or <c>map {...}</c>.</summary>
    Map = 2,

    /// <summary><c>array(P)</c>.</summary>
    Array = 3,

    /// <summary><c>record(N)</c>.</summary>
    Record = 4,

    /// <summary><c>jnode(S, P)</c>.</summary>
    JNode = 5,
}
