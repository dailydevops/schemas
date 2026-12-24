namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.Optimization;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using static OptimizationFixture;

/// <summary>
/// Characterization of the lowered tree over a broad corpus, recorded on the optimizer before its single dispatch: for each expression and
/// for none, all, and each single rewrite, under the default context and under XPath 1.0 compatibility, the rendering of the tree (node
/// kinds, operands, steps, predicates, limits, cutoffs, depth) or the static error with its code, offset, and length. One fingerprint
/// per expression covers all of these, so a change of any kind of node under any flag shows.
/// </summary>
public class LoweredTreeCharacterizationTests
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

    private static readonly XPathQName X = new(string.Empty, "x");

    private static readonly XPathStaticContext Default = ApiFixture
        .Builder()
        .WithNamespace("p", "urn:p")
        .WithVariable(X)
        .Build();

    private static readonly XPathStaticContext Compatibility = ApiFixture
        .Builder()
        .WithNamespace("p", "urn:p")
        .WithVariable(X)
        .WithXPath10Compatibility(true)
        .Build();

    internal static string Describe(string expression, XPathOptimizations optimizations, XPathStaticContext statics)
    {
        var result = XPathEngine.TryCompile(expression, expression, statics, XPathEngine.AllSlots, optimizations);
        if (result.Expression is null)
        {
            var d = result.Diagnostic;
            return string.Create(CultureInfo.InvariantCulture, $"static:{d.Code}@{d.Offset}+{d.Length}");
        }

        return LoweredTreeDump.Render(result.Expression.Compiled);
    }

    internal static string Fingerprint(string expression)
    {
        var text = new StringBuilder();
        foreach (var statics in new[] { Default, Compatibility })
        {
            foreach (var configuration in Configurations)
            {
                _ = text.Append(Describe(expression, configuration, statics)).Append('\n');
            }
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
        return Convert.ToHexString(hash, 0, 8);
    }

    [Test]
    [MethodDataSource(nameof(Recorded))]
    public async Task LoweredTree_UnderEveryConfiguration_IsTheRecordedOne(string expression, string expected) =>
        await Assert.That(Fingerprint(expression)).IsEqualTo(expected);

    public static IEnumerable<Func<(string, string)>> Recorded()
    {
        foreach (var (expression, fingerprint) in Corpus)
        {
            yield return () => (expression, fingerprint);
        }
    }

    // Expression and the fingerprint recorded on the optimizer before its single dispatch.
    private static readonly (string Expression, string Fingerprint)[] Corpus =
    [
        // Constant folding: operators, comparisons, casts, constructors, logic, and conditionals over literals.
        ("1 + 2", "F9B724BB3C549E66"),
        ("1 + 2 + 3", "2C4BC752337DF872"),
        ("(1 + 2) * (3 + 4)", "0468742CC0B9BD49"),
        ("-(2 * 3)", "AA477FD1CE58CF00"),
        ("- 1", "0EBE800D1E85EEBE"),
        ("5 div 2", "36B4B51A7C1A4974"),
        ("5 div 0", "91AB024C977751CF"),
        ("1 idiv 0", "A23EA61C5EF7906A"),
        ("1 < 2", "A9BBD7A11BFE2DE7"),
        ("2 = 2", "F8ED11F7C6CA1B6D"),
        ("'a' = 'b'", "24C28D57E58DBC5F"),
        ("1 eq 1", "6A42A1790C90DB3F"),
        ("1.5 le 2", "2A41C4DD45A4396B"),
        ("1e0 ne 2", "A469AF516A0665CC"),
        ("'5' cast as xs:integer", "7E3DC3B40C459D69"),
        ("'x' cast as xs:integer", "D87F29BA5B2F462F"),
        ("'5' castable as xs:integer", "7A0B1A068F41359F"),
        ("1 castable as xs:date", "AC094CBBCAC2C0DF"),
        ("xs:integer('5')", "B033E1A89CBFA220"),
        ("xs:integer('x')", "4DBCE907C8A5185D"),
        ("xs:date('2020-01-01')", "11B8CD7A66B20EFB"),
        ("xs:date('x')", "CC3074468EA744EF"),
        ("xs:string(1 + 2)", "8C285C8161CCEB26"),
        ("true() and false()", "F116101AC9EFE344"),
        ("true() or false()", "3EB24D128FB31E8D"),
        ("1 < 2 and 2 < 3", "95903C1A11FCDC32"),
        ("if (1 = 1) then 'a' else 'b'", "991D9E10A90F9D22"),
        ("if (1 = 2) then 'a' else 'b'", "9B369FF65E26CA56"),
        ("if (1 idiv 0) then 1 else 2", "5264D3FE903BCD74"),
        ("if (xs:date('2020-01-01')) then 1 else 2", "7D76D12FDBE7A57A"),
        ("if (//x) then 1 + 2 else 3 + 4", "4248E88448CFA9AC"),
        ("if (true()) then //x[1] else //y[2]", "59E7A3F2797F87D8"),
        ("1 + $x", "46C7CE102D0B11B0"),
        ("$x + 1 + 2", "56D62AD7C1BB7883"),
        ("(1, 2, 3)", "53B47D7A64DA1536"),
        ("(1 + 2, 3 * 4)", "99CE00C97DA32F8E"),
        ("1 to 3", "BE444BFCF327A6B9"),
        ("'a' || 'b'", "95341579AA3575AE"),
        ("string-length('abc') + 1", "D3A74D87DB6337AA"),
        ("concat('a', 'b', 1 + 2)", "EC54DD4A1622F402"),
        // Positional cutoff on paths, filters, and combinations.
        ("//x[1]", "179882BEAA9DF5D8"),
        ("//x[2]", "86EEF6D18522EB18"),
        ("//x[0]", "E24A4D68C61F26C4"),
        ("//x[-1]", "A17254DD7B692BB1"),
        ("//x[last()]", "44F737BC5BBA6F7C"),
        ("//x[position() = 2]", "972224AF9E91A195"),
        ("//x[position() > 3]", "F4078B872DE5EBD2"),
        ("//x[position() >= 3]", "4DEAFF6E97E54534"),
        ("//x[position() < 3]", "CF22758784B7A59E"),
        ("//x[position() <= 3]", "C2DC4A17D129BA3E"),
        ("//x[position() > 1 and position() < 5]", "3A51EDA6C2307CE1"),
        ("//x[position() > 1 and position() < 5 and position() >= 3]", "78DF9FC614DD7CF4"),
        ("//x[position() = 2][@a]", "561A846BAE80E2BB"),
        ("//x[2][@a]", "6E3796A60CFEE193"),
        ("//x[@a][2]", "3A6E7359C7C35B03"),
        ("//x[@a = 'b'][position() < 4]", "46EEEACA6BB07E33"),
        ("a/b[2]/c", "E1EFE473739B07B0"),
        ("a/b[position() = 2]/c[3]", "2BBFA24ED5CBEAD2"),
        ("a[1]/b[1]/c[1]", "7D5F5362A251770B"),
        ("x/y[1] | x/z[2]", "EED94BB05F1F2770"),
        ("(//x)[2]", "5E69D993D588C55E"),
        ("(//x)[last()]", "D058274A1ED71EFE"),
        ("(//x)[position() < 3]", "17D0C28471CCB31D"),
        ("(//x)[position() > 1 and position() < 4]", "04078F1087FFF81B"),
        ("(//x)[. > 1][2]", "B6EEDE0681FF53F4"),
        ("(//x/y)[1]", "189C3505386013A6"),
        ("(//x/ancestor::y)[1]", "820BAAF1AF66D7F1"),
        ("(//x/following-sibling::y)[2]", "F0FE77C1F44F5F19"),
        ("(1 to 10)[3]", "EEFA4CF9D53C76E7"),
        ("(1 to 10)[position() > 8]", "44AD5C5D831527B2"),
        ("(1, 2, 3)[2]", "649CA57AC2206EC5"),
        ("$x[1]", "B45ADB1A1F48B2FC"),
        ("$x[position() < 2]", "E24EE679920C5E5F"),
        ("//x[position() = $x]", "06854B985EEB71B8"),
        ("//x[position() < count(//y)]", "72EE20C21565FC95"),
        ("//x[1.5]", "25BB5AD45F88AED2"),
        ("//x[xs:integer('2')]", "F1DB5028260D6512"),
        ("//x[1 + 1]", "CE60E23BF4260FF7"),
        ("reverse(//x)[1]", "CE508CBC2A6DE965"),
        ("/descendant::x[1]", "28BB72247A31E594"),
        ("descendant::x[2]/@a", "770A1DE9310147F4"),
        ("//x[position() = last()]", "448DF36FB5FD0FC9"),
        // Existence exits.
        ("exists(//x)", "B51BDF689CE1DA93"),
        ("empty(//x)", "E51A1FC387F0BE3B"),
        ("not(//x)", "AC4017903156AF7D"),
        ("boolean(//x)", "74850D1F889825C0"),
        ("exists(//x/y)", "C81B3269B620B4AC"),
        ("exists(//x[y])", "140548FF660F5859"),
        ("exists(//x[1])", "18B6926373106D74"),
        ("exists((//x)[1])", "54BCA58E306A1F1C"),
        ("not(exists(//x))", "5A0234AAEBD09C3E"),
        ("exists(//x | //y)", "6ECF1C535AA6E4A9"),
        ("exists(//x/ancestor::y)", "AE51B00BB21468C5"),
        ("exists(//x/following-sibling::y)", "D15B3740638D99F3"),
        ("empty(reverse(//x))", "3875FFC123E2F155"),
        ("exists(//x[@a = 'b'])", "5587194EE42A150B"),
        ("not(//x[position() = 2])", "76EA8E9330A3EBE9"),
        ("boolean(//x/y/z)", "991ABBE9D1680E43"),
        ("exists($x)", "DA76B8A548A94891"),
        ("exists(1 + 2)", "B24E2F8B4FFF739F"),
        ("exists(//x) and exists(//y)", "CF284CC9F17E4FD6"),
        ("string(//x)", "BAB2C703B9094D05"),
        ("count(//x)", "5B42787E5B3092D2"),
        ("p:undefined(//x)", "09940ACF8E090EA5"),
        // Boolean exits.
        ("if (//x) then 1 else 2", "46524030B4DEEF81"),
        ("if (//x/ancestor::y) then 1 else 2", "D2389564B5D05561"),
        ("//x and //y", "CC5601E1BA81AAA9"),
        ("//x or //y/z", "142F4B8570D04168"),
        ("//x and //y[1]", "E8101DAF9FEA0829"),
        ("//x[//y]", "FCDB71F8C5011486"),
        ("//x[y and z]", "063B994B540AAEDB"),
        ("//x[y or z/w]", "609F7F1256075A4C"),
        ("//x[//y = 1]", "9A73911E05A0BA29"),
        ("//a[b][c]", "52CA1D3387811498"),
        ("//a[b][c/d][e]", "29FAE06ADDA1CDAB"),
        ("(//x)[//y]", "206C4934EE4B3C91"),
        ("(//x)[y][z]", "899BCC8EAB438B9E"),
        ("(//x)[1][y]", "E34F72D35A87BA02"),
        ("(//x/ancestor::y)[z]", "A1D32F3807F2DA5F"),
        ("//x[not(y)]", "78C26DC8D0822A40"),
        ("//x[exists(y)]", "2971ED43FBC26430"),
        ("//x[count(y) > 1]", "654A7079ED56C11B"),
        ("//x[ancestor::y]", "AE14FFC612B13027"),
        ("//x[ancestor::y][1]", "18AD0C2D171B5927"),
        ("/a/b[c]/d[e]", "5BF80B612A4F3970"),
        ("//x[. = //y]", "A627FC240A09B011"),
        ("//x[@a] and not(//y)", "D8CA9C23D4B2A2FB"),
        // Count comparison exits.
        ("count(//x) > 0", "0018A4E80D7F636D"),
        ("count(//x) >= 1", "DB91D92E0F79BF5F"),
        ("count(//x) = 3", "41827F08C4DD4D08"),
        ("count(//x) != 3", "4CDAD84F04BAF8CD"),
        ("count(//x) < 3", "171FA4232AA81FD7"),
        ("count(//x) <= 3", "4179414A54427F95"),
        ("0 < count(//x)", "6DA639E6D3A30BF2"),
        ("3 = count(//x)", "43FC2E7CB5D64653"),
        ("count(//x) eq 0", "311E1AAFC3C29FFD"),
        ("count(//x) gt 2", "BD3813F10AAFE64F"),
        ("count(//x) < -1", "3980A50DFBE9AD83"),
        ("count(//x) > 1000000000", "8548B303C41BF46E"),
        ("count(//x) > 999999999", "71A04D4863622345"),
        ("count(//x/ancestor::y) > 1", "96FBEA0DE71FD059"),
        ("count(//x[1]) > 1", "AF451E5D0D23BDCC"),
        ("count(//x) > count(//y)", "EC6EA59471F828EA"),
        ("count(//x) + 1 > 1", "5E1401D124786F4B"),
        ("count($x) > 1", "2DF3F09D1DBADB23"),
        ("count(//x) > 1.5", "A049DA1367BA1228"),
        ("count(//x) > '1'", "3B3A5BB2F75F1909"),
        ("count((//x)[2]) > 0", "3938871000395534"),
        ("count(//x | //y) > 1", "481ADDC584EE36B1"),
        // Plain paths, comparisons, and compiled predicates.
        ("/a/b", "9F8B27112E354028"),
        ("a//b[@c = 'd']", "81B69E496429DD4D"),
        ("//x[@a = 'b' and not(c)]", "BEABFEA6AEACF819"),
        ("/r/i[k and n]", "31D24DC8AB324C94"),
        ("/r/i[not(k)]", "0DA98025832D1F89"),
        ("//x[y/z = 'S']", "86ECFB899AA178A8"),
        ("//x[@a = 5]", "3944D47418AF0AFA"),
        ("//x[5 = @a]", "EAA910D4249D7B67"),
        ("//x[@a != '']", "A9040E467CC7A8B0"),
        ("//x[. = 'v']", "E800B59492C6DCE0"),
        ("//x[text() = 'v']", "562FDCA6E1A6D4E0"),
        ("//x[@a = 'b' or @c = 'd']", "1B76EFECEA1DFB4C"),
        ("/a/b/c/d/e/f/g/h", "FC6695A05383CC69"),
        ("../x", "1E377E65BFD79BBB"),
        ("./x/y", "0AE82A96D6E5F794"),
        ("@a", "D0DE5D2D558B2973"),
        ("//@a", "B0E251F0356FC446"),
        ("//x/@a", "9E5FBAD5BD160C11"),
        ("//x/text()", "43B31DBFDC5007EB"),
        ("//x/node()", "69454A89B201AF29"),
        ("//comment()", "D6C4264FFB85E528"),
        ("//processing-instruction()", "B9DEAA35D54C6656"),
        ("x/*/y", "92FCC1A048F56622"),
        ("x/p:y", "BDF7EF02A2BB333D"),
        ("/", "720538F909649C76"),
        ("//*", "02B5ED69FF351A99"),
        (".", "5B0441F89F62B0CC"),
        ("..", "EC946BD842886952"),
        ("//x/..", "487DDE466BBAA4D2"),
        ("x | y", "B70A8D1B1263F886"),
        ("x union y", "B70A8D1B1263F886"),
        ("x intersect y", "B70A8D1B1263F886"),
        ("x except y", "B70A8D1B1263F886"),
        ("(x, y)", "53B47D7A64DA1536"),
        ("x/(y | z)", "2233D8D5DF947CF9"),
        ("x/y/(z, w)", "518F639AA61047AC"),
        ("x/@a/string()", "9A76942616DC5550"),
        ("//x/string-length(.)", "F2E8D1B489FD18AE"),
        ("sum(//x/@a)", "AE91E51CEC29E316"),
        ("sum(//x/@a) > 0", "B4783CA364F843B6"),
        ("//x/@a = //y/@b", "F35FE275B716BD86"),
        ("//x/@a = 'b'", "5B0EA6697AF64836"),
        ("//x/@a eq 'b'", "E254625140A99100"),
        ("//x ! y", "40D1CACA899388B9"),
        ("//x/y ! (z, w)", "F59288E78C5C7B06"),
        // Variables, quantifiers, loops, and function calls.
        ("for $i in //x return $i[1]", "ADAC29DF45C23188"),
        ("for $i in //x, $j in //y return ($i, $j)[1]", "C038D8FDEB50DDF8"),
        ("for $i in 1 to 3 return $i * 2", "DA7EF0071BC34FC3"),
        ("some $i in 1 to 3 satisfies $i = 2", "2E0A43B9E3628A55"),
        ("every $i in //x satisfies exists($i/y)", "C378AB4600E41814"),
        ("some $i in //x satisfies $i/@a = 'b'", "8D9317DBEE422CA8"),
        ("for $i in //x return if ($i/y) then 1 else 2", "B08BB844D4AE0166"),
        ("$x", "E53150DCE663F3E8"),
        ("$x = 1", "C4A233BF0519CD98"),
        ("count($x) > 0", "31802566B822ADBB"),
        ("string($x)", "C76A34191D26B045"),
        ("number($x) + 1", "BF54CEAD2A39352D"),
        ("p:fn($x)", "DE0276DBF3F567D9"),
        ("not(true())", "1DDD99A93DD83180"),
        ("not(1 = 1)", "6C8D53162AC67DE0"),
        ("boolean(1 + 2)", "C013230BB9839558"),
        ("boolean((//x)[1])", "EA83A1124352F132"),
        ("name(//x)", "04591EDDE809CE87"),
        ("lower-case(//x)", "A97812DD617AFC88"),
        ("starts-with(//x, 'a') and ends-with(//y, 'b')", "70B79903A778AADF"),
        ("substring(//x, 1, 2)", "69B4D481EF79F0FA"),
        ("round(1.5) + floor(2.5)", "F4503C02B55B0EB9"),
        ("data(//x)", "DBC434133E58DABA"),
        ("(//x) instance of element()+", "8753060F86D36E8B"),
        ("//x treat as element()*", "1F795C47D07D985E"),
        ("//x cast as xs:string?", "D884946F84A697D6"),
        ("//x castable as xs:string", "E4C7C1FF97A83DDA"),
        ("xs:integer(//x[1])", "591C3EBE7F9C412B"),
        ("doc('a')//x[1]", "D4783DF2374F5418"),
        ("id('a')/x[1]", "235751A724363918"),
        ("root()//x[2]", "4F08C6CFCE2F78F2"),
        ("last()", "EDEC6B17A03702AD"),
        ("position()", "E15AD7D280E7B3C6"),
        ("position() = 1", "4D1F8D5651C5C62C"),
        ("position() < 3 and last() > 1", "B76F9CF0C0F678D8"),
        ("//x[last() - 1]", "165356EA1BE8BD52"),
        // Static errors: the code, offset, and length are pinned under every configuration.
        ("$undefined", "77AAE503787CA44D"),
        ("$undefined + 1", "77AAE503787CA44D"),
        ("if ($undefined) then 1 else 2", "5D294C690362536D"),
        ("undefined()", "4E98C2B9393ABFA0"),
        ("undefined(1, 2)", "6EFABEA2C663A5C0"),
        ("count()", "C88D151B2299E754"),
        ("count(1, 2)", "4E98C2B9393ABFA0"),
        ("exists(//x, 1)", "358BBC6988F464D5"),
        ("a:b", "4909CD2FE7B0EFA7"),
        ("//a:b", "DFC41E45D9CFA8B1"),
        ("//x[a:b = 1]", "3E4416C6DEA7497C"),
        ("xs:nothing('a')", "6EFABEA2C663A5C0"),
        ("'a' cast as xs:nothing", "10EB4A893B83A0BB"),
        ("1 +", "D009D705FA9EBA48"),
        ("//x[", "3B7B7315A48FBE80"),
        ("count(//x) >", "86252F12B7EF0104"),
        ("//x[position() <", "A1463EFC65FC6F91"),
        ("1 + 2 + $undefined", "28C789AE85F9D2A6"),
        ("exists(//x[$undefined])", "4F3F002D375E415D"),
        ("for $i in //x return $j", "511F43D5E2E1B1FD"),
        ("some $i in //x satisfies $i/p:q", "92EC302C2963C1FB"),
        ("(//x)[1][$undefined]", "82816CC89C9AFEAF"),
    ];
}
