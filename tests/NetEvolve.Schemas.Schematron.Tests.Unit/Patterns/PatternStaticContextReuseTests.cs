namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

public class PatternStaticContextReuseTests
{
    [Test]
    public async Task TryCompile_TwoPatternsInOneScope_BuildsOneStaticContext()
    {
        var scope = new QueryStaticScope([], [], null, SchematronEdition.Iso2016);
        var matcher = new PatternMatcher(new PatternTestBinding());

        var first = matcher.TryCompile("a", PatternUse.RuleContext, scope, out _, out _);
        var second = matcher.TryCompile("b", PatternUse.RuleContext, scope, out _, out _);

        using (Assert.Multiple())
        {
            await Assert.That(first).IsTrue();
            await Assert.That(second).IsTrue();
            await Assert.That(matcher.StaticContextsBuilt).IsEqualTo(1);
        }
    }
}
