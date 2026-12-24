namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Characterization of <c>fn:sum</c> and <c>fn:avg</c> over a path of nodes (#999). The expected values were recorded on the implementation
/// that atomizes each node to a string, casts it, and adds the items; a faster fold must deliver the same value and type, the same errors
/// at the same node, and the same work. An outcome is the rendered result, then a semicolon and the work charged.
/// </summary>
public class AggregateNodeCharacterizationTests
{
    // Elements, an attribute, a text node, a comment, and a processing instruction in one parent, plus a nested element.
    private const string Mixed =
        "<r a=\"4\"><x>1</x><x>2.5</x><x> 3 </x><x>1e2</x><y>7</y><!--9--><?p 8?>6<z><x>10</x></z></r>";

    private const string Numbers = "<r><x>1</x><x>2</x><x>3</x><x>4</x></r>";
    private const string Decimals = "<r><x>0.1</x><x>0.2</x><x>0.3</x></r>";
    private const string Special = "<r><x>INF</x><x>-INF</x><x>1</x></r>";
    private const string NotANumber = "<r><x>1</x><x>NaN</x><x>2</x></r>";
    private const string Huge = "<r><x>1e308</x><x>1e308</x><x>-1e308</x></r>";
    private const string Negative = "<r><x>-0</x><x>0</x><x>-1.5E-3</x></r>";
    private const string BadFirst = "<r><x>a</x><x>1</x><x>b</x></r>";
    private const string BadMiddle = "<r><x>1</x><x>b</x><x>c</x><x>2</x></r>";
    private const string BadLast = "<r><x>1</x><x>2</x><x>c</x></r>";
    private const string Empty = "<r><x></x><x>1</x></r>";
    private const string Blank = "<r><x>1</x><x> </x></r>";
    private const string Durations = "<r><x>P1D</x><x>P2D</x></r>";
    private const string Nested = "<r><l>1<m>2</m></l><l>3<m>4</m></l></r>";
    private const string Attributes = "<r><x v=\"1.5\"/><x v=\"2.5\"/><x v=\"3\"/></r>";
    private const string Many = "<r><x>1</x><x>2</x><x>3</x><x>4</x><x>5</x><x>6</x><x>7</x><x>8</x><x>9</x></r>";
    private const string Digits = "<r><x>0.30000000000000004</x><x>0.1</x><x>1E-7</x></r>";
    private const string Hex = "<r><x>0x10</x></r>";
    private const string Plus = "<r><x>+1</x><x>.5</x><x>5.</x></r>";

    private static readonly Dictionary<string, string> Documents = new()
    {
        ["NoItems"] = "<r/>",
        ["Mixed"] = Mixed,
        ["Numbers"] = Numbers,
        ["Decimals"] = Decimals,
        ["Special"] = Special,
        ["NotANumber"] = NotANumber,
        ["Huge"] = Huge,
        ["Negative"] = Negative,
        ["BadFirst"] = BadFirst,
        ["BadMiddle"] = BadMiddle,
        ["BadLast"] = BadLast,
        ["Empty"] = Empty,
        ["Blank"] = Blank,
        ["Durations"] = Durations,
        ["Nested"] = Nested,
        ["Attributes"] = Attributes,
        ["Many"] = Many,
        ["Digits"] = Digits,
        ["Hex"] = Hex,
        ["Plus"] = Plus,
    };

    private static string Observe(
        string expression,
        string xml,
        long limit = 1_000_000,
        IXdmTypeAnnotationSource? annotations = null,
        int size = 0
    )
    {
        var compiled = ApiFixture.Compile(expression);
        using var context = new XPathEvaluationContext();
        if (annotations is not null)
        {
            context.Annotations = annotations;
        }

        if (size > 0)
        {
            context.Limits = XPathLimits.Default.WithMaxSequenceSize(size);
        }

        var budget = new XPathWorkBudget(limit);
        context.WorkBudget = budget;
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(xml)));

        var outcome = compiled.TryEvaluate(context);

        var result =
            outcome.Status == XPathEvaluationStatus.Ok
                ? ApiFixture.Render(outcome.Value)
                : $"error:{outcome.Diagnostic.Code}";
        return $"{result};{budget.Used}";
    }

    [Test]
    [Arguments("sum(/r/x)", "Numbers", "10;6")]
    [Arguments("sum(/r/x) + 0", "Numbers", "10;6")]
    [Arguments("avg(/r/x)", "Numbers", "2.5;6")]
    [Arguments("sum(/r/x)", "Decimals", "0.6000000000000001;5")]
    [Arguments("avg(/r/x)", "Decimals", "0.20000000000000004;5")]
    [Arguments("sum(/r/x)", "Special", "NaN;5")]
    [Arguments("sum(/r/x)", "NotANumber", "NaN;5")]
    [Arguments("avg(/r/x)", "NotANumber", "NaN;5")]
    [Arguments("sum(/r/x)", "Huge", "Infinity;5")]
    [Arguments("sum(/r/x)", "Negative", "-0.0015;5")]
    [Arguments("sum(/r/x)", "BadFirst", "error:FORG0001;5")]
    [Arguments("sum(/r/x)", "BadMiddle", "error:FORG0001;6")]
    [Arguments("sum(/r/x)", "BadLast", "error:FORG0001;5")]
    [Arguments("avg(/r/x)", "BadMiddle", "error:FORG0001;6")]
    [Arguments("sum(/r/x)", "Empty", "error:FORG0001;4")]
    [Arguments("sum(/r/x)", "Blank", "error:FORG0001;4")]
    [Arguments("sum(/r/x)", "Durations", "error:FORG0001;4")]
    [Arguments("sum(/r/x)", "Digits", "0.4000001;5")]
    [Arguments("sum(/r/x)", "Hex", "error:FORG0001;3")]
    [Arguments("sum(/r/x)", "Plus", "6.5;5")]
    [Arguments("sum(/r/x)", "Many", "45;11")]
    [Arguments("sum(/r/x, 5)", "Numbers", "10;6")]
    [Arguments("sum(/r/y, 5)", "Numbers", "5;2")]
    [Arguments("sum(/r/y)", "Numbers", "0;2")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", "9;16")]
    [Arguments("sum(/r/x[. > 9])", "Numbers", "0;16")]
    [Arguments("sum(/r/x[. > 9], 'z')", "Numbers", "z;16")]
    [Arguments("sum(/r/x[position() > 1])", "Numbers", "9;8")]
    [Arguments("sum(/r/x[last()])", "Numbers", "4;8")]
    [Arguments("sum(/r/x[. = '2'])", "Numbers", "2;16")]
    [Arguments("sum(/r/x[. > 2 and . < 4])", "Numbers", "3;18")]
    [Arguments("sum(/r/x[1])", "Numbers", "1;5")]
    [Arguments("sum(/r/x[. > 1][. < 4])", "Numbers", "5;22")]
    [Arguments("sum(/r/x/text())", "Numbers", "10;10")]
    [Arguments("sum(/r/x/node())", "Numbers", "10;10")]
    [Arguments("sum(//x)", "Mixed", "116.5;6")]
    [Arguments("sum(/r/x)", "Mixed", "106.5;6")]
    [Arguments("sum(/r/y)", "Mixed", "7;3")]
    [Arguments("sum(/r/@a)", "Mixed", "4;3")]
    [Arguments("sum(/r/@*)", "Mixed", "4;3")]
    [Arguments("sum(/r/text())", "Mixed", "6;3")]
    [Arguments("sum(/r/comment())", "Mixed", "error:FORG0006;3")]
    [Arguments("sum(/r/processing-instruction())", "Mixed", "error:FORG0006;3")]
    [Arguments("sum(/r/z)", "Mixed", "10;3")]
    [Arguments("sum(/r/z/x)", "Mixed", "10;4")]
    [Arguments("sum(/r/x | /r/y)", "Mixed", "113.5;8")]
    [Arguments("sum(/r/x | /r/@a)", "Mixed", "110.5;8")]
    [Arguments("sum(/r/@a | /r/x)", "Mixed", "110.5;8")]
    [Arguments("sum((/r/x, 100))", "Mixed", "206.5;6")]
    [Arguments("sum((100, /r/x))", "Mixed", "206.5;6")]
    [Arguments("sum((/r/x, /r/comment()))", "Mixed", "error:FORG0006;8")]
    [Arguments("sum((/r/x, 'a'))", "Mixed", "error:FORG0006;6")]
    [Arguments("sum((/r/y, xs:untypedAtomic('3')))", "Mixed", "10;3")]
    [Arguments("sum((/r/y, 2, 3.5, 1e0))", "Mixed", "13.5;3")]
    [Arguments("sum((/r/y, xs:integer(2)))", "Mixed", "9;3")]
    [Arguments("sum((/r/y, xs:float(2)))", "Mixed", "9;3")]
    [Arguments("sum((/r/y, xs:decimal(2)))", "Mixed", "9;3")]
    [Arguments("sum(/r/x/..)", "Nested", "0;4")]
    [Arguments("sum(/r/l)", "Nested", "46;4")]
    [Arguments("sum(/r/l/m)", "Nested", "6;6")]
    [Arguments("sum(/r)", "Nested", "1234;2")]
    [Arguments("sum(/)", "Nested", "1234;1")]
    [Arguments("sum(/r/l/text())", "Nested", "4;6")]
    [Arguments("sum(/r/x/@v)", "Attributes", "7;8")]
    [Arguments("sum(/r/x/@v)", "Numbers", "0;6")]
    [Arguments("sum(/r/x/@v[. > 1])", "Attributes", "7;19")]
    [Arguments("sum(/r/x[@v > 1]/@v)", "Attributes", "7;22")]
    [Arguments("avg(/r/x/@v)", "Attributes", "2.3333333333333335;8")]
    [Arguments("sum(/r/x)", "Attributes", "error:FORG0001;5")]
    [Arguments("sum(/r/x[@v = '2.5']/@v)", "Attributes", "2.5;18")]
    [Arguments("sum(/r/x)", "NoItems", "0;2")]
    [Arguments("sum(/r/x, 7)", "NoItems", "7;2")]
    [Arguments("avg(/r/x)", "NoItems", ";2")]
    [Arguments("count(/r/x) + sum(/r/x)", "Numbers", "14;12")]
    [Arguments("sum(/r/x) > 5", "Numbers", "true;7")]
    [Arguments("sum(/r/x) = 10", "Numbers", "true;7")]
    [Arguments("string(sum(/r/x))", "Numbers", "10;7")]
    [Arguments("sum(/r/x) instance of xs:double", "Numbers", "true;6")]
    [Arguments("sum(/r/x) instance of xs:integer", "Numbers", "false;6")]
    [Arguments("sum(/r/x[. > 1]) instance of xs:double", "Numbers", "true;16")]
    [Arguments("sum(/r/x[. > 9], 0) instance of xs:integer", "Numbers", "true;16")]
    [Arguments("sum(/r/x) div 4", "Numbers", "2.5;6")]
    [Arguments("avg(/r/x) instance of xs:double", "Numbers", "true;6")]
    [Arguments("sum(/r/x[. > 1] | /r/x[. < 3])", "Numbers", "10;31")]
    [Arguments("sum(/r/x[. > 1] except /r/x[. > 3])", "Numbers", "5;31")]
    [Arguments("sum(for $i in /r/x return $i)", "Numbers", "10;10")]
    [Arguments("sum(data(/r/x))", "Numbers", "10;7")]
    [Arguments("sum(reverse(/r/x))", "Numbers", "10;7")]
    [Arguments("sum(subsequence(/r/x, 2, 2))", "Numbers", "5;7")]
    [Arguments("sum(/r/x, /r/x)", "Numbers", "error:XPTY0004;11")]
    [Arguments("sum(())", "Numbers", "0;1")]
    [Arguments("min(/r/x)", "Numbers", "1;6")]
    [Arguments("max(/r/x)", "Numbers", "4;6")]
    [Arguments("min(/r/x)", "BadMiddle", "error:FORG0001;6")]
    [Arguments("sum(/r/x)", "Hex", "error:FORG0001;3")]
    public async Task Evaluate_AggregateOverNodes_DeliversTheRecordedValueAndWork(
        string expression,
        string document,
        string expected
    ) => await Assert.That(Observe(expression, Documents[document])).IsEqualTo(expected);

    [Test]
    [Arguments("sum(/r/x)", "Numbers", "15;6")]
    [Arguments("avg(/r/x)", "Numbers", "3.75;6")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", "14;16")]
    public async Task Evaluate_AggregateOverNodes_WithATypedAnnotationSource_DeliversTheRecordedValueAndWork(
        string expression,
        string document,
        string expected
    ) =>
        await Assert
            .That(Observe(expression, Documents[document], annotations: new ShiftedAnnotations()))
            .IsEqualTo(expected);

    [Test]
    [Arguments("sum(/r/x)", "Many", 1, "error:{urn:netevolve:schemas:xpath}XP0004;4")]
    [Arguments("sum(/r/x)", "Many", 3, "error:{urn:netevolve:schemas:xpath}XP0004;6")]
    [Arguments("sum(/r/x)", "Many", 8, "error:{urn:netevolve:schemas:xpath}XP0004;11")]
    [Arguments("sum(/r/x)", "Many", 9, "45;11")]
    [Arguments("sum(/r/x)", "Many", 10, "45;11")]
    public async Task Evaluate_AggregateOverNodes_BeyondTheSequenceSize_RaisesTheRecordedError(
        string expression,
        string document,
        int size,
        string expected
    ) => await Assert.That(Observe(expression, Documents[document], size: size)).IsEqualTo(expected);

    [Test]
    [Arguments("sum(/r/x)", "Many", 1, "error:{urn:netevolve:schemas:xpath}XP0010;2")]
    [Arguments("sum(/r/x)", "Many", 2, "error:{urn:netevolve:schemas:xpath}XP0010;3")]
    [Arguments("sum(/r/x)", "Many", 3, "error:{urn:netevolve:schemas:xpath}XP0010;4")]
    [Arguments("sum(/r/x)", "Many", 4, "error:{urn:netevolve:schemas:xpath}XP0010;5")]
    [Arguments("sum(/r/x)", "Many", 5, "error:{urn:netevolve:schemas:xpath}XP0010;6")]
    [Arguments("sum(/r/x)", "Many", 6, "error:{urn:netevolve:schemas:xpath}XP0010;7")]
    [Arguments("sum(/r/x)", "Many", 7, "error:{urn:netevolve:schemas:xpath}XP0010;8")]
    [Arguments("sum(/r/x)", "Many", 8, "error:{urn:netevolve:schemas:xpath}XP0010;9")]
    [Arguments("sum(/r/x)", "Many", 9, "error:{urn:netevolve:schemas:xpath}XP0010;10")]
    [Arguments("sum(/r/x)", "Many", 10, "error:{urn:netevolve:schemas:xpath}XP0010;11")]
    [Arguments("sum(/r/x)", "Many", 11, "45;11")]
    [Arguments("sum(/r/x)", "Many", 12, "45;11")]
    [Arguments("sum(/r/x)", "Many", 13, "45;11")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 10, "error:{urn:netevolve:schemas:xpath}XP0010;11")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 11, "error:{urn:netevolve:schemas:xpath}XP0010;12")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 12, "error:{urn:netevolve:schemas:xpath}XP0010;13")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 13, "error:{urn:netevolve:schemas:xpath}XP0010;14")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 14, "error:{urn:netevolve:schemas:xpath}XP0010;15")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 15, "error:{urn:netevolve:schemas:xpath}XP0010;16")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 16, "9;16")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 17, "9;16")]
    [Arguments("sum(/r/x[. > 1])", "Numbers", 18, "9;16")]
    public async Task Evaluate_AggregateOverNodes_UnderAWorkBudget_StopsWhereTheRecordedRunStopped(
        string expression,
        string document,
        int limit,
        string expected
    ) => await Assert.That(Observe(expression, Documents[document], limit)).IsEqualTo(expected);

    // The typed value of an element whose text is "2" is the integer 7; every other node is untyped.
    private sealed class ShiftedAnnotations : IXdmTypeAnnotationSource
    {
        public XdmTypeId GetTypeAnnotation(in XPathNode node) => node.TypeAnnotation;

        public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
        {
            typedValue = default;
            if (node.Kind == XdmNodeKind.Element && node.StringValue() == "2")
            {
                typedValue = XdmItem.FromInteger(7);
                return true;
            }

            return false;
        }

        public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
        {
            values = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }
}
