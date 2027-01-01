# Callback signatures of fold-left, fold-right, scan, sort-with, and the array folds (XPath 4.0)

The XPath 4.0 engine declares the callback types of `fold-left`, `fold-right`, `scan`, `sort-with`, `array:fold-left`, and `array:fold-right` as the pinned draft spells them (`qt4cg/qtspecs` commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49`). The QT4 suite pinned in `tests/conformance/suites/qt4.json` spells them differently, so six cases of the test set `misc-BuiltInKeywords` stay known failures of both QT4 runs (issue #3706).

| Function | Pinned draft (engine) | QT4 suite |
|---|---|---|
| `fold-left` | `function(item()*, item(), xs:integer) as item()*` | two parameters |
| `fold-right` | `function(item(), item()*, xs:integer) as item()*` | two parameters |
| `scan` | two parameters | three parameters (`$acc`, `$item`, `$pos`) |
| `array:fold-left`, `array:fold-right` | a position parameter | two parameters |
| `sort-with` | `(function(item(), item()) as xs:integer)*` | `(fn(...) as xs:integer)+` |

Both sources cannot hold at once: adding the suite's types to the table of declared types fails `Xpath4CallbackSignatureTests` for the same functions. The engine keeps the draft until the draft and the suite are pinned to one state. `Xpath4CallbackSignatureTests.KeywordPartialApplication_DeviatesFromTheQt4SuiteSpelling_InXPath40` pins the current behavior.
