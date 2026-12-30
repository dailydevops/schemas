namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>fn:unparsed-binary($source as xs:string?) as xs:base64Binary?</c> under XPath 4.0: the octets of the resource that the reference
/// names, loaded through the resolver of the evaluation context. XPath 3.1 and lower do not know the function.
/// </summary>
public class UnparsedBinaryTests
{
    private const string T = "http://example.com/dir/t.bin";

    private static string Run(string expression, DocumentsHarness.FakeResolver? resolver, XPathVersion version) =>
        DocumentsHarness.Run(expression, resolver, version: version);

    private static DocumentsHarness.FakeResolver ServingBytes(params byte[] bytes) =>
        new DocumentsHarness.FakeResolver().Add(T, bytes);

    [Test]
    public async Task V40_RegistersTheFunctionWithOneArgument()
    {
        await Assert.That(DocumentsHarness.TryResolve("unparsed-binary", 1, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve("unparsed-binary", 0, out _, XPathVersion.V40)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve("unparsed-binary", 2, out _, XPathVersion.V40)).IsFalse();
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task EarlierVersions_DoNotRegisterTheFunction(XPathVersion version) =>
        await Assert.That(DocumentsHarness.TryResolve("unparsed-binary", 1, out _, version)).IsFalse();

    [Test]
    public async Task V40_ReturnsTheOctetsAsBase64Binary()
    {
        var resolver = ServingBytes(0x68, 0x65, 0x6C, 0x6C, 0x6F, 0xC2, 0xA0, 0x77, 0x6F, 0x72, 0x6C, 0x64);

        await Assert
            .That(Run($"string(unparsed-binary('{T}'))", resolver, XPathVersion.V40))
            .IsEqualTo("aGVsbG/CoHdvcmxk");
        await Assert
            .That(Run($"unparsed-binary('{T}') instance of xs:base64Binary", resolver, XPathVersion.V40))
            .IsEqualTo("true");
    }

    [Test]
    public async Task V40_KeepsBytesThatAreNoTextUnchanged()
    {
        var resolver = ServingBytes(0xFF, 0xFE, 0x00, 0x00);

        await Assert.That(Run($"string(unparsed-binary('{T}'))", resolver, XPathVersion.V40)).IsEqualTo("//4AAA==");
    }

    [Test]
    public async Task V40_AnEmptyResource_GivesAnEmptyBinary()
    {
        await Assert
            .That(Run($"string(unparsed-binary('{T}'))", ServingBytes(), XPathVersion.V40))
            .IsEqualTo(string.Empty);
        await Assert
            .That(Run($"unparsed-binary('{T}') instance of xs:base64Binary", ServingBytes(), XPathVersion.V40))
            .IsEqualTo("true");
    }

    [Test]
    public async Task V40_TheEmptySequence_GivesTheEmptySequence()
    {
        var resolver = ServingBytes(1);

        await Assert.That(Run("empty(unparsed-binary(()))", resolver, XPathVersion.V40)).IsEqualTo("true");
        await Assert.That(resolver.Requests).IsEmpty();
    }

    [Test]
    public async Task V40_AResourceThatIsNotThere_RaisesFOUT1170() =>
        await Assert
            .That(Run($"unparsed-binary('{T}x')", ServingBytes(1), XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");

    [Test]
    [Arguments("http://www.example.org/%gg")]
    [Arguments(":/")]
    [Arguments("C:\\\\file-might-exist.txt")]
    public async Task V40_AnInvalidReference_RaisesFOUT1170(string reference) =>
        await Assert
            .That(Run($"unparsed-binary('{reference}')", ServingBytes(1), XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");

    [Test]
    public async Task V40_ARelativeReferenceWithoutBase_RaisesFOUT1170() =>
        await Assert
            .That(Run("unparsed-binary('t.bin')", ServingBytes(1), XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");

    [Test]
    public async Task V40_WithoutResolver_RaisesFOUT1170() =>
        await Assert.That(Run($"unparsed-binary('{T}')", null, XPathVersion.V40)).IsEqualTo("error:FOUT1170");

    [Test]
    public async Task V40_TheDenyAllResolver_RaisesFOUT1170()
    {
        var deny = XPathResourceResolverAdapter.Wrap(DenyAllResourceResolver.Instance);

        await Assert
            .That(DocumentsHarness.Run($"unparsed-binary('{T}')", deny, version: XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");
    }

    [Test]
    public async Task V40_AnArgumentThatIsNoString_RaisesXPTY0004() =>
        await Assert.That(Run("unparsed-binary(1)", ServingBytes(1), XPathVersion.V40)).IsEqualTo("error:XPTY0004");

    [Test]
    public async Task V40_TheResolverIsAskedOncePerResource_AlsoForTheTextFunction()
    {
        var resolver = ServingBytes(0x61, 0x62);

        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}') || string(unparsed-binary('{T}')) || unparsed-text('{T}')",
                    resolver,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("abYWI=ab");
        await Assert.That(resolver.Requests).Count().IsEqualTo(1);
    }
}
