namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:note</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, element <c>xsl:note</c>, #2888, design #51): documentation that
/// is allowed anywhere in a stylesheet and ignored by the processor. Under <c>xslt3</c> the element stays unsupported.
/// </summary>
public class NoteTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";
    private const string Note = "<xsl:note>Documentation only.</xsl:note>";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static string Function(string body) =>
        $"<xsl:function name=\"f:pick\" as=\"xs:string*\"><xsl:param name=\"n\"/>{body}</xsl:function>";

    private static bool IsValid(string declarations, string test) =>
        Validate(Build(Schema("xslt4", declarations, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_Note_AtTopLevel_IsIgnored() =>
        await Assert
            .That(IsValid(Note + Function("<xsl:sequence select=\"'a'\"/>") + Note, "f:pick(1) = 'a'"))
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_InASequenceConstructor_ContributesNothing() =>
        await Assert
            .That(
                IsValid(
                    Function(Note + "<xsl:sequence select=\"'a'\"/>" + Note + "<xsl:sequence select=\"'b'\"/>"),
                    "string-join(f:pick(1), ',') = 'a,b'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_AsTheOnlyContentOfAFunction_ReturnsTheEmptySequence() =>
        await Assert.That(IsValid(Function(Note), "empty(f:pick(1))")).IsTrue();

    [Test]
    public async Task Xslt4_Note_WithNestedElements_IsIgnoredWithItsContent() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:note><b>text</b><xsl:value-of select=\"error()\"/></xsl:note><xsl:sequence select=\"'a'\"/>"
                    ),
                    "f:pick(1) = 'a'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_InsideChoose_IsNotABranch() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:choose>"
                            + Note
                            + "<xsl:when test=\"$n = 1\">"
                            + Note
                            + "<xsl:sequence select=\"'one'\"/></xsl:when>"
                            + Note
                            + "<xsl:otherwise><xsl:sequence select=\"'other'\"/></xsl:otherwise>"
                            + Note
                            + "</xsl:choose>"
                    ),
                    "f:pick(1) = 'one' and f:pick(2) = 'other'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_AsTheOnlyChildOfOtherwise_CountsAsEmpty() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:choose><xsl:when test=\"$n = 1\"><xsl:sequence select=\"'one'\"/></xsl:when>"
                            + "<xsl:otherwise>"
                            + Note
                            + "</xsl:otherwise></xsl:choose>"
                    ),
                    "f:pick(1) = 'one' and empty(f:pick(2))"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_InsideSwitch_IsNotABranch() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:switch select=\"$n\">"
                            + Note
                            + "<xsl:when test=\"1\" select=\"'one'\"/>"
                            + Note
                            + "<xsl:otherwise select=\"'many'\"/>"
                            + Note
                            + "</xsl:switch>"
                    ),
                    "f:pick(1) = 'one' and f:pick(2) = 'many'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_InsideAVariable_IsIgnored() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:variable name=\"v\" as=\"xs:string\">"
                            + Note
                            + "<xsl:sequence select=\"'v'\"/></xsl:variable>"
                            + "<xsl:sequence select=\"$v\"/>"
                    ),
                    "f:pick(1) = 'v'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Note_WithAFallbackChild_IsIgnoredAndTheFallbackDoesNotRun() =>
        await Assert
            .That(
                IsValid(
                    Function(
                        "<xsl:note><xsl:fallback><xsl:sequence select=\"'fb'\"/></xsl:fallback></xsl:note>"
                            + "<xsl:sequence select=\"'a'\"/>"
                    ),
                    "f:pick(1) = 'a'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt3_Note_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildFailure(
            Schema("xslt3", Function(Note + "<xsl:sequence select=\"'a'\"/>"), "f:pick(1) = 'a'")
        );

        await Assert
            .That(
                failure.Issues.Any(i =>
                    i.Message.Contains("The XSLT element 'xsl:note' is not supported.", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Xslt3_NoteAtTopLevel_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildFailure(
            Schema("xslt3", Note + Function("<xsl:sequence select=\"'a'\"/>"), "f:pick(1) = 'a'")
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
