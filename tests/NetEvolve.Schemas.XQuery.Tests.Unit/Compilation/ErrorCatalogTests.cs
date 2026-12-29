namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Errors;

public class ErrorCatalogTests
{
    [Test]
    [Arguments("XPST0003", XPathErrorKind.Static)]
    [Arguments("XQST0031", XPathErrorKind.Static)]
    [Arguments("XQST0087", XPathErrorKind.Static)]
    [Arguments("XQST0090", XPathErrorKind.Static)]
    [Arguments("XQDY0025", XPathErrorKind.Dynamic)]
    [Arguments("XQDY0044", XPathErrorKind.Dynamic)]
    [Arguments("XQDY0101", XPathErrorKind.Dynamic)]
    [Arguments("XQDY0102", XPathErrorKind.Dynamic)]
    [Arguments("XQTY0024", XPathErrorKind.Type)]
    [Arguments("XQTY0030", XPathErrorKind.Type)]
    public async Task CreateDiagnostic_CataloguedCode_CarriesTheCodeAndTheKindOfItsFamily(
        string code,
        XPathErrorKind kind
    )
    {
        var diagnostic = XQueryErrors.CreateDiagnostic(code, "message", 3, 4);

        await Assert.That(diagnostic.Code).IsEqualTo(code);
        await Assert.That(diagnostic.Kind).IsEqualTo(kind);
        await Assert.That(diagnostic.Message).IsEqualTo("message");
        await Assert.That(diagnostic.Offset).IsEqualTo(3);
        await Assert.That(diagnostic.Length).IsEqualTo(4);
    }

    [Test]
    public async Task CreateException_WrapsTheDiagnostic()
    {
        var exception = XQueryErrors.CreateException(XQueryErrorCodes.IllegalCharacterReference, "bad", 1, 2);

        await Assert.That(exception).IsTypeOf<XPathException>();
        await Assert.That(exception.Diagnostic.Code).IsEqualTo("XQST0090");
    }

    [Test]
    public async Task Catalog_EveryEntry_BelongsToAFamilyThisPackageRaises()
    {
        await Assert.That(XQueryErrorCatalog.All.Count).IsGreaterThan(20);
        foreach (var entry in XQueryErrorCatalog.All)
        {
            var family = entry.Code.Substring(0, 4);
            await Assert.That(family is "XPST" or "XQST" or "XQDY" or "XQTY").IsTrue();
            await Assert.That(entry.Code.Length).IsEqualTo(8);
            await Assert.That(entry.Description).IsNotEmpty();
        }
    }

    [Test]
    public async Task Catalog_Codes_AreUniqueAndSorted()
    {
        var codes = XQueryErrorCatalog.All.Select(static e => e.Code).ToArray();

        await Assert.That(codes.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(codes.Length);
        await Assert.That(codes.OrderBy(static c => c, StringComparer.Ordinal).ToArray()).IsEquivalentTo(codes);
    }

    [Test]
    [Arguments("XQST0031")]
    [Arguments("XQST0087")]
    [Arguments("XQST0090")]
    [Arguments("XPST0003")]
    public async Task Catalog_CodesOfThisSlice_AreListed(string code) =>
        await Assert.That(XQueryErrorCatalog.All.Any(e => e.Code == code)).IsTrue();

    [Test]
    public async Task CreateDiagnostic_CodeOutsideTheCatalog_Throws()
    {
        _ = Assert.Throws<ArgumentException>(() => XQueryErrors.CreateDiagnostic("XQST9999", "m", 0, 0));
        _ = Assert.Throws<ArgumentException>(() => XQueryErrors.CreateDiagnostic("FOAR0001", "m", 0, 0));
        await Task.CompletedTask;
    }

    [Test]
    public async Task CreateDiagnostic_NullArguments_Throw()
    {
        _ = Assert.Throws<ArgumentNullException>(() => XQueryErrors.CreateDiagnostic(null!, "m", 0, 0));
        _ = Assert.Throws<ArgumentNullException>(() => XQueryErrors.CreateDiagnostic("XPST0003", null!, 0, 0));
        await Task.CompletedTask;
    }

    [Test]
    public async Task Constants_HaveTheSpecifiedCodes()
    {
        await Assert.That(XQueryErrorCodes.Syntax).IsEqualTo("XPST0003");
        await Assert.That(XQueryErrorCodes.UnsupportedVersion).IsEqualTo("XQST0031");
        await Assert.That(XQueryErrorCodes.UnsupportedEncoding).IsEqualTo("XQST0087");
        await Assert.That(XQueryErrorCodes.IllegalCharacterReference).IsEqualTo("XQST0090");
    }
}
