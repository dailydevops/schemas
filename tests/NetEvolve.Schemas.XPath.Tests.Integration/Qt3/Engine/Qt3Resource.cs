namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>A <c>resource</c> element: a file that <c>fn:unparsed-text</c> and its siblings read under a URI.</summary>
/// <param name="File">The absolute path of the file.</param>
/// <param name="Uri">The <c>uri</c> attribute, the URI the tests use.</param>
internal sealed record Qt3Resource(string File, string Uri);
