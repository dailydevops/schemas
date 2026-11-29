namespace NetEvolve.Schemas.Schematron.Evaluation.Annotations;

/// <summary>
/// The <c>role</c>, <c>flag</c>, and <c>severity</c> attributes of one assertion, rule, pattern, or group; an attribute the element
/// does not carry is <see langword="null"/>. A rule has no <c>severity</c>, a pattern or group has neither <c>flag</c> nor
/// <c>severity</c>. Immutable and shared by every run.
/// </summary>
internal sealed class CompiledAnnotations
{
    /// <summary>Gets the annotations of an element that carries none of the three attributes.</summary>
    internal static readonly CompiledAnnotations None = new(null, null, null);

    internal CompiledAnnotations(CompiledAnnotation? role, CompiledAnnotation? flags, CompiledAnnotation? severity)
    {
        Role = role;
        Flags = flags;
        Severity = severity;
    }

    internal CompiledAnnotation? Role { get; }

    internal CompiledAnnotation? Flags { get; }

    internal CompiledAnnotation? Severity { get; }
}
