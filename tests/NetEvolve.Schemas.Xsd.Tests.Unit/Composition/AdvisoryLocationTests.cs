namespace NetEvolve.Schemas.Xsd.Tests.Unit.Composition;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Composition;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.Validation.SchemaLocation;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Composition.CompositionFixture;

/// <summary>The location of an include or a content-free redefine is a hint in XSD 1.1; an override and a redefinition need their target.</summary>
public class AdvisoryLocationTests
{
    private const string Redefinition =
        "<xs:redefine schemaLocation=\"a.xsd\"><xs:simpleType name=\"T\"><xs:restriction base=\"xs:string\"/></xs:simpleType></xs:redefine>";

    private static (SchemaDocumentSet Set, IReadOnlyList<ValidationIssue> Issues) Load11(
        string body,
        IResourceResolver resolver,
        ValidationLimits? limits = null
    )
    {
        limits ??= ValidationLimits.Default;
        var collector = new ValidationIssueCollector(limits);
        var document = SchemaDocumentParser.Parse(Schema(body).AsSpan(), RootUri, new XsdIssueReporter(collector));
        var set = new SchemaDocumentLoader(resolver, limits, collector, null, null, XsdVersion.V11).Load(
            document,
            CancellationToken.None
        );
        return (set, collector.ToResult().Issues);
    }

    [Test]
    [Arguments("<xs:include schemaLocation=\"a.xsd\"/>", false)]
    [Arguments("<xs:include schemaLocation=\"a.xsd\"/>", true)]
    [Arguments("<xs:redefine schemaLocation=\"a.xsd\"/>", false)]
    [Arguments("<xs:redefine schemaLocation=\"a.xsd\"><xs:annotation/></xs:redefine>", true)]
    public async Task Xsd11_RefusedOrMissingDocument_LeavesTheDirectiveWithoutEffect(string directive, bool denied)
    {
        ArgumentNullException.ThrowIfNull(directive);
        var resolver = denied
            ? new ScriptedResolver(_ => ResourceResult.Denied())
            : (IResourceResolver)new MapResolver();

        var (set, issues) = Load11(directive, resolver);

        await Assert.That(set.Units.Count).IsEqualTo(1);
        await Assert.That(issues.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("<xs:include schemaLocation=\"a.xsd\"/>")]
    [Arguments("<xs:redefine schemaLocation=\"a.xsd\"/>")]
    public async Task Xsd10_RefusedDocument_IsStillAnErrorAtTheDirective(string directive)
    {
        ArgumentNullException.ThrowIfNull(directive);

        var (_, issues) = Load(Schema(directive), DenyAllResourceResolver.Instance);

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
    }

    [Test]
    [Arguments("<xs:include schemaLocation=\"a.xsd\"/>")]
    [Arguments("<xs:redefine schemaLocation=\"a.xsd\"/>")]
    public async Task Xsd11_RefusalOfTheDefaultResolver_IsStillAnErrorAtTheDirective(string directive)
    {
        ArgumentNullException.ThrowIfNull(directive);

        var (_, issues) = Load11(directive, DenyAllResourceResolver.Instance);

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
    }

    [Test]
    [Arguments("<xs:override schemaLocation=\"a.xsd\"/>")]
    [Arguments(Redefinition)]
    public async Task Xsd11_OverrideAndRedefinitionOfAMissingDocument_StayErrors(string directive)
    {
        ArgumentNullException.ThrowIfNull(directive);

        var (set, issues) = Load11(directive, new MapResolver());

        await Assert.That(set.Units.Count).IsEqualTo(1);
        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
    }

    [Test]
    public async Task Xsd11_RequestBeyondTheBudgetOfAHintedSchema_IsStillTheLimit()
    {
        var budget = new BudgetResolver(new MapResolver(), 0);

        var (_, issues) = Load11("<xs:include schemaLocation=\"a.xsd\"/>", budget);

        await Assert.That(issues.Count).IsEqualTo(1);
        await Assert.That(issues[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
    }
}
