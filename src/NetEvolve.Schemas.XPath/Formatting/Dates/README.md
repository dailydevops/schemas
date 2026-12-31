# Date and time formatting

`fn:format-date`, `fn:format-dateTime`, and `fn:format-time` (Functions and Operators 3.1, 9.8), each in two and in five arguments, for
XPath 3.0 and 3.1 and, with the XSLT 2.0 host flag, for XPath 2.0 (error codes `XTDE1340` and `XTDE1350`). `Registration.cs` stages the
functions into the default catalog; `DatePicture` reads the picture string (literal text, `[[` and `]]`, component specifiers,
presentation modifiers, width modifiers), `DateFormatter` writes the components. Integer presentation (digit patterns of any Unicode
digit family, roman, alphabetic, English words, ordinals) is the component of `fn:format-integer` (`IntegerPicture` and `IntegerFormatter`).
The output does not depend on the culture; the time zone data of the platform is read only for the place argument.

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

## Calendars

The fourth argument is an EQName. A name in no namespace must be a designator of Functions and Operators 3.1, section 9.8.4.3 (any other
name is `FOFD1340`). The conversions are hand-written integer arithmetic (`DateCalendar*.cs`, selected by `DateCalendars`); no calendar class
of the base class library, no culture, and no external data package is used, so the output is identical on every target framework. The
day of the week is shared by all calendars; `[d]`, `[W]`, and `[w]` count in the year and the month of the selected calendar.

| Designator   | Calendar                                  | Notes                                                                                           |
| ------------ | ----------------------------------------- | ----------------------------------------------------------------------------------------------- |
| `AD`, `CE`   | Gregorian                                 | The default; `[C]` writes `AD`.                                                                 |
| `ISO`        | Gregorian (ISO 8601)                      | `[C]` writes `ISO`.                                                                             |
| `OS`         | Old Style: the proleptic Julian calendar  | Leap year every fourth year; year 0 is 1 BC; month and era names come from the language table. |
| `BE`         | Buddhist Era                              | Gregorian year plus 543, the year starts on 1 January; eras `BE` and `BBE` (year 0 and below).  |
| `AH`         | Anno Hegirae: tabular civil Islamic       | 30-year cycle, epoch Friday 16 July 622 Julian; eras `AH` and `BH`; English transliterated month names (Muharram, Safar, Rabi' al-awwal, ..., Dhu al-Hijjah) in every language. |

The Islamic calendar is arithmetic, not observational: a date can differ by a day from Umm al-Qura or from a national calendar. A calendar
converts years of the Gregorian calendar between -1,000,000,000,000 and 1,000,000,000,000; a value beyond that range is written in the
Gregorian calendar with `[Calendar: AD]`. Not yet implemented (each needs its own verified conversion, and falls back as described):
`AME`, `EE` (Ethiopian), `SH` (Solar Hijri), `AM` (Hebrew), `AP`, `AS`, `CB`, `CL` (Chinese lunar), `CS`, `FE`, `JE` (Japanese eras), `KE`, `KY`, `ME`, `MS`,
`NS`, `RS`, `SE`, `SS`, `TE`, `VE`, and `ZR`.

## Limitations

- Six calendar designators have an implementation (DEF-72, #84, see Calendars); every other calendar of the specification starts the result
  with `[Calendar: AD]` and is written in the Gregorian calendar, as the specification prescribes.
- Six languages have name tables (DEF-71, #83); every other language falls back to English with `[Language: en]`. The numbers are written by
  the integer formatter, whose word (`[Dw]`) and ordinal (`[D1o]`) presentations are English in every language, and the calendar name
  `[C]` is the designator of the calendar. Plural and grammatical forms of the names (genitive, locative) are not modeled.
- The week of the year, the week of the month, and the day of the week follow the ISO 8601 rules (Monday is the first day) in every calendar, applied to the years and the months of that calendar.
- The place argument is resolved by `TimeZoneInfo.FindSystemTimeZoneById` (IANA names on .NET 6 and later, the host decides on .NET Standard 2.0): a `xs:dateTime` with a time zone is moved to the offset of the place at that instant, and `[ZN]` writes the abbreviation derived from the English display name (`EST`, `CEST`). A `xs:time` with a time zone moves to the standard offset of the zone, because a time has no date and so no daylight saving time. The country code `us`, in any letter case, does not move the value: `[ZN]` names the offset that the value has by the principal zones of the United States (`EST`, `CDT`, `HST`, by the offset the zone has at the instant of a `xs:dateTime` and by the standard offset of a `xs:time`) and `IST` for +05:30, and an offset without a name is written as the offset alone, without `GMT`. An unknown place (any other country code too), a value without a time zone, and `xs:date` keep the value, and a time zone name without an abbreviation is the offset as `GMT+hh:mm`.
- The year is written without its sign; use `[E]` for the era (`AD`, `BC`).
- A digit pattern with two or more digit signs and no width modifier limits the year and the fractional seconds to that many digits.
- The minimum width does not pad names, and the maximum width does not shorten non-decimal numbers or time zones.
- The QT3 test sets `fn/format-date`, `fn/format-dateTime`, and `fn/format-time` stay in the baselines of the XPath 3.0 and 3.1 tiers until the
  runner compiles XPath 3.0 queries; cases that need a time zone database or languages without a table stay excluded.
