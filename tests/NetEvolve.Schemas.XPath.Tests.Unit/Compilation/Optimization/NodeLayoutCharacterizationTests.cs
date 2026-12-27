namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.Optimization;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;

/// <summary>
/// Characterization of the node types that compilation allocates, recorded before their layout changed (#999): the shape of every step of a
/// path (plain, compiled predicate, logical predicate, cutoff, typed kind test, union and dynamic node tests), the positional cutoff under
/// each flag alone, and the properties of a name test of every kind. A layout change must not show in any of these.
/// </summary>
public class NodeLayoutCharacterizationTests
{
    private static readonly XPathOptimizations[] Configurations =
    [
        XPathOptimizations.None,
        XPathOptimizations.All,
        XPathOptimizations.ConstantFolding,
        XPathOptimizations.PositionalCutoff,
        XPathOptimizations.ExistenceExit,
        XPathOptimizations.BooleanExit,
        XPathOptimizations.CountComparisonExit,
    ];

    private static readonly XPathStaticContext Default = ApiFixture
        .Builder()
        .WithNamespace("p", "urn:p")
        .WithNamespace("q", "urn:q")
        .Build();

    private static readonly XPathStaticContext Compatibility = ApiFixture
        .Builder()
        .WithNamespace("p", "urn:p")
        .WithNamespace("q", "urn:q")
        .WithXPath10Compatibility(true)
        .Build();

    private static readonly XPathStaticContext Version40 = ApiFixture
        .Builder()
        .WithNamespace("p", "urn:p")
        .WithNamespace("q", "urn:q")
        .WithVersion(XPathVersion.V40)
        .Build();

    private static string Fingerprint(string expression)
    {
        var text = new StringBuilder();
        foreach (var statics in new[] { Default, Compatibility, Version40 })
        {
            foreach (var configuration in Configurations)
            {
                _ = text.Append(LoweredTreeCharacterizationTests.Describe(expression, configuration, statics))
                    .Append('\n');
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())), 0, 8);
    }

    [Test]
    [MethodDataSource(nameof(RecordedSteps))]
    public async Task Steps_UnderEveryConfiguration_AreTheRecordedOnes(string expression, string expected) =>
        await Assert.That(Fingerprint(expression)).IsEqualTo(expected);

    public static IEnumerable<Func<(string, string)>> RecordedSteps()
    {
        foreach (var (expression, fingerprint) in Steps)
        {
            yield return () => (expression, fingerprint);
        }
    }

    private static readonly (string Expression, string Fingerprint)[] Steps =
    [
        // Plain paths: one step, several steps, the root, descendants, every axis.
        ("/", "7DFFF3F66B75DBE4"),
        ("x", "8826F50B67A020EE"),
        ("/x", "2893597B7C1334B3"),
        ("/x/y/z", "74D5E5CC853A8281"),
        ("//x", "7865E7A35758D984"),
        ("//x/y", "B7D157E54C605DE3"),
        ("x//y", "C82F5F4CD4D043A0"),
        ("//x//y", "1155E119144450BB"),
        ("/x/@a", "BD214350DFF924E6"),
        ("//@a", "B87ECD1B06367E7D"),
        ("//x/@a", "7C1C27485E903976"),
        ("x/.", "94983D2E84DB4405"),
        ("x/..", "84B54FC1FEF41B30"),
        ("x/parent::y", "FDF4D9920483B48D"),
        ("x/ancestor::y", "8CDC543D44E09976"),
        ("x/ancestor-or-self::y", "CA07B700646CB51E"),
        ("x/following-sibling::y", "2F7104F5F4F7580D"),
        ("x/preceding-sibling::y", "6EED33E837706A73"),
        ("x/following::y", "B068D0B2F17EAD08"),
        ("x/preceding::y", "F0D313E1AC09C815"),
        ("x/self::y", "96530244E85351B1"),
        ("x/descendant-or-self::y", "111CFDEFA9267321"),
        ("x/attribute::a", "A5B07733DAC1ACEC"),
        ("x/text()", "31352CE649D95BF5"),
        ("x/comment()", "008B8ED158C57737"),
        ("x/processing-instruction()", "2DF564B636835DA4"),
        ("x/processing-instruction('t')", "7D3FBFE7F52C8710"),
        ("x/node()", "FDB1AAE869B1A443"),
        ("x/*", "FF247EC6943222FE"),
        ("x/@*", "2983A9D934F78414"),
        ("/x/y/z/a/b/c/d/e/f/g/h/i/j/k/l/m/n", "FB5C78163E593E29"),
        // Name tests of every kind.
        ("p:x", "908F8377479DDD5C"),
        ("p:*", "908F8377479DDD5C"),
        ("*:x", "908F8377479DDD5C"),
        ("Q{urn:p}x", "AE16A384DFE22D6B"),
        ("Q{urn:p}*", "AE16A384DFE22D6B"),
        ("Q{}x", "AE16A384DFE22D6B"),
        ("p:x/q:y/@p:a", "BAB5A3547D4C8263"),
        ("//p:x[q:y]", "D6BAD4CF766A6BC5"),
        ("//*:x[@*:a = 'b']", "9F1258DC061BA542"),
        // Predicates: compiled, logical, general, several, nested.
        ("//x[@a = 'b']", "1AE233BE9363CD70"),
        ("//x[. = 'b']", "EB18CDAE2EB05BBF"),
        ("//x[y = 'b']", "4F595997318C9ED2"),
        ("//x[y > 5]", "A448D19884ACE19F"),
        ("//x[y/z = 'b']", "BB382514AC18CE83"),
        ("//x[@a]", "5D909D57C64C528D"),
        ("//x[y]", "EA5AE342D7182C03"),
        ("//x[y/z]", "320883900E910BDB"),
        ("//x[y and @a]", "B95AB86419F56755"),
        ("//x[y or not(@a)]", "DC4C5FDCFAB9A419"),
        ("//x[not(y)]", "1324EBE284C1F26D"),
        ("//x[y = 'b' and z > 3]", "DAEEE3C966B048CE"),
        ("//x[@a][@b]", "D7AA6F39F9CA3E2E"),
        ("//x[@a = 'b'][y]", "AD809AFB729C6DC0"),
        ("//x[contains(., 'b')]", "EB3045CB26EA06B6"),
        ("//x[string-length(.) > 3]", "D29A065E06809DEC"),
        ("//x[y[z = 'b']]", "34ED91E99E50C48B"),
        ("/x/y[@a = 'b']/z", "C085EF7F707F2ABB"),
        ("/x/y[@a = 'b']/z[@c]", "39F9CCFCD7C2969C"),
        ("/x[@a = 'b']/y[@c = 'd']", "CF7CCCE1568A0874"),
        ("x/y[@a = 'b']", "7C64F5AD7BE567E8"),
        ("x[y]/z", "5D827FC2A7C6B9FA"),
        ("x/ancestor::y[@a = 'b']", "48E0EDA49D0057CE"),
        ("x/preceding-sibling::y[@a]", "CD7CAB71FFF13114"),
        ("x/following-sibling::y[1]", "E3D6C6396A07C4F1"),
        ("x/preceding-sibling::y[1]", "11C8EB3DCF824724"),
        ("x/ancestor::y[last()]", "AA18FFE47C4161B9"),
        ("//x[$undefined]", "699058AF8B61E786"),
        ("//x[. = $undefined]", "119320740C4EC943"),
        // Positional cutoff on the first predicate, with another predicate after it, on several steps, and in a standalone step.
        ("/x/y[1]", "F4523596B117840E"),
        ("/x/y[2]/z", "0009E5CD907CB57C"),
        ("/x/y[3]/z[4]", "752B1ED2E440CF60"),
        ("/x/y[last()]", "6574BDEC96D6A6AF"),
        ("/x/y[position() > 2]", "14C6B33087CE5CE4"),
        ("/x/y[position() >= 2 and position() < 5]", "6D6031033564A3B0"),
        ("/x/y[1][@a = 'b']", "EBF4D6E6D784370A"),
        ("/x/y[2][@a]", "2CB808265EE95E1B"),
        ("/x/y[@a = 'b'][2]", "FF906D8B38CF0633"),
        ("/x/y[1][2]", "9C56A97415CD136F"),
        ("/x/y[0]", "1A743E03F18D57C9"),
        ("/x/y[position() = 3][z and @a]", "6CBF6FF707DD3541"),
        ("/x/y[position() = 3][z = 'b']", "1262D12AE82EC1BD"),
        ("y[1]", "CA623849CC80E6D3"),
        ("y[last()]", "010374688EA5AF65"),
        ("@a[1]", "78BCAEB433866340"),
        ("//y[1]/z[1]", "2EBCAA970FC01F12"),
        ("//y[position() < 3]/z", "4AA3F99904AB1215"),
        ("x/preceding-sibling::y[position() = 2][@a]", "3E0F0F2BD4F91696"),
        ("x/y[1]/z[2]/w[3]/v[4]", "4B98D8BBA59029DA"),
        ("(x/y)[1]/z[2]", "CEE8D1223BD79D7D"),
        ("x/y[1] | x/z[2]", "86671F4D973613ED"),
        ("x/y[position() = $undefined]", "657226F170B34F2B"),
        ("count(/x/y[1])", "D217F8D2436BD7E0"),
        ("exists(/x/y[2]/z)", "6D54C1CA8B32BC04"),
        ("not(/x/y[position() = 2])", "3F248FFF75393305"),
        ("/x/y[1] = 'a'", "0BB816B06B754D7F"),
        ("string(/x/y[2])", "7BF73DE8BD2D20CC"),
        // Kind tests: with and without type names; they keep the matcher of the item type.
        ("x/element()", "49B73B7CA3AA03FB"),
        ("x/element(y)", "20A6D4C96AC9BD7D"),
        ("x/element(*, xs:untyped)", "F0223548EEA2E4E8"),
        ("x/element(y, xs:untyped)", "F0223548EEA2E4E8"),
        ("x/element(y, xs:string)", "977C36B0BAC805A1"),
        ("x/attribute(a, xs:untypedAtomic)", "81A5656D6871AD0A"),
        ("x/attribute(*, xs:string)", "3C03A4542395084C"),
        ("x/element(y, xs:string)[1]", "A8E2F7435257D50D"),
        ("x/element(y, xs:string)[@a]", "809C7F0016947B45"),
        ("x/element(y, xs:string)[position() = 2]", "FCDBDCA757BDC7F3"),
        ("x/document-node()", "D63D01FDBBB75E8B"),
        ("x/document-node(element(y))", "958D1826D997E429"),
        ("x/namespace-node()", "A8908A50C13DDF73"),
        ("x/schema-element(y)", "E8B50282BE18FB2C"),
        ("x/schema-attribute(a)", "2D3E7240B784E016"),
        // XPath 4.0 union and dynamic node tests, with predicates and a cutoff.
        ("x/(y | z)", "A86565BD23938470"),
        ("x/child::(y | z)", "144ACAD3A98AECB1"),
        ("x/child::(y | z)[1]", "144ACAD3A98AECB1"),
        ("x/child::(y | z)[@a]", "144ACAD3A98AECB1"),
        ("x/child::(text() | comment())", "144ACAD3A98AECB1"),
        ("x/child::{'y'}", "144ACAD3A98AECB1"),
        ("x/child::{'y'}[1]", "144ACAD3A98AECB1"),
        ("x/child::{'y'}[@a = 'b']", "144ACAD3A98AECB1"),
        ("x/attribute::(a | b)", "79913195197F0C51"),
        ("x/child::()", "144ACAD3A98AECB1"),
        // Nodes that the steps meet: a filter expression, a function, a variable, and a map step.
        ("(/x)/y[1]", "AAD30129930D5FE4"),
        ("(/x/y)[1]/z", "C2B8F7E9F8EF3B20"),
        ("/x/y!z", "8128E18607C0EEED"),
        ("/x/(y, z)", "3235B7A4EE49F435"),
        ("id('a')/y[1]", "B3B3A9BF39E6A0A6"),
        ("root()/x[2]", "8B74B07C4A61BE08"),
        ("//x/y[1]/@a", "7694500650DB1194"),
        ("//x[y[1]]", "1C7CF7B88049CB31"),
        ("//x[y[position() = 2] = 'b']", "10159D6465F1A998"),
        ("for $i in /x/y return $i/z[1]", "05CA0AD8814FD290"),
        ("some $i in /x/y[1] satisfies $i/@a = 'b'", "74275A4BE1190EA9"),
        // Static errors of a step: code, offset, and length stay.
        ("//x[", "8689F51ECEC345B6"),
        ("x/p:", "8098FD4D62AC8C13"),
        ("x/unknown:y", "E75950FE2D83FBEE"),
        ("x/unknown:y[1]", "E75950FE2D83FBEE"),
        ("x/y[1][unknown:z]", "EBC844EA8DD8B022"),
        ("x/y[1][unknown()]", "BE52802963D237CA"),
        ("x/child::(y | unknown:z)", "144ACAD3A98AECB1"),
    ];

    [Test]
    [MethodDataSource(nameof(RecordedNames))]
    public async Task NameTest_Parsed_KeepsItsProperties(string expression, string expected)
    {
        await Assert.That(XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var parsed, out _)).IsTrue();

        var step = (AxisStep)(parsed is PathExpression path ? path.Steps[path.Steps.Count - 1] : parsed!);

        await Assert.That(Describe(step.Test)).IsEqualTo(expected);
    }

    public static IEnumerable<Func<(string, string)>> RecordedNames()
    {
        foreach (var (expression, description) in Names)
        {
            yield return () => (expression, description);
        }
    }

    private static string Describe(NodeTest test) =>
        test is NameTest name
            ? $"{name.Kind}|{Show(name.Prefix)}|{Show(name.LocalName)}|{Show(name.NamespaceUri)}|{name.Location.Offset}+{name.Location.Length}|{name.Children.Count}"
            : test.GetType().Name;

    private static string Show(string? text) => text is null ? "<null>" : $"'{text}'";

    private static readonly (string Expression, string Description)[] Names =
    [
        ("x", "QualifiedName|<null>|'x'|<null>|0+1|0"),
        ("/x", "QualifiedName|<null>|'x'|<null>|1+1|0"),
        ("a/xyz", "QualifiedName|<null>|'xyz'|<null>|2+3|0"),
        ("@x", "QualifiedName|<null>|'x'|<null>|1+1|0"),
        ("child::x", "QualifiedName|<null>|'x'|<null>|7+1|0"),
        ("p:x", "QualifiedName|'p'|'x'|<null>|0+3|0"),
        ("pfx:local", "QualifiedName|'pfx'|'local'|<null>|0+9|0"),
        ("@p:x", "QualifiedName|'p'|'x'|<null>|1+3|0"),
        ("*", "AnyName|<null>|<null>|<null>|0+1|0"),
        ("a/*", "AnyName|<null>|<null>|<null>|2+1|0"),
        ("@*", "AnyName|<null>|<null>|<null>|1+1|0"),
        ("p:*", "AnyLocalName|'p'|<null>|<null>|0+3|0"),
        ("pfx:*", "AnyLocalName|'pfx'|<null>|<null>|0+5|0"),
        ("*:x", "AnyNamespace|<null>|'x'|<null>|0+3|0"),
        ("*:local", "AnyNamespace|<null>|'local'|<null>|0+7|0"),
        ("Q{urn:p}x", "QualifiedName|<null>|'x'|'urn:p'|0+9|0"),
        ("Q{urn:p}*", "AnyLocalName|<null>|<null>|'urn:p'|0+9|0"),
        ("Q{}x", "QualifiedName|<null>|'x'|''|0+4|0"),
        ("Q{}*", "AnyLocalName|<null>|<null>|''|0+4|0"),
        ("Q{  urn:p  }x", "QualifiedName|<null>|'x'|'urn:p'|0+13|0"),
        ("a/Q{http://example.org/ns}local", "QualifiedName|<null>|'local'|'http://example.org/ns'|2+29|0"),
        ("text()", "TextTest"),
        ("element(x)", "ElementTest"),
    ];

    [Test]
    public async Task NameTest_FromTheConstructor_KeepsItsProperties()
    {
        var span = new SourceSpan(4, 5);
        var cases = new[]
        {
            new NameTest(span, NameTestKind.QualifiedName, null, "x"),
            new NameTest(span, NameTestKind.QualifiedName, "p", "x"),
            new NameTest(span, NameTestKind.QualifiedName, null, "x", "urn:p"),
            new NameTest(span, NameTestKind.QualifiedName, null, "x", string.Empty),
            new NameTest(span, NameTestKind.AnyName, null, null),
            new NameTest(span, NameTestKind.AnyLocalName, "p", null),
            new NameTest(span, NameTestKind.AnyLocalName, null, null, "urn:p"),
            new NameTest(span, NameTestKind.AnyLocalName, null, null, string.Empty),
            new NameTest(span, NameTestKind.AnyNamespace, null, "x"),
            new NameTest(span, NameTestKind.QualifiedName, "p", "x", "urn:p"),
        };

        var text = new StringBuilder();
        foreach (var test in cases)
        {
            _ = text.Append(Describe(test)).Append('\n');
        }

        await Assert
            .That(text.ToString())
            .IsEqualTo(
                string.Join(
                    '\n',
                    "QualifiedName|<null>|'x'|<null>|4+5|0",
                    "QualifiedName|'p'|'x'|<null>|4+5|0",
                    "QualifiedName|<null>|'x'|'urn:p'|4+5|0",
                    "QualifiedName|<null>|'x'|''|4+5|0",
                    "AnyName|<null>|<null>|<null>|4+5|0",
                    "AnyLocalName|'p'|<null>|<null>|4+5|0",
                    "AnyLocalName|<null>|<null>|'urn:p'|4+5|0",
                    "AnyLocalName|<null>|<null>|''|4+5|0",
                    "AnyNamespace|<null>|'x'|<null>|4+5|0",
                    "QualifiedName|'p'|'x'|'urn:p'|4+5|0",
                    string.Empty
                )
            );
    }
}
