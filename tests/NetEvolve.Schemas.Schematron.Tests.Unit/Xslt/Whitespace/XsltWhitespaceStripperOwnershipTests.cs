namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Whitespace;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// Pins the ownership of the tree that <c>xsl:strip-space</c> replaces (#1541): a tree owns managed arrays and shares the name table only,
/// so dropping the original after the strip releases nothing that needs disposal and leaves the stripped copy intact.
/// </summary>
public class XsltWhitespaceStripperOwnershipTests
{
    private const string Instance = "<doc> <a> </a> </doc>";

    private static XsltWhitespaceTable StripAll()
    {
        var builder = new XsltWhitespaceTable.Builder();
        builder.Add(new XsltWhitespaceDeclaration(true, [XsltWhitespaceTest.Any()]), 1);
        return builder.Build();
    }

    [Test]
    public async Task Tree_OwnsNoDisposableResource() =>
        await Assert.That(typeof(IDisposable).IsAssignableFrom(typeof(XmlDocumentTree))).IsFalse();

    [Test]
    public async Task Strip_ReturnsACopyThatSharesOnlyTheNameTable()
    {
        var original = XmlDocumentLoader.Load(Instance.AsSpan());

        var stripped = XsltWhitespaceStripper.Strip(original, StripAll());

        await Assert.That(stripped).IsNotSameReferenceAs(original);
        await Assert.That(stripped.Names).IsSameReferenceAs(original.Names);
        await Assert.That(stripped.Count).IsLessThan(original.Count);
    }

    [Test]
    public async Task Strip_AfterTheOriginalIsCollected_TheCopyStaysReadable()
    {
        var stripped = StripAndDropOriginal();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        await Assert.That(stripped.Count).IsGreaterThan(0);
        await Assert.That(stripped.Document.FirstChild.IsEmpty).IsFalse();
    }

    private static XmlDocumentTree StripAndDropOriginal() =>
        XsltWhitespaceStripper.Strip(XmlDocumentLoader.Load(Instance.AsSpan()), StripAll());
}
