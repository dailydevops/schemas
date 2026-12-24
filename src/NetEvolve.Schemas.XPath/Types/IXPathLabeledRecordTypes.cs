namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The in-scope labeled record types of a static context (XPath 4.0, Record Types): XPath has no syntax to declare one, so a host language
/// populates the table. A name must always resolve to the same <see cref="LabeledRecordType"/> instance, because the identity of the
/// declaration is the identity of the type.
/// </summary>
internal interface IXPathLabeledRecordTypes
{
    /// <summary>Looks a labeled record type up.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="type">The type when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is a labeled record type.</returns>
    bool TryGet(XPathQName name, out LabeledRecordType type);
}
