namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The base of the component and timezone extraction functions named after <c>xs:dateTime</c> as XPath 2.0 to 3.1 define them: the
/// argument is an <c>xs:dateTime</c> only. XPath 4.0 replaces them with <see cref="Xpath4ComponentFunction"/>.
/// </summary>
internal abstract class LegacyDateTimeComponentFunction : DateTimeComponentFunction
{
    /// <summary>Initializes a new instance of the <see cref="LegacyDateTimeComponentFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="argumentType"><see cref="XPathItemType.DateTime"/>.</param>
    protected LegacyDateTimeComponentFunction(string localName, XPathItemType argumentType)
        : base(localName, argumentType) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31;
}
