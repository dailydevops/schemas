namespace NetEvolve.Schemas.XPath.XInclude;

/// <summary>Collects the problems of one XInclude run.</summary>
internal interface IXIncludeProblemSink
{
    void Add(in XIncludeProblem problem);
}
