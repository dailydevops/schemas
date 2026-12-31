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

/// <summary>The parsing function of the empty grammar: it reads the notation of Invisible XML and returns its XML representation.</summary>
internal sealed class IxmlGrammarParserFunction(bool failOnError) : IxmlParsing(failOnError)
{
    /// <inheritdoc />
    protected override string Parse(string text, XPathEvaluationContext context)
    {
        _ = context;
        try
        {
            var grammar = IxmlTextReader.Read(text);
            return grammar.Rules.Count > 0
                ? IxmlXmlWriter.Write(grammar)
                : throw new IxmlGrammarException("A grammar needs at least one rule", 0);
        }
        catch (IxmlGrammarException failure)
        {
            throw new IxmlParseFailure(failure.Position, failure.Message);
        }
    }
}
