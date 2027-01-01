namespace NetEvolve.Schemas.XPath.Functions.Numerics;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the boolean and numeric group: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B), so no shared list names the group. The group holds <c>fn:abs</c>, <c>fn:ceiling</c>, <c>fn:floor</c>,
/// <c>fn:round</c> (one argument, two for XPath 3.0 and 3.1, and two or three with the rounding modes for XPath 4.0), <c>fn:round-half-to-even</c>, <c>fn:number</c>, <c>fn:true</c>, <c>fn:false</c>, <c>fn:boolean</c>, and <c>fn:not</c>, and <c>fn:is-NaN</c> and <c>fn:divide-decimals</c> of XPath 4.0.
/// </summary>
/// <remarks>
/// Limitation: the design names the folders <c>Functions/Numeric</c> and <c>Functions/Boolean</c>; the work package owns
/// <c>Functions/Numerics</c>, so the two groups share this registration file.
/// </remarks>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new AbsFunction());
        builder.Add(new CeilingFunction());
        builder.Add(new FloorFunction());
        builder.Add(new RoundFunction());

        // XPath 4.0 changes the signature of fn:round: a V40 overload that comes before the V30 and V31 one, because the first match wins and
        // XPath 4.0 sees the functions of XPath 3.1 as well (#50, #3332).
        builder.Add(new RoundWithModeFunction());
        builder.Add(new RoundWithPrecisionFunction());
        builder.Add(new RoundHalfToEvenFunction(xpath4: true));
        builder.Add(new RoundHalfToEvenFunction());
        builder.Add(new NumberFunction());
        builder.Add(new TrueFunction());
        builder.Add(new FalseFunction());
        builder.Add(new BooleanFunction());
        builder.Add(new NotFunction());
        builder.Add(new IsNaNFunction());
        builder.Add(new DivideDecimalsFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("abs", "xs:numeric?");
        builder.Declare("ceiling", "xs:numeric?");
        builder.Declare("floor", "xs:numeric?");
        builder.Declare("round", "xs:numeric?");
        builder.Declare("round-half-to-even", "xs:numeric?");
        builder.Declare("number", "xs:double");
        builder.Declare("true", "xs:boolean");
        builder.Declare("false", "xs:boolean");
        builder.Declare("boolean", "xs:boolean");
        builder.Declare("not", "xs:boolean");
        builder.Declare("is-NaN", "xs:boolean");
        builder.Declare("divide-decimals", "map(xs:string, xs:decimal)");
    }
}
