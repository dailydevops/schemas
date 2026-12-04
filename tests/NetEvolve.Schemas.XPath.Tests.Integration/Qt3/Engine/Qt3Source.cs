namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>A <c>source</c> element: a document bound to the context item (<c>.</c>) or to a variable (<c>$name</c>).</summary>
/// <param name="Role">The role, <c>.</c> or <c>$name</c>.</param>
/// <param name="File">The absolute path of the document.</param>
/// <param name="Uri">The <c>uri</c> attribute, the document URI the tests expect; <see langword="null"/> when the source gives none.</param>
internal sealed record Qt3Source(string Role, string File, string? Uri)
{
    /// <summary>Gets the URI the document is loaded from: the <c>uri</c> attribute, or the file URI of the document when there is none.</summary>
    public string DocumentUri => Uri ?? new Uri(File).AbsoluteUri;
}
