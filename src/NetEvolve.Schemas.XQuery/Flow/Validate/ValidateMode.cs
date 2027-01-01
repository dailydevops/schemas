namespace NetEvolve.Schemas.XQuery.Flow.Validate;

/// <summary>The validation mode of a validate expression (XQuery 1.0, section 3.15).</summary>
internal enum ValidateMode
{
    /// <summary>The element needs a top-level element declaration (<c>validate strict</c>, and <c>validate</c> without a mode).</summary>
    Strict,

    /// <summary>The element is assessed when it has a declaration (<c>validate lax</c>).</summary>
    Lax,

    /// <summary>The element is assessed against a named type (<c>validate type T</c>).</summary>
    ByType,
}
