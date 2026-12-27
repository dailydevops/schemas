namespace NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.XInclude;

internal sealed class FakeProblemSink : IProblemSink, IXIncludeProblemSink
{
    internal List<SchematronProblem> Problems { get; } = [];

    public void Add(in SchematronProblem problem) => Problems.Add(problem);

    public void Add(in XIncludeProblem problem) => Problems.Add(IncludeProblems.ToSchematron(in problem));
}
