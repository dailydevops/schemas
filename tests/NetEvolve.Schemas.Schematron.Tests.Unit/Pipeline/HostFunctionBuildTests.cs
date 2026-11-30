namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The public switch <c>WithHostFunction</c> (#1371): a host function that the caller registers for one validation, bound to a
/// namespace through the prefix of the schema or under its own expanded name, next to the stylesheet functions.
/// </summary>
public class HostFunctionBuildTests
{
    private const string Xpath2 = " queryBinding=\"xpath2\" schematronEdition=\"2025\"";
    private const string Xslt2 =
        " queryBinding=\"xslt2\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private static string Schema(string attributes, string test, string prefix = "h", string uri = "urn:host") =>
        Wrap(
            $"<ns prefix=\"{prefix}\" uri=\"{uri}\"/><ns prefix=\"f\" uri=\"urn:f\"/>"
                + "<pattern><rule context=\"a\"><assert test=\""
                + test
                + "\">Failed.</assert></rule></pattern>",
            attributes
        );

    // True when the string value of the first argument is "yes".
    private sealed class YesFunction(string ns) : XPathHostFunction(new XPathQName(ns, "yes"), 1, 1)
    {
        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            var item = invocation.Arguments[0].Count > 0 ? invocation.Arguments[0][0] : default;
            var text =
                item.TryGetNode(out var node) ? node.Node.StringValue
                : item.TryGetString(out var value) ? value
                : null;
            invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(text == "yes"));
            return XPathEvaluationStatus.Ok;
        }
    }

    [Test]
    [Arguments(Xpath2)]
    [Arguments(Xslt2)]
    public async Task WithPrefix_BindsTheFunctionToTheNamespaceThatTheSchemaDeclares(string attributes)
    {
        // The function itself carries another namespace; the prefix of the schema decides.
        var validator = Builder(Schema(attributes, "h:yes(.)"))
            .WithHostFunction(new YesFunction("urn:elsewhere"), "h")
            .BuildNow();

        await Assert.That(Validate(validator, "<a>yes</a>").IsValid).IsTrue();
        await Assert.That(Validate(validator, "<a>no</a>").IsValid).IsFalse();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    public async Task WithoutPrefix_RegistersTheFunctionUnderItsOwnExpandedName(string? prefix)
    {
        var validator = Builder(Schema(Xpath2, "x:yes(.)", "x", "urn:own"))
            .WithHostFunction(new YesFunction("urn:own"), prefix)
            .BuildNow();

        await Assert.That(Validate(validator, "<a>yes</a>").IsValid).IsTrue();
        await Assert.That(Validate(validator, "<a>no</a>").IsValid).IsFalse();
    }

    [Test]
    public async Task WithPrefix_FunctionAvailable_IsTrue()
    {
        var test = "if (function-available('h:yes')) then h:yes(.) else true()";
        var validator = Builder(Schema(Xslt2, test)).WithHostFunction(new YesFunction("urn:host"), "h").BuildNow();

        await Assert.That(Validate(validator, "<a>no</a>").IsValid).IsFalse();
    }

    [Test]
    public async Task WithPrefix_NextToAStylesheetFunction_BothResolve()
    {
        var schema = Wrap(
            "<ns prefix=\"h\" uri=\"urn:host\"/><ns prefix=\"f\" uri=\"urn:f\"/>"
                + "<xsl:function name=\"f:two\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:function>"
                + "<pattern><rule context=\"a\"><assert test=\"h:yes(f:two(string(.)))\">Failed.</assert></rule></pattern>",
            Xslt2
        );
        var validator = Builder(schema).WithHostFunction(new YesFunction("urn:host"), "h").BuildNow();

        await Assert.That(Validate(validator, "<a>yes</a>").IsValid).IsTrue();
    }

    [Test]
    public async Task NotRegistered_StaysTheUnknownFunctionError()
    {
        var failure = BuildFailure(Schema(Xpath2, "h:yes(.)"));

        await Assert.That(failure.Issues.Select(i => i.Code.ToString())).Contains("NES3202");
    }

    [Test]
    public async Task NullFunction_Throws() =>
        await Assert
            .That(() => Builder(Schema(Xpath2, "true()")).WithHostFunction(null!, "h"))
            .Throws<ArgumentNullException>();
}
