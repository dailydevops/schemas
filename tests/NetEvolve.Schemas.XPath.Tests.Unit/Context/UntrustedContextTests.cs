namespace NetEvolve.Schemas.XPath.Tests.Unit.Context;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The context of code that is not trusted: the host slots that it shares with the host, and the function items that it creates. All data is synthetic.</summary>
public class UntrustedContextTests
{
    [Test]
    public async Task HostSlots_ThatStayShared_ReadAndWriteTheSlotsOfTheHost(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XPathEvaluationContext();
        var host = context.Host;
        context.Sandboxed = true;
        var restricted = context.Host;
        var formats = new Formats();
        var validator = new Validator();
        var pool = new DocumentPool();
        Action<string, XdmSequence> trace = static (_, _) => { };

        restricted.DecimalFormats = formats;
        restricted.Trace = trace;
        restricted.Documents = pool;
        restricted.ExpressionValidator = validator;

        await Assert.That(host.DecimalFormats).IsSameReferenceAs(formats);
        await Assert.That(host.Trace).IsSameReferenceAs(trace);
        await Assert.That(host.Documents).IsSameReferenceAs(pool);
        await Assert.That(host.ExpressionValidator).IsSameReferenceAs(validator);
        await Assert.That(restricted.DecimalFormats).IsSameReferenceAs(formats);
        await Assert.That(restricted.Trace).IsSameReferenceAs(trace);
        await Assert.That(restricted.Documents).IsSameReferenceAs(pool);
        await Assert.That(restricted.ExpressionValidator).IsSameReferenceAs(validator);
    }

    [Test]
    public async Task FunctionItem_CreatedWithoutAModuleProvider_StaysRestricted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        using var context = new XPathEvaluationContext { ResourceResolver = documents };
        context.Sandboxed = true;
        var created = ArrowFixture.Compile("doc#1").Evaluate(context);
        context.Sandboxed = false;
        _ = created[0].TryGetFunction(out var function);

        var code = string.Empty;
        try
        {
            _ = function!.Invoke(context, [XdmSequence.Create(XdmItem.FromString("urn:synthetic:sbx:d"))]);
        }
        catch (XPathException exception)
        {
            code = exception.Diagnostic.Code;
        }

        await Assert.That(code).IsEqualTo("FODC0002");
        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    private sealed class Formats : IXPathDecimalFormatProvider
    {
        public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
        {
            format = null;
            return false;
        }
    }

    private sealed class Validator : IXPathDocumentValidator
    {
        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    private sealed class CountingResolver : IXPathResourceResolver
    {
        public int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ResourceResult.Found(Encoding.UTF8.GetBytes("<d/>"), request.ResolvedUri ?? request.Reference);
        }
    }
}
