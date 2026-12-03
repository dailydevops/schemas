namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Ids;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Ids;

public class IdListenerEdgeTests
{
    private static readonly DocumentLocation Here = new("file:///i.xml", 3, 4);

    private static (IdListener Listener, ValidationIssueCollector Collector) Begin(XsdVersion version = XsdVersion.V11)
    {
        var limits = ValidationLimits.Default;
        var collector = new ValidationIssueCollector(limits);
        var listener = IdFixture.Listener(new ScriptedAssessor(), version);
        listener.BeginRun(
            new ValidationRunContext(limits, new SpanInterningNameTable(100), new XsdIssueReporter(collector))
        );
        return (listener, collector);
    }

    private static void Attribute(IdListener listener, IXsdComponent? type, string value) =>
        listener.Attribute(new AttributeInfo(1, default, Here, null, value.AsSpan(), type, true, false));

    private static void Value(IdListener listener, IXsdComponent? type, string value) =>
        listener.SimpleValue(new SimpleValueInfo(1, value.AsSpan(), type, -1, true, false));

    [Test]
    public async Task Idref_Dangling_MoreTokensThanTheInitialBuffer_AreAllReportedInDocumentOrder()
    {
        // 40 elements with one reference and 10 with two: 60 waiting references, past the initial capacity of 16.
        var builder = new StringBuilder("<r>\n");
        var expected = new List<(int Line, string Token)>();
        var line = 2;
        for (var i = 0; i < 40; i++, line++)
        {
            _ = builder.Append("<e ref=\"tok").Append(i).Append("\"/>\n");
            expected.Add((line, $"tok{i}"));
        }

        for (var i = 0; i < 10; i++, line++)
        {
            _ = builder.Append("<e refs=\"many").Append(i).Append(" more").Append(i).Append("\"/>\n");
            expected.Add((line, $"many{i}"));
            expected.Add((line, $"more{i}"));
        }

        var issues = IdFixture.Run(IdFixture.Schema(), builder.Append("</r>").ToString());

        await Assert.That(issues.Count).IsEqualTo(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            await Assert.That(issues[i].Constraint).IsEqualTo("cvc-id.1");
            await Assert.That(issues[i].Location.Line).IsEqualTo(expected[i].Line);
            await Assert.That(issues[i].Message).Contains($"'{expected[i].Token}'");
        }
    }

    [Test]
    public async Task Idref_Dangling_LongerThan64Characters_IsCutAt64CharactersAndMarked()
    {
        var token = new string('x', 100);

        var issues = IdFixture.Run(IdFixture.Schema(), $"<r><e ref=\"{token}\"/></r>");

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Message).Contains($"'{new string('x', 64)}...'");
        await Assert.That(issues[0].Message).DoesNotContain(new string('x', 65));
    }

    [Test]
    public async Task Id_Duplicate_LongerThan64Characters_IsCutAt64CharactersAndMarked()
    {
        var token = new string('y', 100);

        var issues = IdFixture.Run(IdFixture.Schema(), $"<r><e id=\"{token}\"/><e id=\"{token}\"/></r>");

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Message).Contains($"'{new string('y', 64)}...'");
        await Assert.That(issues[0].Message).DoesNotContain(new string('y', 65));
    }

    [Test]
    public async Task Idref_Dangling_OfExactly64Characters_IsNotCut()
    {
        var token = new string('z', 64);

        var issues = IdFixture.Run(IdFixture.Schema(), $"<r><e ref=\"{token}\"/></r>");

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Message).Contains($"'{token}'");
    }

    [Test]
    public async Task Idref_OnAUnionWhoseMembersAllRejectTheValue_ReportsNothing()
    {
        var schema = new SchemaFixture();
        var union = IdFixture.UnionOf(schema, SchemaFixture.Simple("IDREF"), SchemaFixture.Simple("IDREF"));
        var fixture = IdFixture.Schema(idref: union);
        const string Xml = "<r><e ref=\"missing\"/></r>";

        // With a member that accepts the value the dangling reference is reported; with none, no member decides.
        var accepted = IdFixture.Run(fixture, Xml);
        var rejected = ValidationHarness.Run(
            fixture,
            Xml,
            new MembersRejectingAssessor(),
            IdFixture.Listener(new MembersRejectingAssessor())
        );

        await Assert.That(accepted.Count).IsEqualTo(1);
        await Assert.That(rejected.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Attribute_AndValue_WithoutAType_AreIgnored()
    {
        var (listener, collector) = Begin();

        Attribute(listener, null, "a");
        Attribute(listener, null, "a");
        Value(listener, null, "x");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Attribute_AndValue_OfAComponentThatIsNoSimpleType_AreIgnored()
    {
        var (listener, collector) = Begin();
        var component = new NotationFake("ID");

        Attribute(listener, component, "a");
        Attribute(listener, component, "a");
        Value(listener, component, "x");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Attribute_AndValue_BeforeBeginRun_AreIgnored_AndLeaveNothingForTheNextRun()
    {
        var listener = IdFixture.Listener(new ScriptedAssessor());
        var id = SchemaFixture.Simple("ID");
        var idref = SchemaFixture.Simple("IDREF");

        Attribute(listener, id, "a");
        Attribute(listener, id, "a");
        Value(listener, idref, "nowhere");
        listener.EndRun();

        var limits = ValidationLimits.Default;
        var collector = new ValidationIssueCollector(limits);
        listener.BeginRun(
            new ValidationRunContext(limits, new SpanInterningNameTable(100), new XsdIssueReporter(collector))
        );
        Attribute(listener, id, "a");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    private static void Start(IdListener listener, int ordinal) =>
        listener.StartElement(new ElementStartInfo(ordinal, default, Here, null, null, 1));

    [Test]
    public async Task Attribute_TwoIdAttributesOnOneElement_Version10_ReportTheSecondOne()
    {
        var (listener, collector) = Begin(XsdVersion.V10);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1);
        Attribute(listener, id, "a");
        Attribute(listener, id, "b");
        listener.EndRun();

        var issues = collector.ToResult().Issues;
        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(ValidationHarness.Code("cvc-complex-type"));
        await Assert.That(issues[0].Constraint).IsEqualTo("cvc-complex-type.5.2");
    }

    [Test]
    public async Task Attribute_TwoIdAttributesOnOneElement_Version11_AreNotReported()
    {
        var (listener, collector) = Begin(XsdVersion.V11);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1);
        Attribute(listener, id, "a");
        Attribute(listener, id, "b");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Attribute_OneIdAttributeOnEachOfTwoElements_AreNotReported()
    {
        var (listener, collector) = Begin(XsdVersion.V10);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1);
        Attribute(listener, id, "a");
        Start(listener, 2);
        Attribute(listener, id, "b");
        Attribute(listener, SchemaFixture.Simple("IDREF"), "a");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Value_AnIdContentAndAnIdAttribute_AreNotReported()
    {
        var (listener, collector) = Begin(XsdVersion.V10);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1);
        Attribute(listener, id, "a");
        Value(listener, id, "b");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    private static void Start(IdListener listener, int ordinal, int depth) =>
        listener.StartElement(new ElementStartInfo(ordinal, default, Here, null, null, depth));

    [Test]
    public async Task Id_OnTheSameElement_Version11_AnAttributeAndAChildElementValueShareTheOwner()
    {
        var (listener, collector) = Begin(XsdVersion.V11);
        var id = SchemaFixture.Simple("ID");

        // The attribute of the parent (ordinal 1) and the ID children of that parent (depth 2) have one owner, even past the initial depth capacity.
        Start(listener, 1, 1);
        Attribute(listener, id, "a");
        Start(listener, 2, 2);
        Value(listener, id, "a");
        Start(listener, 3, 2);
        Value(listener, id, "a");
        for (var depth = 2; depth < 40; depth++)
        {
            Start(listener, depth + 2, depth);
        }

        Start(listener, 100, 40);
        Value(listener, id, "a");
        listener.EndRun();

        var issues = collector.ToResult().Issues;
        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Constraint).IsEqualTo("cvc-id.2");
    }

    [Test]
    public async Task Id_OnDifferentElements_Version11_IsADuplicate()
    {
        var (listener, collector) = Begin(XsdVersion.V11);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1, 1);
        Start(listener, 2, 2);
        Attribute(listener, id, "a");
        Start(listener, 3, 2);
        Attribute(listener, id, "a");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Id_ManyDistinctValues_GrowTheOwnerTable()
    {
        var (listener, collector) = Begin(XsdVersion.V11);
        var id = SchemaFixture.Simple("ID");

        Start(listener, 1, 1);
        for (var i = 0; i < 50; i++)
        {
            Attribute(listener, id, "v" + i);
        }

        Attribute(listener, id, "v49");
        listener.EndRun();

        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(XsdVersion.V11, 1)]
    [Arguments(XsdVersion.V10, 0)]
    public async Task Id_AsTheContentOfTheRootElement_DenotesNoElementUnderVersion11(XsdVersion version, int expected)
    {
        var (listener, collector) = Begin(version);

        // The value of an element of type ID is bound to the parent of the element; the root has none, so a reference does not resolve.
        Start(listener, 1, 1);
        Value(listener, SchemaFixture.Simple("ID"), "b1");
        Attribute(listener, SchemaFixture.Simple("IDREF"), "b1");
        listener.EndRun();

        var issues = collector.ToResult().Issues;
        await Assert.That(issues.Count).IsEqualTo(expected);
    }

    private sealed class MembersRejectingAssessor : ISimpleValueAssessor
    {
        // The anonymous union is valid; every named member type rejects the value.
        public ValidationResult Assess(IXsdComponent simpleType, ReadOnlySpan<char> lexical, out int memberIndex)
        {
            memberIndex = -1;
            return simpleType.Name.LocalName.Length == 0
                ? ValidationResult.Valid
                : ValidationResult.Invalid(DatatypeError.InvalidLexicalForm, FacetKind.None, 0);
        }
    }
}
