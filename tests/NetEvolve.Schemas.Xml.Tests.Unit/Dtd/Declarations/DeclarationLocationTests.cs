namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

using System;
using System.Linq;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Document;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Pipeline;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>Design #122, D2 and D4 (#608): the location of each declaration and the parse-time facts that only the parser sees.</summary>
public class DeclarationLocationTests
{
    private const string DocumentUri = "http://example.org/doc/main.xml";

    private static DtdDeclarations ParseInternal(string subset, bool recordFacts, XmlPosition start = default)
    {
        var info = new XmlDoctypeInfo("doc".AsSpan(), default, default, subset.AsSpan());
        var error = DtdSubsetParser.Parse(
            in info,
            XmlReaderLimits.Default,
            null,
            DocumentUri,
            NameEdition.Xml10FifthEdition,
            out var declarations,
            recordFacts,
            start
        );

        return error is null ? declarations! : throw new InvalidOperationException(error.Code.ToString());
    }

    private static DtdDeclarations ParseExternal(string subset)
    {
        var (model, error) = SubsetHarness.ParseModel(
            string.Empty,
            SubsetHarness.Serving(subset),
            recordFacts: true,
            subsetStart: new XmlPosition(1, 1, 0)
        );

        return error is null ? model! : throw new InvalidOperationException(error.Code.ToString());
    }

    [Test]
    public async Task HandBuiltModel_StoresTheLocationOfEachDeclarationKind()
    {
        var element = new DocumentLocation(DocumentUri, 2, 3);
        var attribute = new DocumentLocation(DocumentUri, 4, 5);
        var general = new DocumentLocation(DocumentUri, 6, 7);
        var parameter = new DocumentLocation(DocumentUri, 8, 9);
        var notation = new DocumentLocation(DocumentUri, 10, 11);
        var builder = new DtdDeclarationBuilder("r", null, null);
        builder.AddElement(new DtdElementDeclaration("r", DtdContentKind.Any, null, false, element));
        builder.AddAttribute(
            "r",
            new DtdAttributeDefinition(
                "x",
                DtdAttributeType.Cdata,
                null,
                DtdDefaultKind.Implied,
                null,
                false,
                attribute
            )
        );
        builder.AddEntity(new DtdEntityDeclaration("g", false, "v", null, null, null, null, false, false, general));
        builder.AddEntity(new DtdEntityDeclaration("p", true, "v", null, null, null, null, false, false, parameter));
        builder.AddNotation(new XmlNotation("n", "u", null), notation);

        var model = builder.Build();

        await Assert.That(model.Elements["r"].Location).IsEqualTo(element);
        await Assert.That(model.AttributeLists["r"][0].Location).IsEqualTo(attribute);
        await Assert.That(model.GeneralEntities["g"].Location).IsEqualTo(general);
        await Assert.That(model.ParameterEntities["p"].Location).IsEqualTo(parameter);
        await Assert.That(model.NotationLocation("n")).IsEqualTo(notation);
        await Assert.That(model.NotationLocation("unknown")).IsEqualTo(default(DocumentLocation));
    }

    [Test]
    public async Task ParsedInternalSubset_RecordsTheLocationOfEachDeclarationKind()
    {
        var model = ParseInternal(
            "<!ELEMENT a (b)>\n<!ATTLIST a x CDATA #IMPLIED\n  y CDATA #IMPLIED>\n  <!ENTITY e 'v'><!ENTITY % p 'v'>\r\n<!NOTATION n SYSTEM 'u'>",
            recordFacts: true,
            new XmlPosition(3, 10, 0)
        );

        await Assert.That(model.Elements["a"].Location).IsEqualTo(new DocumentLocation(DocumentUri, 3, 10));
        await Assert.That(model.AttributeLists["a"][0].Location).IsEqualTo(new DocumentLocation(DocumentUri, 4, 13));
        await Assert.That(model.AttributeLists["a"][1].Location).IsEqualTo(new DocumentLocation(DocumentUri, 5, 3));
        await Assert.That(model.GeneralEntities["e"].Location).IsEqualTo(new DocumentLocation(DocumentUri, 6, 3));
        await Assert.That(model.ParameterEntities["p"].Location).IsEqualTo(new DocumentLocation(DocumentUri, 6, 18));
        await Assert.That(model.NotationLocation("n")).IsEqualTo(new DocumentLocation(DocumentUri, 7, 1));
    }

    [Test]
    public async Task ParsedInternalSubset_WithoutAStartPosition_CountsFromLineOneColumnOne()
    {
        var model = ParseInternal("<!ELEMENT a ANY>", recordFacts: true);

        await Assert.That(model.Elements["a"].Location).IsEqualTo(new DocumentLocation(DocumentUri, 1, 1));
    }

    [Test]
    public async Task ParsedExternalSubset_LocatesInTheSourceEntity()
    {
        var model = ParseExternal("<!ELEMENT a ANY>\n  <!ENTITY e 'v'>");

        await Assert.That(model.Elements["a"].Location).IsEqualTo(new DocumentLocation(SubsetHarness.SubsetUri, 1, 1));
        await Assert
            .That(model.GeneralEntities["e"].Location)
            .IsEqualTo(new DocumentLocation(SubsetHarness.SubsetUri, 2, 3));
    }

    [Test]
    public async Task ParsedExternalParameterEntity_LocatesInItsOwnEntity()
    {
        var resolver = SubsetHarness
            .Serving("<!ENTITY % ext SYSTEM \"pe.ent\">\n%ext;")
            .Add("http://example.org/doc/pe.ent", LoaderHarness.Utf8("\n <!ELEMENT a ANY>"));
        var (model, error) = SubsetHarness.ParseModel(string.Empty, resolver, recordFacts: true);

        await Assert.That(error).IsNull();
        await Assert
            .That(model!.Elements["a"].Location)
            .IsEqualTo(new DocumentLocation("http://example.org/doc/pe.ent", 2, 2));
    }

    [Test]
    public async Task ParsedWithoutTheRequest_RecordsNoLocation()
    {
        var model = ParseInternal("<!ELEMENT a ANY><!NOTATION n SYSTEM 'u'>", recordFacts: false);

        await Assert.That(model.Elements["a"].Location).IsEqualTo(default(DocumentLocation));
        await Assert.That(model.NotationLocation("n")).IsEqualTo(default(DocumentLocation));
    }

    [Test]
    public async Task DeclarationModel_AnomaliesRecorded_OnlyWhenRequested()
    {
        const string subset = "<!ELEMENT a ANY><!ELEMENT a EMPTY>";

        await Assert.That(ParseInternal(subset, recordFacts: false).Anomalies.Count).IsEqualTo(0);
        await Assert.That(ParseInternal(subset, recordFacts: true).Anomalies.Count).IsEqualTo(1);

        var builder = new DtdDeclarationBuilder("r", null, null);
        builder.AddElement(new DtdElementDeclaration("r", DtdContentKind.Any, null));
        builder.AddElement(new DtdElementDeclaration("r", DtdContentKind.Empty, null));
        await Assert.That(builder.Build().Anomalies.Count).IsEqualTo(0);
    }

    [Test]
    public async Task DeclarationModel_FirstDeclarationBinds_SecondRecordedAsAnomaly()
    {
        var model = ParseInternal(
            "<!ELEMENT a ANY>\n<!ELEMENT b ANY><!ELEMENT a EMPTY>",
            recordFacts: true,
            new XmlPosition(1, 1, 0)
        );

        await Assert.That(model.Elements["a"].ContentKind).IsEqualTo(DtdContentKind.Any);
        var anomaly = model.Anomalies.Single();
        await Assert.That(anomaly.Kind).IsEqualTo(DtdAnomalyKind.ElementRedeclared);
        await Assert.That(anomaly.Name).IsEqualTo("a");
        await Assert.That(anomaly.Location).IsEqualTo(new DocumentLocation(DocumentUri, 2, 17));
    }

    [Test]
    public async Task DeclarationEndingInAnotherReplacementText_RecordsDeclarationNesting()
    {
        var model = ParseExternal("<!ENTITY % p \"ANY>\">\n<!ELEMENT r %p;");

        var anomaly = model.Anomalies.Single();
        await Assert.That(anomaly.Kind).IsEqualTo(DtdAnomalyKind.DeclarationNesting);
        await Assert.That(anomaly.Location).IsEqualTo(new DocumentLocation(SubsetHarness.SubsetUri, 2, 1));
    }

    [Test]
    public async Task AttributeListEndingInAnotherReplacementText_RecordsDeclarationNesting()
    {
        var model = ParseExternal("<!ENTITY % p \"x CDATA #IMPLIED>\">\n<!ATTLIST r %p;");

        await Assert.That(model.Anomalies.Single().Kind).IsEqualTo(DtdAnomalyKind.DeclarationNesting);
    }

    [Test]
    public async Task GroupEndingInAnotherReplacementText_RecordsGroupNesting()
    {
        var model = ParseExternal("<!ENTITY % p \"(a|b\">\n<!ELEMENT r %p;) >");

        var anomaly = model.Anomalies.Single();
        await Assert.That(anomaly.Kind).IsEqualTo(DtdAnomalyKind.GroupNesting);

        // The group starts in the replacement text of an internal entity, which has no position of its own: the reference stands for it.
        await Assert.That(anomaly.Location).IsEqualTo(new DocumentLocation(SubsetHarness.SubsetUri, 2, 13));
    }

    [Test]
    public async Task ConditionalSectionBracketInAnotherReplacementText_RecordsConditionalSectionNesting()
    {
        var model = ParseExternal("<!ENTITY % e \"[ <!ELEMENT r ANY> ]]>\">\n <![INCLUDE %e;");

        var anomaly = model.Anomalies.Single();
        await Assert.That(anomaly.Kind).IsEqualTo(DtdAnomalyKind.ConditionalSectionNesting);
        await Assert.That(anomaly.Location).IsEqualTo(new DocumentLocation(SubsetHarness.SubsetUri, 2, 2));
    }

    [Test]
    public async Task ConstructsInsideOneReplacementText_RecordNoNestingFact()
    {
        var model = ParseExternal(
            "<!ENTITY % p \"(a|b)\"><!ENTITY % d \"<!ELEMENT s ANY>\">%d;\n<!ELEMENT r %p;>\n<![INCLUDE[<!ELEMENT t ANY>]]>"
        );

        await Assert.That(model.Anomalies.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ValidatingPipeline_ReportsADroppedElementDeclarationAtItsLocationInTheDocument()
    {
        var result = PipelineHarness.Validate("<!DOCTYPE r [<!ELEMENT r ANY>\n  <!ELEMENT r EMPTY>]>\n<r/>");

        var issue = result.Issues.Issues.Single();
        await Assert.That(issue.Code).IsEqualTo(DtdValidityCodes.XML5006.Code);
        await Assert.That(issue.Location).IsEqualTo(new DocumentLocation(PipelineHarness.DocumentUri, 2, 3));
    }
}
