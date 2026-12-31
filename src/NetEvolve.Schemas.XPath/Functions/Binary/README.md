# EXPath Binary Module functions

The 33 functions of the EXPath Binary Module 4.0 (`http://expath.org/ns/binary`, baseline `qt4cg/qtspecs` commit
`f0c99407a0db5b0f23fe892f2c6a66602aaece49`, see #3359), on top of the function registry (`Functions/Binding`). One registration file
(`Registration.cs`) stages the group into the default catalog; the bodies are grouped by topic.

| File                    | Functions                                                                                                                |
| ----------------------- | ------------------------------------------------------------------------------------------------------------------------ |
| `BinaryConstruction.cs` | `hex`, `bin`, `octal`, `from-octets`, `to-octets`, `from-base64url`, `to-base64url`, `part`, `insert-before`, `length`, `join`, `pad-left`, `pad-right`, `find` |
| `BinaryBitwise.cs`      | `and`, `or`, `xor`, `not`, `shift`, `rotate`, `is-bit-set`, `set-bits`, `count-bits-set`                                  |
| `BinaryNumbers.cs`      | `pack-integer`, `unpack-integer`, `unpack-unsigned-integer`, `pack-double`, `unpack-double`, `pack-float`, `unpack-float` |
| `BinaryText.cs`         | `encode-string`, `decode-string`, `infer-encoding`                                                                        |

## Availability

The functions are visible under `V40` only; `V20` to `V31` raise XPST0017. The prefix `bin` is not declared by default: a caller binds the
namespace. The functions work on values in memory and do no I/O. Parameter names are registered for keyword calls
(`bin:decode-string($data, offset := 1)`).

## Values and errors

- A binary argument is an `xs:hexBinary` or an `xs:base64Binary` value; a binary result is always an `xs:base64Binary`.
- The errors are those of the 4.0 specification in the namespace of the module: `bin:index-out-of-range`, `bin:negative-size`,
  `bin:non-numeric-character`, `bin:differing-length-arguments`, `bin:unknown-encoding`, `bin:conversion-error`, and `bin:integer-too-large`.
  The 4.0 draft drops the version 1.0 codes `bin:octet-out-of-range` and `bin:unknown-significance-order`, but the pinned QT4 suite still
  expects them, so an integer outside 0 to 255 raises `bin:octet-out-of-range` and an `$order` string that is not in the enumeration raises
  `bin:unknown-significance-order`. An argument of the wrong type is `XPTY0004`.
- Offsets, sizes, counts, and indices are `xs:integer` values of any width and are compared as big integers before they are narrowed.

## Limits

- Every size that a function allocates is checked against `XPathLimits.MaxSequenceSize` before the array is created (`XP0004`): the result of
  `hex`, `bin`, `octal`, `from-base64url`, `pad-left`, `pad-right`, `pack-integer`, `insert-before`, `join`, and `encode-string`, and the
  octets of `to-octets`. A decoded string is checked against `MaxStringLength` (`XP0006`), a Base64url result against the same budget, and
  an unpacked integer against `MaxIntegerBits` (`XP0008`). The work of every function is charged to the work budget of the evaluation.
- `unpack-integer` and `unpack-unsigned-integer` read up to 64 octets; a larger `$size` is `bin:integer-too-large` (the specification leaves
  the maximum implementation-defined).
- NaN is the quiet NaN on both sides of `pack-double`, `pack-float`, `unpack-double`, and `unpack-float`.

## Limitations

- Encodings: `UTF-8`, `UTF-16` (most significant octet first), `UTF-16LE`, `UTF-16BE`, `ISO-8859-1`, and `US-ASCII`, matched without regard to
  case, as for `fn:unparsed-text`; any other name is `bin:unknown-encoding`. Encoding and decoding are strict, so a character that the
  encoding cannot represent and an octet sequence that it does not allow are `bin:conversion-error`.
- An argument of type `xs:untypedAtomic` (an untyped node is atomized to it) follows the item coercion rules for a choice type: it is cast to
  `xs:hexBinary`, and to `xs:base64Binary` when that fails; when both fail the error is `FORG0001`. A string or a number is `XPTY0004`.
- The text functions work on XML characters: `bin:decode-string` raises `bin:conversion-error` for an octet sequence that decodes to a
  character that XML does not allow (such as U+0000).
- `bin:find` is a linear search, and the work that it charges is the work it does.
