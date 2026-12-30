namespace NetEvolve.Schemas.XQuery.Prolog.Annotations;

/// <summary>Where annotations stand, which decides what they may hold.</summary>
internal enum AnnotationSite
{
    /// <summary>A <c>declare function</c> declaration.</summary>
    Function,

    /// <summary>A <c>declare variable</c> declaration.</summary>
    Variable,

    /// <summary>A <c>declare type</c> or <c>declare record</c> declaration.</summary>
    TypeDeclaration,

    /// <summary>An inline function expression.</summary>
    InlineFunction,

    /// <summary>The annotation assertions of a function test.</summary>
    FunctionTest,
}
