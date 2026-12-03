# Date and time formatting

`fn:format-date`, `fn:format-dateTime`, and `fn:format-time` (Functions and Operators 3.1, 9.8), each in two and in five arguments, for
XPath 3.0 and 3.1 and, with the XSLT 2.0 host flag, for XPath 2.0 (error codes `XTDE1340` and `XTDE1350`). `Registration.cs` stages the
functions into the default catalog; `DatePicture` reads the picture string (literal text, `[[` and `]]`, component specifiers,
presentation modifiers, width modifiers), `DateFormatter` writes the components. Integer presentation (digit patterns of any Unicode
digit family, roman, alphabetic, English words, ordinals) is the component of `fn:format-integer` (`IntegerPicture` and `IntegerFormatter`).
The output does not depend on the culture or the time zone data of the operating system.

Components: `Y M D d F W w H h P m s f Z z C E`. A component that the type does not have is `FOFD1350`; a malformed picture or calendar is
`FOFD1340`. Names of months and days, the day period markers, and the eras come from hand-written name tables of this library, one file per
language (`DateNames<Language>.cs`, selected by `DateNamesRegistry`); a maximum width selects the conventional abbreviation of the table
(three letters in English) and cuts it to the width.

## Languages

The language argument is a BCP 47 tag matched by its primary subtag without regard to case (`de`, `DE`, and `de-AT` select German). An
absent or empty argument and the two-argument forms use English. The tables are embedded, no culture and no external data package is used,
so the output is identical on every target framework.

| Tag  | Language | Months, days, AM/PM, eras                                       |
| ---- | -------- | --------------------------------------------------------------- |
| `en` | English  | January, Monday, Am/Pm, BC/AD                                   |
| `de` | German   | Januar, Montag, AM/PM, v. Chr./n. Chr.                          |
| `fr` | French   | Janvier, Lundi, AM/PM, av. J.-C./ap. J.-C.                      |
| `es` | Spanish  | Enero, Lunes, a. m./p. m., a. C./d. C.                          |
| `it` | Italian  | Gennaio, Lunedì, AM/PM, a.C./d.C.                               |
| `nl` | Dutch    | Januari, Maandag, a.m./p.m., v.Chr./n.Chr.                      |

A table holds each name in the form of the title presentation (`Nn`); `N` and `n` derive the upper and the lower case with a fixed Latin-1
mapping. Any other tag, and a tag that is not well formed, falls back to English and starts the result with `[Language: en]`.

## Limitations

- The Gregorian calendar only (DEF-72, #84): a requested calendar other than `AD`, `CE`, or `ISO` starts the result with `[Calendar: AD]`,
  as the specification prescribes.
- Six languages have name tables (DEF-71, #83); every other language falls back to English with `[Language: en]`. The numbers are written by
  the integer formatter, whose word (`[Dw]`) and ordinal (`[D1o]`) presentations are English in every language, and the calendar name
  `[C]` is `AD` or `ISO`. Plural and grammatical forms of the names (genitive, locative) are not modeled.
- The week of the year, the week of the month, and the day of the week follow the ISO 8601 rules (Monday is the first day) in every calendar.
- The place argument is accepted and not used: no time zone database is read, so a time zone name (`[ZN]`) is the offset as `GMT+hh:mm`.
- The year is written without its sign; use `[E]` for the era (`AD`, `BC`).
- A digit pattern with two or more digit signs and no width modifier limits the year and the fractional seconds to that many digits.
- The minimum width does not pad names, and the maximum width does not shorten non-decimal numbers or time zones.
- The QT3 test sets `fn/format-date`, `fn/format-dateTime`, and `fn/format-time` stay in the baselines of the XPath 3.0 and 3.1 tiers until the
  runner compiles XPath 3.0 queries; cases that need a time zone database or languages without a table stay excluded.
