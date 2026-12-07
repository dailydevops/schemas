namespace NetEvolve.Schemas.Schematron.Parsing.Core;

/// <summary>The place an included document replaces; it decides which root elements the document may have.</summary>
internal enum FragmentTarget
{
    /// <summary>An <c>include</c> in <c>schema</c> or <c>library</c>: a <c>library</c>, <c>pattern</c>, <see langword="group"/>, <c>ns</c>, <c>phase</c>, <see langword="let"/>, <c>param</c>, <c>p</c>, <c>title</c>, <c>diagnostics</c>, <c>properties</c>, or <c>rules</c> root.</summary>
    Container = 0,

    /// <summary>An <c>include</c> in <c>library</c>: as <see cref="Container"/>, but <c>ns</c> and <c>phase</c> are not allowed.</summary>
    LibraryContainer,

    /// <summary>An <c>include</c> in <c>pattern</c> or <see langword="group"/>: a <c>rule</c>, <c>title</c>, <c>p</c>, <c>param</c>, or <see langword="let"/> root.</summary>
    Pattern,

    /// <summary>An <c>include</c> in <c>rule</c>: an <c>assert</c>, <c>report</c>, <c>p</c>, <c>title</c>, or <see langword="let"/> root.</summary>
    Rule,

    /// <summary>An <c>include</c> in <c>diagnostics</c>: a <c>diagnostic</c> root.</summary>
    Diagnostics,

    /// <summary>An <c>include</c> in <c>phase</c>: a <c>p</c>, <see langword="let"/>, or <c>active</c> root.</summary>
    Phase,

    /// <summary>
    /// An <c>extends</c> with <c>href</c>: a <c>library</c> or a <c>rule</c> root. The asymmetry is deliberate: a whole document
    /// may have any rule as its root (abstract or not; its own <c>extends</c> are followed), while a fragment identifier must
    /// select an abstract rule (#575).
    /// </summary>
    LibraryOrRule,
}
