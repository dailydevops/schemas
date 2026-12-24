namespace NetEvolve.Schemas.XQuery.Construction.Direct;

/// <summary>A validated namespace declaration attribute: <c>xmlns</c> has the empty prefix.</summary>
/// <param name="Prefix">The prefix, empty for the default namespace.</param>
/// <param name="Uri">The namespace URI, empty to undeclare the default namespace.</param>
internal readonly record struct DirectNamespaceDeclaration(string Prefix, string Uri);
