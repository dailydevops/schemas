namespace NetEvolve.Schemas.Xsd.SchemaDocuments;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// Wraps the sink that builds the syntax of a schema document, so that a caller applies a step to the events before the syntax nodes
/// exist (conditional inclusion, XSD 1.1 Part 1, section 4.2.2) without this namespace depending on that step.
/// </summary>
/// <param name="inner">The sink that builds the syntax.</param>
/// <param name="baseUri">The document base URI, or <see langword="null"/>.</param>
/// <param name="reporter">Receives the errors of the step.</param>
/// <returns>The sink that the reader pumps into.</returns>
internal delegate IXmlSink SchemaSinkFilter(IXmlSink inner, string? baseUri, XsdIssueReporter reporter);
