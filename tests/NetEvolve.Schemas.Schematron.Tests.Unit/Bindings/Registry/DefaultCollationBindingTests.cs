namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Registry;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The default collation of a scope (#1576): the binding takes the first URI of the list that its static context knows, applies it to
/// the expressions of the scope, and gives the collation to an instruction that compares strings itself.
/// </summary>
public class DefaultCollationBindingTests
{
    private const string BaseUri = "file:///schema.sch";
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static readonly XPathNode Document = new(XmlDocumentLoader.Load("<r/>".AsSpan()).Document);

    private static QueryStaticScope Scope(string? defaultCollation) =>
        new([], [], BaseUri, SchematronEdition.Iso2016, defaultCollation: defaultCollation);

    private static XPathQueryBinding Binding() =>
        new("xpath2", allowsXsltInstructions: false, extension: AddCaseBlind);

    private static XPathStaticContext AddCaseBlind(
        IQueryBinding binding,
        XPathStaticContext statics,
        out XPathHostRequirements activeHost
    )
    {
        activeHost = XPathEngine.AllSlots;
        return statics.ToBuilder().WithCollation(new CaseBlindCollation()).Build();
    }

    private static bool Evaluate(XPathQueryBinding binding, string text, QueryStaticScope scope)
    {
        var compiled = binding.TryCompile(
            text.AsSpan(),
            QueryExpressionKind.Boolean,
            scope,
            out var expression,
            out var problem
        );
        if (!compiled)
        {
            throw new InvalidOperationException(problem.Message);
        }

        var run = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), CancellationToken.None);
        var status = run.TryEvaluateBoolean(expression, new QueryFocus(Document, 1, 1), out var value);
        return status == QueryStatus.Ok ? value : throw new InvalidOperationException(run.GetProblem().Message);
    }

    [Test]
    [Arguments(null, false)]
    [Arguments(CaseBlindCollation.UriText, true)]
    [Arguments("  http://example.com/unknown \t " + CaseBlindCollation.UriText + " ", true)]
    [Arguments(Codepoint + " " + CaseBlindCollation.UriText, false)]
    public async Task Compile_UsesTheFirstSupportedCollationOfTheList(string? list, bool equal)
    {
        await Assert.That(Evaluate(Binding(), "'a' = 'A'", Scope(list))).IsEqualTo(equal);
        await Assert.That(Evaluate(Binding(), "compare('a', 'A') = 0", Scope(list))).IsEqualTo(equal);
    }

    [Test]
    public async Task Compile_ScopesWithTheSameNamespacesAndBaseUri_KeepTheirOwnCollation()
    {
        var binding = Binding();

        await Assert.That(Evaluate(binding, "'a' = 'A'", Scope(CaseBlindCollation.UriText))).IsTrue();
        await Assert.That(Evaluate(binding, "'a' = 'A'", Scope(null))).IsFalse();
        await Assert.That(Evaluate(binding, "'a' = 'A'", Scope(CaseBlindCollation.UriText))).IsTrue();
    }

    [Test]
    public async Task DefaultCollationOf_GivesTheFirstSupportedCollation_AndNullForNoneOrAnUnsupportedList()
    {
        var binding = Binding();

        await Assert.That(binding.DefaultCollationOf(Scope(null))).IsNull();
        await Assert.That(binding.DefaultCollationOf(Scope("urn:unknown"))).IsNull();
        await Assert.That(binding.DefaultCollationOf(Scope("   "))).IsNull();
        await Assert.That(binding.DefaultCollationOf(Scope("urn:unknown " + Codepoint))!.Uri).IsEqualTo(Codepoint);
        await Assert
            .That(binding.DefaultCollationOf(Scope(CaseBlindCollation.UriText + " " + Codepoint))!.Uri)
            .IsEqualTo(CaseBlindCollation.UriText);
    }

    [Test]
    public async Task DefaultCollationOf_ResolvesARelativeUriAgainstTheBaseUri()
    {
        var binding = Binding();

        await Assert.That(binding.DefaultCollationOf(Scope("collations/case-blind"))).IsNull();
        await Assert
            .That(
                binding
                    .DefaultCollationOf(
                        new QueryStaticScope(
                            [],
                            [],
                            "http://example.com/doc.xml",
                            SchematronEdition.Iso2016,
                            defaultCollation: "collations/case-blind"
                        )
                    )!
                    .Uri
            )
            .IsEqualTo(CaseBlindCollation.UriText);
    }

    [Test]
    public async Task Scope_WithDefaultCollation_KeepsTheOtherParts()
    {
        var scope = Scope(null).WithDefaultElementNamespace("urn:x").WithDefaultCollation(" urn:c ");

        await Assert.That(scope.DefaultCollation).IsEqualTo("urn:c");
        await Assert.That(scope.DefaultElementNamespace).IsEqualTo("urn:x");
        await Assert.That(scope.WithBase("file:///other.sch").DefaultCollation).IsEqualTo("urn:c");
        await Assert.That(scope.WithDefaultElementNamespace("urn:y").DefaultCollation).IsEqualTo("urn:c");
        await Assert.That(scope.WithDefaultCollation(string.Empty).DefaultCollation).IsNull();
    }
}
