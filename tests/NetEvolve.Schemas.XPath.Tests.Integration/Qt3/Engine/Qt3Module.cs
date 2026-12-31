namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>A <c>module</c> element: the library module of a target namespace that <c>fn:load-xquery-module</c> may load.</summary>
/// <param name="File">The absolute path of the file.</param>
/// <param name="Uri">The <c>uri</c> attribute, the target namespace of the module.</param>
internal sealed record Qt3Module(string File, string Uri);
