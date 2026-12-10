namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>A node test of an STX pattern. The prefix is not resolved: the pattern has no namespace context.</summary>
internal sealed class StxNodeTest
{
    internal StxNodeTest(StxNodeTestKind kind, string? prefix, string? localName)
    {
        Kind = kind;
        Prefix = prefix;
        LocalName = localName;
    }

    /// <summary>Gets the kind of the test.</summary>
    internal StxNodeTestKind Kind { get; }

    /// <summary>Gets the prefix of a name test or of <c>prefix:*</c>, otherwise <see langword="null"/>.</summary>
    internal string? Prefix { get; }

    /// <summary>Gets the local name of a name test or of <c>*:local</c>, or the target of a <c>processing-instruction</c> test, otherwise <see langword="null"/>.</summary>
    internal string? LocalName { get; }
}
