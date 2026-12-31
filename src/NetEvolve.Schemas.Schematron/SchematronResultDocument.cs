namespace NetEvolve.Schemas.Schematron;

using System;
using System.Diagnostics.CodeAnalysis;

/// <summary>A serialized secondary result document.</summary>
[SuppressMessage(
    "Performance",
    "CA1815",
    Justification = "A document is a one-time hand-over to the writer; no comparison."
)]
public readonly struct SchematronResultDocument
{
    /// <summary>Initializes a new instance of the <see cref="SchematronResultDocument"/> struct.</summary>
    /// <param name="relativePath">The path, relative and <c>/</c>-separated.</param>
    /// <param name="method">The serialization method.</param>
    /// <param name="content">The serialized and encoded content.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="relativePath"/> is empty, rooted, has a scheme, a backslash, a colon, a percent sign, a query, a fragment, a
    /// control character, or a <c>.</c>, <c>..</c>, or empty segment.
    /// </exception>
    public SchematronResultDocument(string relativePath, string method, ReadOnlyMemory<byte> content)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(relativePath);
        ArgumentNullException.ThrowIfNullOrEmpty(method);
        // No ThrowIf* takes a custom reason; ThrowIfNotEqual puts it into the message as the offending value.
        ArgumentOutOfRangeException.ThrowIfNotEqual(ResultDocumentPath.Check(relativePath), null, nameof(relativePath));

        RelativePath = relativePath;
        Method = method;
        Content = content;
    }

    /// <summary>Gets the validated, <c>/</c>-separated path; never rooted.</summary>
    public string RelativePath { get; }

    /// <summary>Gets the serialization method: <c>xml</c>, <c>html</c>, <c>xhtml</c>, <c>text</c>, <c>json</c>, <c>adaptive</c>, or <c>csv</c> (XSLT 4.0).</summary>
    public string Method { get; }

    /// <summary>Gets the serialized and encoded content.</summary>
    public ReadOnlyMemory<byte> Content { get; }
}
