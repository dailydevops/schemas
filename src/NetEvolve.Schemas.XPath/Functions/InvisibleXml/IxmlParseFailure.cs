namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The input does not conform to the grammar; the position is the offset (in code points) where the parse stopped.</summary>
#pragma warning disable CA1032, CA1064, RCS1194 // Internal control-flow exception that never leaves the processor.
internal sealed class IxmlParseFailure(int position, string message) : Exception(message)
{
    internal int Position { get; } = position;
}
#pragma warning restore CA1032, CA1064, RCS1194
