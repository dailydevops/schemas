namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Serialization;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The output definitions of one owner of declarations, the principal module or a used package (#2767).</summary>
public class XsltOutputDefinitionsOwnerTests
{
    private const string Package = "urn:test:package";

    private sealed class Problems : IProblemSink
    {
        internal int Count { get; private set; }

        public void Add(in SchematronProblem problem) => Count++;
    }

    private static XsltModuleDeclaration Declaration(string attributes, string owner)
    {
        var document = XmlDocumentLoader
            .Load(
                $"<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:output {attributes}/></xsl:stylesheet>".AsSpan()
            )
            .Document;
        var root = new XPathNode(document).Node.FirstChild;
        while (root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        return new XsltModuleDeclaration(new XPathNode(root.FirstChild), null, 1, owner: owner);
    }

    private static bool OmitsDeclaration(XsltOutputDefinitions definitions)
    {
        _ = definitions.Unnamed.TryGet(XdmItem.FromString("omit-xml-declaration"), out var value);
        _ = value[0].TryGetBoolean(out var omit);
        return omit;
    }

    private static XsltOutputDefinitions Read(params XsltModuleDeclaration[] declarations)
    {
        var problems = new Problems();
        var ok = XsltOutputDefinitions.TryRead(
            declarations,
            problems,
            null,
            CancellationToken.None,
            out var definitions
        );
        return ok && problems.Count == 0
            ? definitions
            : throw new InvalidOperationException("The declarations are invalid.");
    }

    [Test]
    public async Task ForOwner_Principal_IsTheDefinitionsThemselves()
    {
        var definitions = Read(Declaration("omit-xml-declaration=\"yes\"", string.Empty));

        await Assert.That(definitions.ForOwner(string.Empty)).IsSameReferenceAs(definitions);
    }

    [Test]
    public async Task ForOwner_APackage_HasItsOwnDeclarationsOnly()
    {
        var definitions = Read(
            Declaration("omit-xml-declaration=\"no\"", string.Empty),
            Declaration("omit-xml-declaration=\"yes\"", Package)
        );

        await Assert.That(OmitsDeclaration(definitions.ForOwner(Package))).IsTrue();
        await Assert.That(OmitsDeclaration(definitions.ForOwner(string.Empty))).IsFalse();
    }

    [Test]
    public async Task ForOwner_TheOriginalsOfAPackage_ShareTheDefinitionsOfThePackage()
    {
        var definitions = Read(Declaration("omit-xml-declaration=\"yes\"", Package));

        await Assert.That(OmitsDeclaration(definitions.ForOwner(XsltPackageViews.OriginalOf(Package)))).IsTrue();
    }

    [Test]
    public async Task TryRead_DeclarationsOfTheOriginalsOfAPackage_AreNotDefinitionsOfTheirOwn()
    {
        var definitions = Read(
            Declaration("omit-xml-declaration=\"yes\"", Package),
            Declaration("omit-xml-declaration=\"no\"", XsltPackageViews.OriginalOf(Package))
        );

        await Assert.That(OmitsDeclaration(definitions.ForOwner(Package))).IsTrue();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ForOwner_APackageWithoutDeclarations_HasTheDefaults(bool otherPackage)
    {
        var declarations = new List<XsltModuleDeclaration>
        {
            Declaration("omit-xml-declaration=\"yes\"", string.Empty),
        };
        if (otherPackage)
        {
            declarations.Add(Declaration("omit-xml-declaration=\"yes\"", "urn:test:other"));
        }

        var definitions = Read([.. declarations]);

        await Assert.That(OmitsDeclaration(definitions.ForOwner(Package))).IsFalse();
    }

    [Test]
    public async Task ForOwner_NullOwner_Throws() =>
        _ = await Assert
            .That(() => Read(Declaration("indent=\"yes\"", string.Empty)).ForOwner(null!))
            .Throws<ArgumentNullException>();

    [Test]
    [Arguments("yes", true)]
    [Arguments("no", false)]
    public async Task TryRead_AllowDuplicateNames_ReachesTheParameters(string value, bool expected)
    {
        var definitions = Read(Declaration($"allow-duplicate-names=\"{value}\"", string.Empty));

        _ = definitions.Unnamed.TryGet(XdmItem.FromString("allow-duplicate-names"), out var parameter);
        _ = parameter[0].TryGetBoolean(out var allow);

        await Assert.That(allow).IsEqualTo(expected);
    }
}
