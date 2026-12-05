# Integer formatting

`fn:format-integer` (Functions and Operators 3.1, 4.6), in two and three arguments, for XPath 3.0 and 3.1. `Registration.cs` stages the
function into the default catalog; `IntegerPicture` reads the picture string (reusable by the date and time formatting) and
`IntegerFormatter` writes the number. Values of any width are supported. The output does not depend on the culture of the operating system.

Sequences: decimal digit patterns (mandatory digits of any Unicode digit family, optional `#`, grouping separators regular or irregular),
`a` and `A`, `i` and `I`, `w`, `W`, and `Ww` (words in six languages, see below). The modifier `o` gives the ordinal for decimal digits and words.
An invalid picture is `FODF1310`; the empty sequence gives the zero-length string.

## Languages

The words and the ordinals come from hand-written tables of this library, one file per language (`IntegerWords<Language>.cs`, selected by
`IntegerWordsRegistry`). The language argument is a BCP 47 tag matched by its primary subtag without regard to case (`de`, `DE`, and `de-AT`
select German); an absent or empty argument and the two-argument form use English. No culture and no external data package is used, so the
output is identical on every target framework.

| Tag  | Language | `w`                              | `w;o`                | `1;o`  |
| ---- | -------- | -------------------------------- | -------------------- | ------ |
| `en` | English  | twenty-one                       | twenty-first         | 21st   |
| `de` | German   | einundzwanzig                    | einundzwanzigste     | 21.    |
| `fr` | French   | vingt et un                      | vingt et unième      | 21e    |
| `es` | Spanish  | veintiuno                        | vigésimo primero     | 21.º   |
| `it` | Italian  | ventuno                          | ventunesimo          | 21º    |
| `nl` | Dutch    | eenentwintig                     | eenentwintigste      | 21e    |

`W` writes upper case (German `ß` becomes `SS`), `Ww` capitalizes each word and each part after a hyphen. English counts up to the
decillions; the other languages count from 0 to 999 999 999 999, a larger value is written in decimal digits, which avoids the short and the
long scale of the big numbers. Any other language, and a tag that is not well formed, uses English; Functions and Operators 3.1 permits the
fallback and prescribes no marker text for `fn:format-integer`, so none is written (unlike the date formatting).

## Limitations

- Six languages have tables (DEF-70, #82); every other language falls back to English. The ordinal variation in parentheses (`o(-er)`, a
  grammatical gender or case) changes the ending in German (`-er`) and Italian (`-o`, `-a`, and the CLDR names `%spellout-ordinal-masculine` and
  `%spellout-ordinal-feminine`); in the other languages it is checked and ignored, and the ordinals are the masculine default (Spanish `primero`, French
  `premier`). French is the traditional orthography of France (`soixante-dix`, `quatre-vingts`, no hyphens around `et`). The date
  formatting still writes its number words (`[Dw]`) in English in every language.
- Alphabetic sequences for Greek, Cyrillic, Hiragana, and Katakana are selected by their first letter (`IntegerAlphabets`); `①`, `⑴`, and `⒈` count from 1 to 20 and then fall back to decimal digits, and `一` writes Japanese numerals up to 9999. Any other numbering sequence token falls back to `1`, which the specification permits; the traditional modifier has no effect (DEF-87, #99).
- `a` and `t` (alphabetic, traditional) have no effect.
- A value a sequence cannot show is written as decimal digits: zero as a letter or roman numeral, a roman numeral above 3999, and words
  above the decillions.
- Alphabetic and roman sequences have no ordinal form in English, so `o` has no effect on them.
- The QT3 test set `fn/format-integer` stays in the baseline of the XPath 3.0 tier until the runner compiles XPath 3.0 queries.
