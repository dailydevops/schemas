namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A rule context rooted at a variable reference (#1091, XSLT 3.0 section 5.5): the
/// node, its parent, or after <c>//</c> an ancestor must be one of the nodes of the variable.
/// </summary>
public class VariableRootedPatternRunTests
{
    private const string Xsl = " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Let = "<let name=\"v\" value=\"/doc/item[@id = 'x']\"/>";

    private const string Document =
        "<doc><item id=\"x\"><c n=\"1\"/><g><c n=\"2\"/></g></item><item id=\"y\"><c n=\"3\"/></item>"
        + "<item id=\"x\"><c n=\"4\"/></item><other><c n=\"5\"/></other></doc>";

    private static ISchematronValidator Context(string context, string binding = "xslt2") =>
        Build(
            Wrap(
                Let
                    + $"<pattern id=\"p\"><rule context=\"{context}\"><assert test=\"false()\">hit</assert></rule></pattern>",
                $" queryBinding=\"{binding}\" schematronEdition=\"2025\"{Xsl}"
            )
        );

    [Test]
    [Arguments("$v", 2)]
    [Arguments("$v/c", 2)]
    [Arguments("$v/*", 3)]
    [Arguments("$v/c/@n", 2)]
    [Arguments("$v//c", 3)]
    [Arguments("$v//@n", 3)]
    [Arguments("$v/g/c", 1)]
    [Arguments("$v/c[@n = '4']", 1)]
    [Arguments("$v/c | other/c", 3)]
    public async Task RuleContext_StartsWithVariable_MatchesTheNodesBelowTheVariableOnes(
        string context,
        int expected
    ) => await Assert.That(Validate(Context(context), Document).Issues.Count).IsEqualTo(expected);

    [Test]
    [Arguments("xslt")]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task RuleContext_StartsWithVariable_IsAcceptedUnderTheXsltBindings(string binding) =>
        await Assert.That(Validate(Context("$v//c", binding), Document).Issues.Count).IsEqualTo(3);

    [Test]
    [Arguments("xpath")]
    [Arguments("xpath2")]
    public async Task RuleContext_StartsWithVariable_IsRejectedUnderTheXPathBindings(string binding)
    {
        var exception = await Assert.That(() => Context("$v//c", binding)).Throws<SchemaCompilationException>();

        await Assert.That(exception!.Message).Contains("NES3203");
    }

    // Predicates on the variable (#1641): a positional predicate counts within the sequence of the variable.
    [Test]
    [Arguments("$v[c]", 2)]
    [Arguments("$v[@id = 'y']", 0)]
    [Arguments("$v[1]", 1)]
    [Arguments("$v[2]", 1)]
    [Arguments("$v[3]", 0)]
    [Arguments("$v[last()]/c", 1)]
    [Arguments("$v[1]/c", 1)]
    [Arguments("$v[c/@n = '4']/c", 1)]
    [Arguments("$v[c]//c", 3)]
    [Arguments("$v[@id = 'x'][2]//@n", 1)]
    public async Task RuleContext_VariableWithPredicates_MatchesTheNodesOfTheFilteredSequence(
        string context,
        int expected
    ) => await Assert.That(Validate(Context(context), Document).Issues.Count).IsEqualTo(expected);

    // A function call as the start (#1641): root(.) is evaluated with the candidate node as the context item.
    [Test]
    [Arguments("root(.)/doc", 1)]
    [Arguments("root(.)//c", 5)]
    [Arguments("root(.)/doc/other/c", 1)]
    [Arguments("root(.)/doc/item[1]/c", 1)]
    [Arguments("root(.)//g/c", 1)]
    [Arguments("root(.)", 1)]
    [Arguments("root(.)/a", 0)]
    public async Task RuleContext_StartsWithFunctionCall_MatchesTheNodesBelowTheResultNodes(
        string context,
        int expected
    ) => await Assert.That(Validate(Context(context), Document).Issues.Count).IsEqualTo(expected);

    [Test]
    public async Task RuleContext_StartsWithDoc_MatchesOnlyNodesOfThatDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var files = new NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion.FakeResources().Add(
            "file:///schemas/codes.xml",
            "<codes><c>A</c></codes>"
        );
        var schema = Wrap(
            "<pattern id=\"p\"><rule context=\"doc('codes.xml')//c\"><assert test=\"false()\">hit</assert></rule></pattern>",
            " queryBinding=\"xslt2\" schematronEdition=\"2025\"" + Xsl
        );
        var validator = await SchemaValidator
            .ForSchematron(schema, "file:///schemas/rules.sch")
            .WithResolver(files)
            .BuildAsync(cancellationToken);

        await Assert.That(Validate(validator, Document).Issues.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("$v[@id]/c")]
    [Arguments("root(.)/doc")]
    public async Task RuleContext_GeneralStart_IsRejectedUnderTheXPathBindings(string context)
    {
        var exception = await Assert.That(() => Context(context, "xpath2")).Throws<SchemaCompilationException>();

        await Assert.That(exception!.Message).Contains("NES3203");
    }
}
