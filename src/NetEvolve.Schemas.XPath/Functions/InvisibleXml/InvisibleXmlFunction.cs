namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:invisible-xml($grammar as (xs:string | element(Q{}ixml))? := (), $options as map(*)? := {}) as fn(xs:string) as item()</c> (Functions
/// and Operators 4.0): compiles an Invisible XML grammar, given as text or as its XML representation, into a function that parses a string.
/// </summary>
/// <remarks>
/// <para>
/// The processor is the library's own: the grammar is lowered to productions and the input is recognized with an Earley parser, so any
/// context-free grammar is accepted, ambiguous and cyclic ones included. The empty grammar yields the parser of the notation itself, whose
/// result is the XML representation of the grammar that the text describes.
/// </para>
/// <para>
/// Errors: FOIX0001 for a grammar that breaks a static rule of Invisible XML 1.0; FOIX0002 for input that does not conform when
/// <c>fail-on-error</c> is true, and also for a parse whose result is not well-formed XML (a duplicate attribute, a character or a name that XML does not allow, or a
/// result that is not exactly one element); XPTY0004 for an unknown option or one of the wrong type. A breach of a work, size, or depth bound is the library error
/// <c>XP0011</c>, never a parse failure.
/// </para>
/// <para>
/// Limitations: the only option is <c>fail-on-error</c>; an ambiguous parse returns one derivation and marks the root with
/// <c>ixml:state="ambiguous"</c>; the failure document holds the position and the unexpected character but not the set of permitted ones.
/// </para>
/// </remarks>
internal sealed class InvisibleXmlFunction : Delta4Function
{
    private static readonly string[] OptionNames = ["fail-on-error"];

    public InvisibleXmlFunction()
        : base(
            "invisible-xml",
            0,
            2,
            [
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
            ]
        ) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The grammar is invalid (FOIX0001), an option is invalid (XPTY0004), or a bound is exceeded.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var values = Xpath4TextFunction.ReadOptions(ref invocation, 1, OptionNames);
        var context = invocation.Context;
        var failOnError =
            values[0] is { } option
            && FunctionConversion
                .Convert(
                    in option,
                    new(XPathItemType.Boolean, Occurrence.ExactlyOne),
                    context.Annotations,
                    context.Limits,
                    context
                )[0]
                .TryGetBoolean(out var flag)
            && flag;

        var grammar = invocation.Arguments.Length > 0 ? invocation.Arguments[0] : XdmSequence.Empty;
        XdmFunction parser;
        if (grammar.IsEmpty)
        {
            parser = new IxmlGrammarParserFunction(failOnError);
        }
        else
        {
            parser = new IxmlParserFunction(Compile(grammar[0]), failOnError);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromFunction(parser));
        return XPathEvaluationStatus.Ok;
    }

    private static IxmlProgram Compile(XdmItem item)
    {
        try
        {
            IxmlGrammar grammar;
            if (item.TryGetNode(out var node))
            {
                var root = node.Node;
                grammar = IsIxmlElement(root) ? IxmlXmlReader.Read(root) : IxmlTextReader.Read(root.StringValue);
            }
            else if (
                item.TryGetString(out var text)
                || item.TryGetUntypedAtomic(out text)
                || item.TryGetAnyUri(out text)
            )
            {
                grammar = IxmlTextReader.Read(text!);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            IxmlValidator.Validate(grammar);
            return IxmlProgram.Compile(grammar);
        }
        catch (IxmlGrammarException failure)
        {
            throw IxmlErrors.InvalidGrammar(failure.Message);
        }
    }

    private static bool IsIxmlElement(XmlNode node) =>
        node.Kind == XmlNodeKind.Element
        && node.Tree!.Names.GetString(node.Name.NamespaceUri).Length == 0
        && string.Equals(node.Tree.Names.GetString(node.Name.Local), "ixml", StringComparison.Ordinal);
}
