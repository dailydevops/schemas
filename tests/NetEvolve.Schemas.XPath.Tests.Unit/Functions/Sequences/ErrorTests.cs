namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:error</c> (Functions and Operators 1.0, 3.1.1): raises the error of its code, with FOER0000 as the default.</summary>
public class ErrorTests
{
    private static XdmSequence Code(string? namespaceName, string local) =>
        XdmSequence.Create(XdmItem.FromQName(new XdmQName(new XsdQName(namespaceName, local), null)));

    private static XPathException Raise(params XdmSequence[] arguments) =>
        Assert.Throws<XPathException>(() => SequencesHarness.CallWith("error", arguments));

    [Test]
    public async Task Error_IsRegisteredForZeroToThreeArguments()
    {
        for (var arity = 0; arity <= 4; arity++)
        {
            await Assert.That(SequencesHarness.TryResolve("error", arity, out _)).IsEqualTo(arity <= 3);
        }
    }

    [Test]
    public async Task Error_WithoutArguments_RaisesFoer0000()
    {
        var failure = Raise();

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("FOER0000");
        await Assert.That(failure.Diagnostic.Kind).IsEqualTo(XPathErrorKind.Function);
    }

    [Test]
    public async Task Error_WithEmptyCodeAsTheOnlyArgument_RaisesXpty0004() =>
        await Assert.That(Raise(XdmSequence.Empty).Diagnostic.Code).IsEqualTo("XPTY0004");

    [Test]
    public async Task Error_WithEmptyCodeAsTheOnlyArgumentUnderXPath31_RaisesFoer0000()
    {
        _ = FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31).Build(),
            new XPathQName(SequencesHarness.FunctionNamespace, "error"),
            1,
            XPathHostRequirements.None,
            out var function
        );
        using var context = new XPathEvaluationContext();

        var failure = Assert.Throws<XPathException>(() => function!.Call(context, [XdmSequence.Empty]));

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("FOER0000");
    }

    [Test]
    public async Task Error_WithEmptyCodeAndDescription_RaisesFoer0000() =>
        await Assert
            .That(Raise(XdmSequence.Empty, XdmSequence.Create(XdmItem.FromString("it broke"))).Diagnostic.Code)
            .IsEqualTo("FOER0000");

    [Test]
    public async Task Error_WithCode_RaisesThatCodeInItsNamespace()
    {
        var standard = Raise(Code(XPathErrorCode.StandardNamespace, "FOAR0001")).Diagnostic;
        var custom = Raise(Code("urn:x", "boom")).Diagnostic;
        var unqualified = Raise(Code(null, "boom")).Diagnostic;

        await Assert.That(standard.QName).IsEqualTo(new XPathErrorCode("FOAR0001"));
        await Assert.That(custom.QName).IsEqualTo(new XPathErrorCode("urn:x", "boom"));
        await Assert.That(custom.Kind).IsEqualTo(XPathErrorKind.Function);
        await Assert.That(unqualified.QName).IsEqualTo(new XPathErrorCode(string.Empty, "boom"));
    }

    [Test]
    public async Task Error_WithDescription_UsesItAsTheMessage()
    {
        var failure = Raise(Code("urn:x", "boom"), XdmSequence.Create(XdmItem.FromString("it broke")));

        await Assert.That(failure.Diagnostic.Message).IsEqualTo("it broke");
        await Assert.That(failure.Message).IsEqualTo("it broke");
    }

    [Test]
    public async Task Error_WithErrorObject_StillRaisesTheCode()
    {
        var failure = Raise(
            Code("urn:x", "boom"),
            XdmSequence.Create(XdmItem.FromString("d")),
            XdmSequence.Create(XdmItem.FromString("object"))
        );

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("{urn:x}boom");
    }

    [Test]
    public async Task Error_WithACodeThatIsNoQName_RaisesXpty0004() =>
        await Assert
            .That(Raise(XdmSequence.Create(XdmItem.FromString("FOER0000"))).Diagnostic.Code)
            .IsEqualTo("XPTY0004");

    [Test]
    public async Task Error_CodeOutsideTheTable_UsesTheCodeAsTheMessage() =>
        await Assert.That(Raise(Code("urn:x", "boom")).Diagnostic.Message).IsEqualTo("{urn:x}boom");

    [Test]
    public async Task Error_WithErrorObject_CarriesItOnTheException()
    {
        var failure = Raise(
            Code("urn:x", "boom"),
            XdmSequence.Create(XdmItem.FromString("it broke")),
            XdmSequence.Create(XdmItem.FromString("payload"))
        );

        await Assert.That(failure.Diagnostic.QName).IsEqualTo(new XPathErrorCode("urn:x", "boom"));
        await Assert.That(failure.Diagnostic.Message).IsEqualTo("it broke");
        await Assert.That(SequencesHarness.Show(failure.ErrorObject!.Value)).IsEqualTo("string:payload");
    }

    [Test]
    public async Task Error_WithoutErrorObject_LeavesItNull() =>
        await Assert.That(Raise(Code("urn:x", "boom")).ErrorObject).IsNull();

    [Test]
    public async Task XPathException_WithCodeMessageAndErrorObject_BuildsTheDiagnosticAndKeepsTheObject()
    {
        var standard = new XPathException("FOER0000", "m", XdmSequence.Empty);
        var custom = new XPathException("{urn:x}boom", "m", null);

        await Assert.That(standard.Diagnostic.QName).IsEqualTo(new XPathErrorCode("FOER0000"));
        await Assert.That(standard.Diagnostic.Kind).IsEqualTo(XPathErrorKind.Function);
        await Assert.That(standard.Message).IsEqualTo("m");
        await Assert.That(standard.ErrorObject).IsNotNull();
        await Assert.That(custom.Diagnostic.QName).IsEqualTo(new XPathErrorCode("urn:x", "boom"));
        await Assert.That(custom.ErrorObject).IsNull();
    }
}
