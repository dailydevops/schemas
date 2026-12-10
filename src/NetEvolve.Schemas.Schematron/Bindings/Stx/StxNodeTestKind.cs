namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>The kind of node test of a step of an STX pattern.</summary>
internal enum StxNodeTestKind
{
    /// <summary>A name test, <c>local</c> or <c>prefix:local</c>.</summary>
    Name,

    /// <summary>The wildcard <c>*</c>.</summary>
    AnyName,

    /// <summary>The wildcard <c>prefix:*</c>.</summary>
    AnyLocalName,

    /// <summary>The wildcard <c>*:local</c>.</summary>
    AnyPrefix,

    /// <summary>The kind test <c>node()</c>.</summary>
    Node,

    /// <summary>The kind test <c>text()</c>.</summary>
    Text,

    /// <summary>The kind test <c>cdata()</c>.</summary>
    Cdata,

    /// <summary>The kind test <c>comment()</c>.</summary>
    Comment,

    /// <summary>The kind test <c>processing-instruction()</c>, with an optional target.</summary>
    ProcessingInstruction,
}
