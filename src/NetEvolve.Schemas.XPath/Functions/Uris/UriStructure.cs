namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System.Collections.Generic;

/// <summary>The fields of the <c>uri-structure-record</c> (Functions and Operators 4.0); a field that is not present is <see langword="null"/>.</summary>
internal sealed class UriStructure
{
    /// <summary>Gets or sets the original string.</summary>
    internal string? Uri { get; set; }

    /// <summary>Gets or sets the scheme.</summary>
    internal string? Scheme { get; set; }

    /// <summary>Gets or sets whether the URI is absolute.</summary>
    internal bool? Absolute { get; set; }

    /// <summary>Gets or sets whether the URI is hierarchical.</summary>
    internal bool? Hierarchical { get; set; }

    /// <summary>Gets or sets the authority.</summary>
    internal string? Authority { get; set; }

    /// <summary>Gets or sets the user information.</summary>
    internal string? Userinfo { get; set; }

    /// <summary>Gets or sets the host.</summary>
    internal string? Host { get; set; }

    /// <summary>Gets or sets the port as its decimal digits.</summary>
    internal string? Port { get; set; }

    /// <summary>Gets or sets the path.</summary>
    internal string? Path { get; set; }

    /// <summary>Gets or sets the query.</summary>
    internal string? Query { get; set; }

    /// <summary>Gets or sets the fragment.</summary>
    internal string? Fragment { get; set; }

    /// <summary>Gets or sets the decoded path segments.</summary>
    internal IReadOnlyList<string> PathSegments { get; set; } = [];

    /// <summary>Gets or sets the decoded query parameters in the order of their first key; <see langword="null"/> when there is no query.</summary>
    internal List<KeyValuePair<string, List<string>>>? QueryParameters { get; set; }

    /// <summary>Gets or sets the file path.</summary>
    internal string? Filepath { get; set; }
}
