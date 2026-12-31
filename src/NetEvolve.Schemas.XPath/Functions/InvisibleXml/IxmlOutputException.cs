namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Text;

/// <summary>The result of a parse cannot be written as well-formed XML: a character, a name, or the shape of the tree is not allowed.</summary>
#pragma warning disable CA1032, CA1064, RCS1194 // Internal control-flow exception that never leaves the processor.
internal sealed class IxmlOutputException(string message) : Exception(message);
#pragma warning restore CA1032, CA1064, RCS1194
