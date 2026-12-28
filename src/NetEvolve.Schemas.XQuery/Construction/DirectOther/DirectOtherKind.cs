namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

/// <summary>The kind of a direct comment or processing instruction constructor.</summary>
internal enum DirectOtherKind
{
    /// <summary>A direct comment constructor, <c>&lt;!-- ... --&gt;</c>.</summary>
    Comment,

    /// <summary>A direct processing instruction constructor, <c>&lt;?target content?&gt;</c>.</summary>
    ProcessingInstruction,
}
