namespace NetEvolve.Schemas.XPath.Functions.Binary;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the EXPath Binary Module 4.0: its module initializer stages <see cref="Register"/> into the default catalog (#123,
/// AP8, option B). The 33 functions are in the namespace <c>http://expath.org/ns/binary</c> and exist in XPath 4.0 only; the prefix <c>bin</c>
/// is not declared by default.
/// </summary>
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

        var binary = BinaryArguments.Binary;
        var maybe = BinaryArguments.OptionalBinary;
        var integer = BinaryArguments.Integer;
        var text = BinaryArguments.OptionalString;
        var optionalInteger = BinaryArguments.OptionalInteger;
        var order = BinaryArguments.OptionalString;

        // Defining constants and conversions
        builder.Add(new BinaryFunction("to-octets", 1, [maybe], BinaryConstruction.ToOctets));
        builder.Add(new BinaryFunction("from-octets", 1, [BinaryArguments.Integers], BinaryConstruction.FromOctets));
        builder.Add(new BinaryFunction("to-base64url", 1, [maybe], BinaryConstruction.ToBase64Url));
        builder.Add(new BinaryFunction("from-base64url", 1, [text], BinaryConstruction.FromBase64Url));
        builder.Add(new BinaryFunction("hex", 1, [text], BinaryConstruction.Hex));
        builder.Add(new BinaryFunction("bin", 1, [text], BinaryConstruction.Bin));
        builder.Add(new BinaryFunction("octal", 1, [text], BinaryConstruction.Octal));

        // Basic operations
        builder.Add(new BinaryFunction("part", 2, [maybe, integer, optionalInteger], BinaryConstruction.Part));
        builder.Add(new BinaryFunction("insert-before", 3, [maybe, integer, maybe], BinaryConstruction.InsertBefore));
        builder.Add(new BinaryFunction("length", 1, [binary], BinaryConstruction.Length));
        builder.Add(new BinaryFunction("join", 1, [BinaryArguments.Binaries], BinaryConstruction.Join));
        builder.Add(new BinaryFunction("pad-left", 2, [maybe, integer, optionalInteger], BinaryConstruction.PadLeft));
        builder.Add(new BinaryFunction("pad-right", 2, [maybe, integer, optionalInteger], BinaryConstruction.PadRight));
        builder.Add(new BinaryFunction("find", 3, [maybe, integer, binary], BinaryConstruction.Find));

        // Text decoding and encoding
        builder.Add(new BinaryFunction("infer-encoding", 1, [binary, text], BinaryText.InferEncoding));
        builder.Add(
            new BinaryFunction(
                "decode-string",
                1,
                [maybe, text, optionalInteger, optionalInteger],
                BinaryText.DecodeString
            )
        );
        builder.Add(new BinaryFunction("encode-string", 1, [text, text], BinaryText.EncodeString));

        // Packing and unpacking of encoded numeric values
        builder.Add(new BinaryFunction("pack-integer", 2, [integer, integer, order], BinaryNumbers.PackInteger));
        builder.Add(
            new BinaryFunction("unpack-integer", 3, [binary, integer, integer, order], BinaryNumbers.UnpackInteger)
        );
        builder.Add(
            new BinaryFunction(
                "unpack-unsigned-integer",
                3,
                [binary, integer, integer, order],
                BinaryNumbers.UnpackUnsignedInteger
            )
        );
        builder.Add(new BinaryFunction("unpack-double", 2, [binary, integer, order], BinaryNumbers.UnpackDouble));
        builder.Add(new BinaryFunction("unpack-float", 2, [binary, integer, order], BinaryNumbers.UnpackFloat));
        builder.Add(new BinaryFunction("pack-double", 1, [BinaryArguments.Double, order], BinaryNumbers.PackDouble));
        builder.Add(new BinaryFunction("pack-float", 1, [BinaryArguments.Float, order], BinaryNumbers.PackFloat));

        // Bitwise operations
        builder.Add(new BinaryFunction("or", 2, [maybe, maybe], BinaryBitwise.Or));
        builder.Add(new BinaryFunction("xor", 2, [maybe, maybe], BinaryBitwise.Xor));
        builder.Add(new BinaryFunction("and", 2, [maybe, maybe], BinaryBitwise.And));
        builder.Add(new BinaryFunction("not", 1, [maybe], BinaryBitwise.Not));
        builder.Add(new BinaryFunction("shift", 2, [maybe, integer], BinaryBitwise.Shift));
        builder.Add(new BinaryFunction("rotate", 2, [maybe, integer], BinaryBitwise.Rotate));
        builder.Add(new BinaryFunction("is-bit-set", 2, [maybe, integer], BinaryBitwise.IsBitSet));
        builder.Add(
            new BinaryFunction(
                "set-bits",
                3,
                [maybe, BinaryArguments.Integers, BinaryArguments.Boolean],
                BinaryBitwise.SetBits
            )
        );
        builder.Add(new BinaryFunction("count-bits-set", 1, [maybe], BinaryBitwise.CountBitsSet));

        // Result types of the signatures; a function that is not listed keeps the default item()*.
        foreach (
            var name in new[]
            {
                "from-octets",
                "from-base64url",
                "hex",
                "bin",
                "octal",
                "part",
                "insert-before",
                "join",
                "pad-left",
                "pad-right",
                "pack-integer",
                "pack-double",
                "pack-float",
                "or",
                "xor",
                "and",
                "not",
                "shift",
                "rotate",
                "set-bits",
            }
        )
        {
            builder.Declare(
                name,
                name is "from-octets" or "join" or "pack-integer" or "pack-double" or "pack-float"
                    ? "xs:base64Binary"
                    : "xs:base64Binary?"
            );
        }

        builder.Declare("to-octets", "xs:unsignedByte*");
        builder.Declare("to-base64url", "xs:string?");
        builder.Declare("length", "xs:integer");
        builder.Declare("find", "xs:integer?");
        builder.Declare("infer-encoding", "record(encoding as xs:string, offset as xs:integer)");
        builder.Declare("decode-string", "xs:string?");
        builder.Declare("encode-string", "xs:base64Binary?");
        builder.Declare("unpack-integer", "xs:integer");
        builder.Declare("unpack-unsigned-integer", "xs:integer");
        builder.Declare("unpack-double", "xs:double");
        builder.Declare("unpack-float", "xs:float");
        builder.Declare("is-bit-set", "xs:boolean?");
        builder.Declare("count-bits-set", "xs:integer?");
    }
}
