namespace NetEvolve.Schemas.XPath.Functions.Delta3;

/// <summary>The output methods of <c>fn:serialize</c> (XSLT and XQuery Serialization 3.1).</summary>
internal enum SerializationMethod
{
    /// <summary>The xml method.</summary>
    Xml,

    /// <summary>The text method.</summary>
    Text,

    /// <summary>The xhtml method.</summary>
    Xhtml,

    /// <summary>The html method.</summary>
    Html,

    /// <summary>The json method.</summary>
    Json,

    /// <summary>The adaptive method.</summary>
    Adaptive,

    /// <summary>The csv method (Serialization 4.0).</summary>
    Csv,
}
