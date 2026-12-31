namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Serialization;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;

/// <summary>
/// <c>xsl:output</c> and <c>xsl:result-document</c> compiled under an <c>xslt4</c> or an <c>xslt3</c> binding (#2989). The runner of
/// <c>fn:transform</c> compiles under <c>xslt3</c>, so the <c>xslt4</c> paths are reached through the instruction directly.
/// </summary>
public class XsltSerializationCompileV40Tests
{
    private static bool Compile(
        IXsltInstruction instruction,
        string fragment,
        string binding,
        out FakeProblemSink problems
    )
    {
        problems = new FakeProblemSink();
        var sink = problems;
        var element = ConstructionSheet.Fragment(fragment, "exclude-result-prefixes=\"#all\"");
        var scope = new QueryStaticScope([], [], "file:///stylesheets/serialization.xsl", SchematronEdition.Iso2016);
        var context = new XsltCompileContext(
            element,
            scope,
            _ => null,
            sink,
            new MiniBinding { Name = binding },
            (_, _) => null
        );
        var ok = instruction.TryCompile(context, out _, out var problem);
        if (!ok && problem.Code != default)
        {
            sink.Add(in problem);
        }

        return ok;
    }

    [Test]
    [Arguments("<xsl:output method=\"csv\" csv-header=\"yes\"/>", "xslt4", true)]
    [Arguments("<xsl:output method=\"csv\"/>", "xslt3", false)]
    [Arguments("<xsl:output json-lines=\"maybe\"/>", "xslt4", false)]
    [Arguments("<xsl:output json-lines=\"maybe\"/>", "xslt3", true)]
    [Arguments("<xsl:output canonical=\"yes\"/>", "xslt4", true)]
    [Arguments("<xsl:output canonical=\"maybe\"/>", "xslt4", false)]
    [Arguments("<xsl:output canonical=\"maybe\"/>", "xslt3", true)]
    [Arguments("<xsl:output escape-solidus=\"no\" indent-attributes=\"1\"/>", "xslt4", true)]
    public async Task Output_Compiles_ByBinding(
        string fragment,
        string binding,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(fragment);
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Compile(new XsltOutputInstruction(), fragment, binding, out _)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xslt4")]
    [Arguments("xslt3")]
    public async Task ResultDocument_WithSerializationParameters_Compiles(
        string binding,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var ok = Compile(
            new XsltResultDocumentInstruction(),
            "<xsl:result-document href=\"o\" method=\"json\" canonical=\"yes\" json-lines=\"yes\" escape-solidus=\"no\" indent-unit=\"  \" line-ending=\"\\n\" csv-separator=\";\"/>",
            binding,
            out var problems
        );

        await Assert.That(ok).IsTrue();
        await Assert.That(problems.Problems.Count).IsEqualTo(0);
    }
}
