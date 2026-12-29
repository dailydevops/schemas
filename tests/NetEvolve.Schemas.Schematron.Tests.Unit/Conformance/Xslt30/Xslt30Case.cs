namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;
using System.Xml.Linq;

/// <summary>One test case of the suite with its environment resolved.</summary>
internal sealed class Xslt30Case
{
    /// <summary>Gets the stable id, <c>&lt;test set&gt;/&lt;case name&gt;</c>.</summary>
    public string Id => $"{TestSet}/{Name}";

    public string TestSet { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the absolute path of the principal stylesheet, or <see langword="null"/>.</summary>
    public string? StylesheetFile { get; init; }

    /// <summary>Gets the packages of the case; the runner of this suite has no package resolver, so such a case does not pass.</summary>
    public IReadOnlyList<string> Packages { get; init; } = [];

    public string? InitialTemplate { get; init; }

    public string? InitialMode { get; init; }

    /// <summary>Gets the namespaces in scope of the initial call, by prefix.</summary>
    public IReadOnlyDictionary<string, string> Namespaces { get; init; } = new Dictionary<string, string>();

    public IReadOnlyList<Xslt30Param> Params { get; init; } = [];

    /// <summary>Gets the document of the global context item, or <see langword="null"/>.</summary>
    public Xslt30Source? ContextSource { get; init; }

    public IReadOnlyList<Xslt30Dependency> Dependencies { get; init; } = [];

    /// <summary>Gets the <c>result</c> element with the assertions.</summary>
    public XElement? Expectation { get; init; }
}
