namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A rule context and an <c>xsl:key</c> match pattern that start with <c>id()</c> (#67) compile in a schema. An instance of the
/// validator has no DTD, so no attribute is of type ID and the pattern never fires; the match on an ID-typed tree is covered
/// by the pattern tests.
/// </summary>
public class IdContextRunTests
{
    private const string Attributes =
        " queryBinding=\"xslt2\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Document = "<doc><item id=\"x\"><c n=\"1\"/></item></doc>";

    [Test]
    [Arguments("id('x')")]
    [Arguments("id('x')/c")]
    [Arguments("id('x')//c")]
    [Arguments("id('x')/c/@n")]
    [Arguments("id($v)/c")]
    [Arguments("id('x') | item")]
    public async Task RuleContext_StartsWithId_CompilesAndDoesNotFireWithoutIdTyping(string context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var validator = Build(
            Wrap(
                "<let name=\"v\" value=\"'x'\"/><pattern id=\"p\"><rule context=\""
                    + context
                    + "\"><assert test=\"false()\">hit</assert></rule></pattern>",
                Attributes
            )
        );

        var result = Validate(validator, Document);

        // The union alternative "item" matches the element without a declaration of the ID.
        await Assert.That(result.Issues.Count).IsEqualTo(context.Contains("| item", StringComparison.Ordinal) ? 1 : 0);
    }

    [Test]
    public async Task XslKeyMatch_StartsWithId_CompilesAndIndexesNothingWithoutIdTyping()
    {
        var validator = Build(
            Wrap(
                "<xsl:key name=\"c\" match=\"id('x')//c\" use=\"@n\"/>"
                    + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"empty(key('c', '1'))\">Failed.</assert></rule></pattern>",
                Attributes
            )
        );

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }
}
