namespace NetEvolve.Schemas.XQuery.Errors;

using System.Runtime.InteropServices;

/// <summary>One entry of the catalog: a code and what it reports.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XQueryErrorEntry
{
    /// <summary>Initializes a new instance of the <see cref="XQueryErrorEntry"/> struct.</summary>
    /// <param name="code">The error code, such as <c>XQST0031</c>.</param>
    /// <param name="description">A short description after XQuery 1.0, appendix F.</param>
    public XQueryErrorEntry(string code, string description)
    {
        Code = code;
        Description = description;
    }

    /// <summary>Gets the error code, such as <c>XQST0031</c>.</summary>
    public string Code { get; }

    /// <summary>Gets a short description after XQuery 1.0, appendix F.</summary>
    public string Description { get; }
}
