namespace NetEvolve.Schemas.Xml.Contracts;

/// <summary>Tells, once per sink type, whether a struct sink type is an <see cref="XmlAttributeInfoStructSink{TSink}"/>.</summary>
internal static class StructSinkWrapper<TSink>
#if NET9_0_OR_GREATER
    where TSink : allows ref struct
#endif
{
    internal static readonly bool IsWrapper =
        typeof(TSink).IsGenericType && typeof(TSink).GetGenericTypeDefinition() == typeof(XmlAttributeInfoStructSink<>);
}
