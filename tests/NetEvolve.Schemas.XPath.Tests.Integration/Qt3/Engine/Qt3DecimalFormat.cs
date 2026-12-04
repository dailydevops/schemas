namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>A <c>decimal-format</c> of an environment.</summary>
/// <param name="Name">The format name as written, <see langword="null"/> for the unnamed format.</param>
/// <param name="Format">The format; a property the element does not give keeps its default.</param>
internal sealed record Qt3DecimalFormat(string? Name, XPathDecimalFormat Format);
