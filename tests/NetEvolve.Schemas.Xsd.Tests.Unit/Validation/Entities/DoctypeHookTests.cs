namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Entities;

using System;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Core;

public class DoctypeHookTests
{
    private sealed class Recorder(ListenerInterest interest) : ValidationListener
    {
        public IDtdDeclarations? Declarations { get; private set; }
        public int Calls { get; private set; }

        public override ListenerInterest Interest => interest;

        public override void Doctype(IDtdDeclarations declarations)
        {
            Calls++;
            Declarations = declarations;
        }
    }

    private static void Run(string xml, params ValidationListener[] listeners)
    {
        var assessor = new ScriptedAssessor();
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        var sink = new DoctypeSink(
            new StreamingValidator(
                EntityFixture.Schema().Model(),
                assessor,
                new XsdIssueReporter(collector),
                ValidationLimits.Default,
                ValidationHarness.Source,
                listeners
            )
        );
        using var reader = XmlPipelineReader.Create(xml.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(true));
        _ = reader.Pump(ref sink);
    }

    [Test]
    public async Task Doctype_IsCalledOnceForTheInterestedListenerOnly()
    {
        var interested = new Recorder(ListenerInterest.Doctype);
        var other = new Recorder(ListenerInterest.StartElement);

        Run(EntityFixture.Document("<!ENTITY a \"b\">", string.Empty), interested, other);

        await Assert.That(interested.Calls).IsEqualTo(1);
        await Assert.That(interested.Declarations!.GeneralEntities.ContainsKey("a")).IsTrue();
        await Assert.That(other.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Doctype_IsNotCalledWithoutADocumentTypeDeclaration()
    {
        var interested = new Recorder(ListenerInterest.Doctype);

        Run(EntityFixture.Document(null, string.Empty), interested);

        await Assert.That(interested.Calls).IsEqualTo(0);
    }
}
