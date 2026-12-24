namespace NetEvolve.Schemas.XPath.Functions.Delta3;

/// <summary>The edition of the serialization parameters that <see cref="SerializationParameters"/> reads.</summary>
internal enum SerializationProfile
{
    /// <summary>XSLT and XQuery Serialization 3.1: the parameters of version 4.0 are ignored.</summary>
    V31,

    /// <summary>XSLT and XQuery Serialization 4.0 (draft): the new parameters and the csv method are read and validated.</summary>
    V40,
}
