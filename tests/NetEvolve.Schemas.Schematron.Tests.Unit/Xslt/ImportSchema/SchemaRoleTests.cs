namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.ImportSchema;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Diagnostics;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The schema roles of XSLT 4.0 (draft, section "Multiple Schemas", #2907, design #51): <c>role</c> on <c>xsl:import-schema</c> and the
/// standard attribute <c>[xsl:]schema-role</c>. An element that is in the scope of a role sees the schemas of that role and no others;
/// the importer never learns the role. Under <c>xslt3</c> both attributes stay without effect.
/// </summary>
public class SchemaRoleTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Urn = "urn:role-test";

    // The three schema documents of the tests; each declares the elements that its name lists.
    private static readonly Dictionary<string, string[]> Declared = new(StringComparer.Ordinal)
    {
        ["file:///red.xsd"] = ["red", "shared"],
        ["file:///blue.xsd"] = ["blue", "shared"],
        ["file:///plain.xsd"] = ["plain"],
    };

    private sealed class Declaration(XPathQName name) : IXPathElementDeclaration
    {
        public XPathQName Name { get; } = name;

        public XPathQName TypeName => default;

        public bool IsNillable => false;

        public XPathQName? SubstitutionGroupHead => null;

        public bool BlocksSubstitution => false;
    }

    private sealed class Provider(string[] elements) : IXPathSchemaProvider
    {
        public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
        {
            type = null;
            return false;
        }

        public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
        {
            var found = Array.IndexOf(elements, name.LocalName) >= 0 && name.NamespaceName == Urn;
            declaration = found ? new Declaration(name) : null;
            return found;
        }

        public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
        {
            declaration = null;
            return false;
        }
    }

    private sealed class Importer : ISchematronSchemaImporter
    {
        internal List<string> SystemIds { get; } = [];

        public IXPathSchemaProvider Import(SchematronSchemaImportRequest request)
        {
            SystemIds.Add(request.SystemId);
            return new Provider(Declared[request.SystemId]);
        }
    }

    private static InMemoryResourceResolver Files() =>
        new InMemoryResourceResolver()
            .Add("file:///red.xsd", Encoding.UTF8.GetBytes("<red/>"))
            .Add("file:///blue.xsd", Encoding.UTF8.GetBytes("<blue/>"))
            .Add("file:///plain.xsd", Encoding.UTF8.GetBytes("<plain/>"));

    private static string Schema(string body, string binding = "xslt4") =>
        Wrap(
            "<ns prefix=\"t\" uri=\"urn:role-test\"/>"
                + body
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">F.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:t=\"{Urn}\""
        );

    private static string Red(string attributes = "") =>
        $"<xsl:import-schema role=\"red\" namespace=\"{Urn}\" schema-location=\"red.xsd\" {attributes}/>";

    private static string Blue(string attributes = "") =>
        $"<xsl:import-schema role=\"blue\" namespace=\"{Urn}\" schema-location=\"blue.xsd\" {attributes}/>";

    private static string Plain(string attributes = "") =>
        $"<xsl:import-schema namespace=\"{Urn}\" schema-location=\"plain.xsd\" {attributes}/>";

    // A function whose body tests for a schema-element; it compiles only when the role in scope declares the element. The role
    // attribute goes on the xsl:sequence that holds the test.
    private static string Variable(string name, string element, string roleAttribute = "") =>
        $"<xsl:function name=\"t:{name}\" as=\"item()*\"><xsl:sequence select=\"(1) instance of schema-element(t:{element})\" {roleAttribute}/></xsl:function>";

    private static (Importer Importer, SchematronValidatorBuilder Builder) Create(string schema, string? module = null)
    {
        var importer = new Importer();
        var files = Files();
        if (module is not null)
        {
            _ = files.Add("file:///module.xsl", Encoding.UTF8.GetBytes(module));
        }

        var options = new SchematronCompileOptions(allowDynamicEvaluation: true);
        var builder = SchemaValidator.ForSchematron(schema.AsSpan(), SchemaSystemId, options);
        return (importer, builder.WithResolver(files).WithSchemaImporter(importer));
    }

    private static bool Compiles(string schema, string? module = null)
    {
        var (_, builder) = Create(schema, module);
        try
        {
            _ = builder.BuildNow();
            return true;
        }
        catch (SchemaCompilationException)
        {
            return false;
        }
    }

    [Test]
    public async Task SchemaRole_ResolvesTheDeclarationsOfItsRole() =>
        await Assert.That(Compiles(Schema(Red() + Variable("v", "red", "schema-role=\"red\"")))).IsTrue();

    [Test]
    public async Task SchemaRole_DoesNotSeeTheDeclarationsOfAnotherRole() =>
        await Assert.That(Compiles(Schema(Red() + Blue() + Variable("v", "red", "schema-role=\"blue\"")))).IsFalse();

    [Test]
    public async Task SchemaRole_DoesNotSeeTheDefaultImports() =>
        await Assert.That(Compiles(Schema(Red() + Plain() + Variable("v", "plain", "schema-role=\"red\"")))).IsFalse();

    [Test]
    public async Task WithoutASchemaRole_TheDefaultImportsAreSeen_AndTheRoleImportsAreNot()
    {
        await Assert.That(Compiles(Schema(Red() + Plain() + Variable("v", "plain")))).IsTrue();
        await Assert.That(Compiles(Schema(Red() + Plain() + Variable("v", "red")))).IsFalse();
    }

    [Test]
    public async Task TheSameElementNameInTwoRoles_ResolvesInEach() =>
        await Assert
            .That(
                Compiles(
                    Schema(
                        Red()
                            + Blue()
                            + Variable("one", "shared", "schema-role=\"red\"")
                            + Variable("two", "shared", "schema-role=\"blue\"")
                    )
                )
            )
            .IsTrue();

    [Test]
    public async Task TheSameExpressionInTwoRoles_IsCompiledAgainstEachRole()
    {
        var red = Variable("one", "red", "schema-role=\"red\"");
        var blueSeesRed = Variable("two", "red", "schema-role=\"blue\"");

        await Assert.That(Compiles(Schema(Red() + Blue() + red + blueSeesRed))).IsFalse();
        await Assert.That(Compiles(Schema(Red() + Blue() + blueSeesRed + red))).IsFalse();
    }

    [Test]
    public async Task OnlyRoleImports_NoDefaultImport_AreEnough() =>
        await Assert.That(Compiles(Schema(Blue() + Variable("v", "blue", "schema-role=\"blue\"")))).IsTrue();

    [Test]
    public async Task SchemaRole_AppliesToTheAsAttributeOfTheElement()
    {
        var inRole = "<xsl:variable name=\"v\" as=\"schema-element(t:red)?\" select=\"()\" schema-role=\"red\"/>";
        var outOfRole = "<xsl:variable name=\"v\" as=\"schema-element(t:red)?\" select=\"()\" schema-role=\"blue\"/>";
        inRole = Function(string.Empty, inRole + "<xsl:sequence select=\"$v\"/>");
        outOfRole = Function(string.Empty, outOfRole + "<xsl:sequence select=\"$v\"/>");

        await Assert.That(Compiles(Schema(Red() + Blue() + inRole))).IsTrue();
        await Assert.That(Compiles(Schema(Red() + Blue() + outOfRole))).IsFalse();
    }

    private static string Function(string attributes, string body) =>
        $"<xsl:function name=\"t:f\" as=\"item()*\" {attributes}>{body}</xsl:function>";

    [Test]
    public async Task SchemaRole_IsInheritedByTheDescendants() =>
        await Assert
            .That(
                Compiles(
                    Schema(
                        Red()
                            + Blue()
                            + Function(
                                "schema-role=\"red\"",
                                "<xsl:if test=\"true()\"><xsl:sequence select=\"(1) instance of schema-element(t:red)\"/></xsl:if>"
                            )
                    )
                )
            )
            .IsTrue();

    [Test]
    public async Task SchemaRole_IsInheritedByTheDescendants_AndTheDescendantsDoNotSeeAnotherRole() =>
        await Assert
            .That(
                Compiles(
                    Schema(
                        Red()
                            + Blue()
                            + Function(
                                "schema-role=\"red\"",
                                "<xsl:if test=\"true()\"><xsl:sequence select=\"(1) instance of schema-element(t:blue)\"/></xsl:if>"
                            )
                    )
                )
            )
            .IsFalse();

    [Test]
    public async Task SchemaRole_OfAChild_OverridesTheRoleOfTheAncestor()
    {
        var overridden = Function(
            "schema-role=\"red\"",
            "<xsl:sequence schema-role=\"blue\" select=\"(1) instance of schema-element(t:blue)\"/>"
        );
        var notOverridden = Function(
            "schema-role=\"red\"",
            "<xsl:sequence schema-role=\"blue\" select=\"(1) instance of schema-element(t:red)\"/>"
        );

        await Assert.That(Compiles(Schema(Red() + Blue() + overridden))).IsTrue();
        await Assert.That(Compiles(Schema(Red() + Blue() + notOverridden))).IsFalse();
    }

    [Test]
    public async Task SchemaRole_OnTheRootOfAnIncludedModule_IsInheritedByItsDeclarations()
    {
        // The module root is a real stylesheet element, and the role is the one that the including schema imported.
        var module =
            $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:t=\"{Urn}\" schema-role=\"red\">{Variable("g", "red")}</xsl:stylesheet>";
        var wrong = module.Replace("schema-role=\"red\"", "schema-role=\"blue\"", StringComparison.Ordinal);
        var schema = Schema(Red() + Blue() + "<xsl:include href=\"module.xsl\"/>");

        await Assert.That(Compiles(schema, module)).IsTrue();
        await Assert.That(Compiles(schema, wrong)).IsFalse();
    }

    // The parent compiles these children in its own scope (#3079); each has the only schema-role of its stylesheet, and it declares
    // the element that the expression of the child needs.
    [Test]
    [Arguments("<xsl:choose><xsl:when test=\"{E}\" {R}>1</xsl:when></xsl:choose>")]
    [Arguments(
        "<xsl:choose><xsl:when test=\"false()\"/><xsl:otherwise {R}><xsl:sequence select=\"{E}\"/></xsl:otherwise></xsl:choose>"
    )]
    [Arguments("<xsl:switch select=\"1\"><xsl:when test=\"{E}\" {R}>1</xsl:when></xsl:switch>")]
    [Arguments(
        "<xsl:switch select=\"1\"><xsl:when test=\"1\">1</xsl:when><xsl:otherwise {R} select=\"{E}\"/></xsl:switch>"
    )]
    [Arguments("<xsl:for-each select=\"1\"><xsl:sort select=\"{E}\" {R}/>1</xsl:for-each>")]
    [Arguments("<xsl:for-each-group select=\"1\" group-by=\".\"><xsl:sort select=\"{E}\" {R}/></xsl:for-each-group>")]
    [Arguments("<xsl:perform-sort select=\"1\"><xsl:sort select=\"{E}\" {R}/></xsl:perform-sort>")]
    [Arguments(
        "<xsl:apply-templates select=\"()\"><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:apply-templates>"
    )]
    [Arguments("<xsl:next-match><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:next-match>")]
    [Arguments("<xsl:apply-imports><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:apply-imports>")]
    [Arguments("<xsl:evaluate xpath=\"'1'\"><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:evaluate>")]
    [Arguments("<xsl:iterate select=\"1\"><xsl:param name=\"p\" select=\"{E}\" {R}/>1</xsl:iterate>")]
    [Arguments(
        "<xsl:iterate select=\"1\"><xsl:param name=\"p\" select=\"1\"/><xsl:next-iteration><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:next-iteration></xsl:iterate>"
    )]
    [Arguments("<xsl:iterate select=\"1\"><xsl:on-completion {R} select=\"{E}\"/>1</xsl:iterate>")]
    [Arguments("<xsl:try><xsl:sequence select=\"1\"/><xsl:catch {R} select=\"{E}\"/></xsl:try>")]
    [Arguments(
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:matching-substring {R} select=\"{E}\"/></xsl:analyze-string>"
    )]
    [Arguments(
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:non-matching-substring {R} select=\"{E}\"/></xsl:analyze-string>"
    )]
    [Arguments(
        "<xsl:merge><xsl:merge-source select=\"{E}\" {R}><xsl:merge-key select=\"1\"/></xsl:merge-source><xsl:merge-action><xsl:sequence select=\"1\"/></xsl:merge-action></xsl:merge>"
    )]
    [Arguments(
        "<xsl:merge><xsl:merge-source select=\"1\"><xsl:merge-key select=\"{E}\" {R}/></xsl:merge-source><xsl:merge-action><xsl:sequence select=\"1\"/></xsl:merge-action></xsl:merge>"
    )]
    public async Task SchemaRole_OnAChildThatTheParentCompiles_IsAppliedToItsExpressions(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var text = body.Replace("{E}", "(1) instance of schema-element(t:red)", StringComparison.Ordinal);
        var red = text.Replace("{R}", "schema-role=\"red\"", StringComparison.Ordinal);
        var none = text.Replace("{R}", string.Empty, StringComparison.Ordinal);

        await Assert.That(Errors(Schema(Red() + Function(string.Empty, red)))).IsEmpty();
        await Assert.That(Errors(Schema(Red() + Function(string.Empty, none)))).IsNotEmpty();
    }

    private static string[] Errors(string schema)
    {
        var (_, builder) = Create(schema);
        try
        {
            _ = builder.BuildNow();
            return [];
        }
        catch (SchemaCompilationException failure)
        {
            return [.. failure.Issues.Select(issue => issue.Message)];
        }
    }

    [Test]
    [Arguments("variable")]
    [Arguments("param")]
    public async Task SchemaRole_OnAGlobalValue_IsAppliedToItsSelect(string kind)
    {
        // The value of a global is compiled when the schema uses it or not, so the build shows whether the role was applied.
        var global = $"<xsl:{kind} name=\"v\" select=\"(1) instance of schema-element(t:red)\" {{R}}/>";
        var red = global.Replace("{R}", "schema-role=\"red\"", StringComparison.Ordinal);
        var blue = global.Replace("{R}", "schema-role=\"blue\"", StringComparison.Ordinal);

        await Assert.That(Errors(Schema(Red() + Blue() + red))).IsEmpty();
        await Assert.That(Errors(Schema(Red() + Blue() + blue))).IsNotEmpty();
    }

    // Every child below carries a schema-role that does not declare t:red and an expression that needs it: the build must fail,
    // either because the role was applied or because the attribute was rejected. A build that succeeds ignored the role.
    [Test]
    [Arguments("<xsl:switch select=\"1\"><xsl:when test=\"{E}\" {R}>1</xsl:when></xsl:switch>")]
    [Arguments(
        "<xsl:switch select=\"1\"><xsl:otherwise {R}><xsl:sequence select=\"{E}\"/></xsl:otherwise></xsl:switch>"
    )]
    [Arguments("<xsl:iterate select=\"1\"><xsl:param name=\"p\" select=\"{E}\" {R}/>1</xsl:iterate>")]
    [Arguments(
        "<xsl:iterate select=\"1\"><xsl:param name=\"p\" select=\"1\"/><xsl:next-iteration><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:next-iteration></xsl:iterate>"
    )]
    [Arguments("<xsl:iterate select=\"1\"><xsl:on-completion {R} select=\"{E}\"/>1</xsl:iterate>")]
    [Arguments(
        "<xsl:merge><xsl:merge-source select=\"1\"><xsl:merge-key select=\"{E}\" {R}/></xsl:merge-source><xsl:merge-action><xsl:sequence select=\"1\"/></xsl:merge-action></xsl:merge>"
    )]
    [Arguments(
        "<xsl:merge><xsl:merge-source select=\"{E}\" {R}><xsl:merge-key select=\"1\"/></xsl:merge-source><xsl:merge-action><xsl:sequence select=\"1\"/></xsl:merge-action></xsl:merge>"
    )]
    [Arguments(
        "<xsl:merge><xsl:merge-source select=\"1\"><xsl:merge-key select=\"1\"/></xsl:merge-source><xsl:merge-action {R}><xsl:sequence select=\"{E}\"/></xsl:merge-action></xsl:merge>"
    )]
    [Arguments("<xsl:next-match><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:next-match>")]
    [Arguments("<xsl:apply-imports><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:apply-imports>")]
    [Arguments("<xsl:call-template name=\"n\"><xsl:with-param name=\"p\" select=\"{E}\" {R}/></xsl:call-template>")]
    [Arguments(
        "<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:matching-substring {R}><xsl:sequence select=\"{E}\"/></xsl:matching-substring></xsl:analyze-string>"
    )]
    [Arguments("<xsl:for-each-group select=\"1\" group-by=\".\"><xsl:sort select=\"{E}\" {R}/></xsl:for-each-group>")]
    [Arguments("<xsl:perform-sort select=\"1\"><xsl:sort select=\"{E}\" {R}/></xsl:perform-sort>")]
    [Arguments(
        "<xsl:try><xsl:sequence select=\"1\"/><xsl:catch {R}><xsl:sequence select=\"{E}\"/></xsl:catch></xsl:try>"
    )]
    [Arguments("<xsl:fork><xsl:sequence {R} select=\"{E}\"/></xsl:fork>")]
    [Arguments("<xsl:map><xsl:map-entry key=\"1\" select=\"{E}\" {R}/></xsl:map>")]
    [Arguments("<xsl:on-empty {R} select=\"{E}\"/>")]
    [Arguments("<xsl:where-populated {R}><xsl:sequence select=\"{E}\"/></xsl:where-populated>")]
    [Arguments("<xsl:variable name=\"w\" select=\"{E}\" {R}/>")]
    [Arguments("<xsl:value-of select=\"{E}\" {R}/>")]
    [Arguments("<xsl:copy-of select=\"{E}\" {R}/>")]
    [Arguments("<xsl:assert test=\"{E}\" {R}/>")]
    public async Task SchemaRole_OnAnyChild_IsAppliedOrRejected_NeverIgnored(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var text = body.Replace("{E}", "(1) instance of schema-element(t:red)", StringComparison.Ordinal)
            .Replace("{R}", "schema-role=\"blue\"", StringComparison.Ordinal);
        var (_, builder) = Create(Schema(Red() + Blue() + Function("schema-role=\"red\"", text)));

        var failure = Capture(() => _ = builder.BuildNow());

        // The failure is the role at work or the attribute by name, not an unrelated mistake of the probe.
        await Assert
            .That(
                failure.Issues.Any(issue =>
                    issue.Message.Contains("schema-role", StringComparison.Ordinal)
                    || issue.Message.Contains("not defined in the static context", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task UnknownRole_InsideAProperty_IsAStaticError()
    {
        var property =
            "<properties><property id=\"pr\"><xsl:value-of select=\"1\" schema-role=\"green\"/></property></properties>"
            + "<pattern id=\"q\"><rule context=\"a\"><assert test=\"true()\" properties=\"pr\">F.</assert></rule></pattern>";
        var (_, builder) = Create(Schema(Red() + Variable("v", "red", "schema-role=\"red\"") + property));

        var failure = Capture(() => _ = builder.BuildNow());

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE4045")).IsTrue();
        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE4045")).IsTrue();
    }

    [Test]
    public async Task KnownRole_InsideAProperty_Builds()
    {
        var property =
            "<properties><property id=\"pr\"><xsl:value-of select=\"1\" schema-role=\"red\"/></property></properties>"
            + "<pattern id=\"q\"><rule context=\"a\"><assert test=\"true()\" properties=\"pr\">F.</assert></rule></pattern>";

        await Assert.That(Compiles(Schema(Red() + property))).IsTrue();
    }

    [Test]
    public async Task TwoModules_ImportingOneRole_AnswerAsOne()
    {
        var module =
            $"<xsl:stylesheet version=\"3.0\" {Xsl}>{Blue().Replace("role=\"blue\"", "role=\"red\"", StringComparison.Ordinal)}</xsl:stylesheet>";
        var schema = Schema(
            Red()
                + "<xsl:include href=\"module.xsl\"/>"
                + Variable("a", "red", "schema-role=\"red\"")
                + Variable("b", "blue", "schema-role=\"red\"")
        );

        await Assert.That(Compiles(schema, module)).IsTrue();
    }

    [Test]
    public async Task XslSchemaRole_OfALiteralResultElement_AppliesToItsDescendants()
    {
        var inRole = Function(
            string.Empty,
            "<out xsl:schema-role=\"red\"><xsl:sequence select=\"(1) instance of schema-element(t:red)\"/></out>"
        );
        var outOfRole = Function(
            string.Empty,
            "<out xsl:schema-role=\"blue\"><xsl:sequence select=\"(1) instance of schema-element(t:red)\"/></out>"
        );

        await Assert.That(Compiles(Schema(Red() + Blue() + inRole))).IsTrue();
        await Assert.That(Compiles(Schema(Red() + Blue() + outOfRole))).IsFalse();
    }

    [Test]
    public async Task UnknownRole_IsAStaticError_ThatNamesTheRole()
    {
        var (_, builder) = Create(Schema(Red() + Variable("v", "red", "schema-role=\"green\"")));

        var failure = Capture(() => _ = builder.BuildNow());

        Console.WriteLine(
            "DBG2 " + string.Join(" | ", failure.Issues.Select(i => i.Code + ":" + i.Message + ":" + i.Constraint))
        );
        var issue = failure.Issues.Single(found => found.Constraint == "XTSE4045");
        await Assert.That(issue.Message).Contains("green");
    }

    [Test]
    public async Task UnknownRole_OnAnElementWithoutAnyImportOfARole_IsAStaticError()
    {
        var (_, builder) = Create(Schema(Plain() + Variable("v", "plain", "schema-role=\"red\"")));

        var failure = Capture(() => _ = builder.BuildNow());

        await Assert.That(failure.Issues.Single(found => found.Constraint == "XTSE4045").Message).Contains("red");
    }

    [Test]
    public async Task UnknownRole_WithoutAnImporter_IsAStaticError()
    {
        var builder = Pipeline.PipelineFixture.Builder(Schema(Variable("v", "red", "schema-role=\"red\"")));

        var failure = Capture(() => _ = builder.BuildNow());

        await Assert.That(failure.Issues.Single(found => found.Constraint == "XTSE4045").Message).Contains("red");
    }

    [Test]
    public async Task TwoImportsOfOneRole_AnswerAsOne() =>
        await Assert
            .That(
                Compiles(
                    Schema(
                        Red()
                            + "<xsl:import-schema role=\"red\" namespace=\"urn:role-test\" schema-location=\"blue.xsd\"/>"
                            + Variable("a", "red", "schema-role=\"red\"")
                            + Variable("b", "blue", "schema-role=\"red\"")
                    )
                )
            )
            .IsTrue();

    [Test]
    public async Task TheImporter_IsCalledOncePerDeclaration_WhateverTheRole()
    {
        var (importer, builder) = Create(Schema(Red() + Blue() + Plain()));

        _ = builder.BuildNow();

        await Assert
            .That(importer.SystemIds)
            .IsEquivalentTo(["file:///red.xsd", "file:///blue.xsd", "file:///plain.xsd"]);
    }

    [Test]
    public async Task Xslt3_IgnoresBothAttributes_AndMergesTheImports()
    {
        // The role of the import has no effect and an unknown schema-role is not an error: every import is in scope everywhere.
        var schema = Schema(
            Red() + Blue() + Variable("v", "blue", "schema-role=\"green\"") + Variable("w", "red"),
            "xslt3"
        );

        await Assert.That(Compiles(schema)).IsTrue();
    }
}
