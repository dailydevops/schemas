namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using NetEvolve.Schemas.XPath.Context;

internal sealed class StaticTypeEnvironment
{
    private StaticTypeEnvironment(XPathStaticContext context) => Context = context;

    public XPathStaticContext Context { get; }

    public static StaticTypeEnvironment Create(XPathStaticContext context) => new(context);
}
