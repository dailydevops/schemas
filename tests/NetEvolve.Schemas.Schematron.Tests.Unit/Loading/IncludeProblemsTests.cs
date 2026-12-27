namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>The bridge between the XInclude engine of the XPath package and the codes and problems of Schematron.</summary>
public class IncludeProblemsTests
{
    [Test]
    public async Task Codes_MapTheEngineCodesToTheSchematronCodes()
    {
        var codes = IncludeProblems.Codes;

        await Assert.That(codes.IncludeCycle).IsEqualTo(SchematronDiagnosticCodes.IncludeCycle);
        await Assert.That(codes.ModuleInvalid).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
        await Assert.That(codes.Unsupported).IsEqualTo(SchematronDiagnosticCodes.Unsupported);
        await Assert.That(codes.AttributeInvalid).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
        await Assert.That(codes.AttributeMissing).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
        await Assert.That(codes.ElementMisplaced).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
        await Assert.That(codes.ElementUnknown).IsEqualTo(SchematronDiagnosticCodes.ElementUnknown);
    }

    [Test]
    public async Task Sink_ConvertsTheProblemKeepingCodeMessageAndLocation()
    {
        var inner = new FakeProblemSink();
        var location = new DocumentLocation("file:///a.xml", 3, 4);

        IncludeProblems.Sink(inner).Add(new XIncludeProblem(SchematronDiagnosticCodes.IncludeCycle, "cycle", location));

        await Assert.That(inner.Problems).HasSingleItem();
        await Assert.That(inner.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.IncludeCycle);
        await Assert.That(inner.Problems[0].Message).IsEqualTo("cycle");
        await Assert.That(inner.Problems[0].Location).IsEqualTo(location);
    }
}
