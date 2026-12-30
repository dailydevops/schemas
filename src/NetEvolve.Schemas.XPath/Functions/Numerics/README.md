# Boolean and numeric functions

The boolean and numeric functions of the XPath 2.0 Functions and Operators (6.4 Functions on Numeric Values, section 9 Functions
and Operators on Boolean Values, and `fn:number` of section 2) on top of the function registry (`Functions/Binding`). One
registration file (`Registration.cs`) stages the group into the default catalog; one sealed class per function.

| Function                                      | Arity | Result type                                    | Notes                                                                                 |
| --------------------------------------------- | ----- | ---------------------------------------------- | ------------------------------------------------------------------------------------- |
| `fn:abs`, `fn:ceiling`, `fn:floor`            | 1     | the type of the argument                       | an `xs:untypedAtomic` value is read as `xs:double`; the empty sequence stays empty    |
| `fn:round`                                    | 1     | the type of the argument                       | a tie goes toward positive infinity: 2.5 gives 3, -2.5 gives -2                       |
| `fn:round-half-to-even`                       | 1..2  | the type of the argument                       | a tie goes to the even neighbor; the precision is the number of fraction digits kept  |
| `fn:round` (XPath 4.0)                         | 1..3  | the type of the argument                       | the precision and the rounding mode may be the empty sequence (0 and `'half-to-ceiling'`)  |
| `fn:is-NaN` (XPath 4.0)                       | 1     | `xs:boolean`                                   | `true` for the `xs:float` or `xs:double` NaN only; nothing is cast                    |
| `fn:divide-decimals` (XPath 4.0)              | 2..3  | `fn:division-record`                           | the quotient cut off toward zero at the precision, and the exact remainder; FOAR0001  |
| `fn:number`                                   | 0..1  | `xs:double`                                    | NaN for the empty sequence and for a value that cannot be converted; no argument: `.` |
| `fn:true`, `fn:false`                          | 0     | `xs:boolean`                                   |                                                                                       |
| `fn:boolean`, `fn:not`                        | 1     | `xs:boolean`                                   | wrappers over the effective boolean value of `XPathAtomization`                       |

- An `xs:integer` and an `xs:decimal` are exact at any width: an integer beyond 64 bits stays an `xs:integer` (an item of the decimal
  family that carries the `xs:integer` type) through `fn:abs` and `fn:round-half-to-even` with a negative precision.
- An argument of a type derived from `xs:integer` (`xs:int`, `xs:long`, `xs:unsignedByte`, and so on) is accepted where the parameter is
  `xs:numeric`, and the QT3 cases that build such arguments are selected in `Qt3NumericSelection` (#746).
- A floating-point zero keeps the sign of the argument: `fn:round(-0.3e0)`, `fn:ceiling(-0.3e0)`, and `fn:floor(-0e0)` give negative
  zero, and `fn:abs(-0e0)` gives positive zero. NaN and the infinities are their own result.
- `fn:round` with a precision (XPath 3.0 and 3.1 only; XPath 2.0 reports XPST0017) is a function of its own over the same name. A tie goes toward
  positive infinity at the chosen precision, so 1.125 with a precision of 2 gives 1.13 and -1.125 gives -1.12, and a float or a double goes
  through its exact decimal value as `fn:round-half-to-even` does (#727).
- `fn:round` rounds a double by its exact fraction (the floor of the value, then the tie test), not by `Math.Floor(value + 0.5)`,
  which is wrong for 0.49999999999999994. A float is rounded as a double and narrowed again, which is exact.
- `fn:round-half-to-even` with a float or a double casts to `xs:decimal` through the exact binary value, rounds, and casts back, as
  the specification states: 0.125 rounded to two digits is 0.12, and the float nearest to -0.05 rounded to one digit is -0.1.
- `fn:round` under XPath 4.0 (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407; #3332) is a `V40` overload of two or three arguments that
  the registry resolves before the XPath 3.0 and 3.1 form, which stays as it is (no third argument, and an empty precision is XPTY0004). The mode is
  one of the nine names `floor`, `ceiling`, `toward-zero`, `away-from-zero`, `half-to-floor`, `half-to-ceiling` (the default), `half-toward-zero`,
  `half-away-from-zero`, and `half-to-even`; any other value is XPTY0004. A float or a double goes through its exact decimal value for every mode, so
  `round(0.125e0, 2, 'half-to-floor')` is 0.12 and `round(35.425e0, 2)` is 35.42, and a zero result keeps the sign of the argument. A value that is
  closer to zero than a tenth of the unit gives the mode's answer without a power of ten of the size of the unit, so a precision of -2^31 is cheap; a
  decimal or an integer result with more than 4,096 digits is FOAR0002, where a double result beyond its range is an infinity.
- `fn:is-NaN` takes `xs:anyAtomicType` exactly once, so an array is atomized, the empty sequence and a sequence of two items are XPTY0004, and a map or a function
  item is FOTY0013. An `xs:untypedAtomic` value and the string `"NaN"` are not cast and give `false`.
- `fn:divide-decimals` gives a map labeled with the built-in record type `fn:division-record`. The quotient is the multiple of ten to the power of minus the
  precision that is the furthest from zero whose product with the divisor does not exceed the value; the remainder is the exact difference. The precision is
  adjusted to the range from -2^30 to 100,000 fraction digits, as the draft allows for an implementation limit; a precision below the digits of the value
  gives a zero quotient without building a power of ten of that size.
- `math:e`, `math:sinh`, `math:cosh`, and `math:tanh` (XPath 4.0) come from `System.Math`, so their last bit is that of the platform math library, as for
  `math:exp` and `math:log`.
- The functions allocate nothing for the 64-bit integer, float, and double paths, nor for an argument that the
  function leaves as it is; a decimal that changes and an integer beyond 64 bits allocate, as the data model documents.

## Limitations

- `fn:number` reports a lexical form beyond the digit cap of the datatype layer (4,096 digits) as FOCA0001, as the function
  conversion does (#621, #660), because it is an implementation limit and not an invalid form; the specification gives a number
  or an infinity.
- A precision of an `xs:integer` beyond 64 bits is saturated to the 64-bit range by `fn:round-half-to-even`, which keeps every digit for a
  positive precision and clears every digit for a negative one (#719).
- The XPath 1.0 compatibility mode is not applied by the functions: it converts the arguments of a call before the function sees them
  (`Compatibility/CompatibilityFunctionConversion`), and `fn:floor`, `fn:ceiling`, `fn:round`, and `fn:abs` keep the XPath 2.0 rules for a
  string or an untyped argument that is not a number.
