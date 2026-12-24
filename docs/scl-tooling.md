# SCL language server, parser and compile check: evaluation

Assessed 2026-12-24. `s7-lsp` was installed and run; for the other projects only their pages were read.

## Short answer

- **No SCL language server is ready.** `s7-lsp`, the one candidate, rejects real TIA exports (trial below).
- **Do not write a compiler.** TIA Portal is the compiler, and `tia` already drives it.
- **`SCLV4_e.pdf` is not the right grammar reference** for S7-1500 SCL.
- **Recommended:** use TIA as the check; fix `s7-lsp` upstream if editor features are wanted.

## Existing language servers

| Project | Usable from Claude Code | License | State by its own account |
|---|---|---|---|
| [Czarnak/s7-lsp](https://github.com/Czarnak/s7-lsp) | Yes in principle: a Python server over stdio | MIT | "Still in development"; 4 stars |
| [BjAlvestad/vscode-simatic-scl](https://github.com/BjAlvestad/vscode-simatic-scl) | No: a VS Code extension | none shown | "not ready for use" |
| [tia-forge/tialink](https://github.com/tia-forge/tialink) | Not a language server: a paid MCP gateway to TIA | closed | commercial |
| [Svyatogor3757/vscode-scl](https://github.com/Svyatogor3757/vscode-scl) | No: highlighting and snippets | unclear | editor assistance |

`s7-lsp` lists syntax and semantic diagnostics (undeclared variables, unknown types, duplicate
declarations, invalid assignments), symbols, go to definition, references, hover and completion
for `.scl`, `.udt`, `.db` and `.s7dcl`. Its README leaves open whether the PyPI package is
published and does not give a start command.

Siemens' own AX language server, used by the AX projects beside this one, is for AX Structured
Text. It was not tried on TIA SCL; the dialects differ (quoted block names, `#` locals,
`BEGIN`, `DATA_BLOCK`, attributes), so do not expect it to work.

## Trial of `s7-lsp` (commit 433c466)

Installed in a virtual environment and driven over stdio. The corpus was seven SCL, DB and UDT
files (3,397 lines) exported from Siemens' LMQTT client example, which TIA compiles with no errors.

**As exported: six of the seven files get a syntax error in their header**, so nothing below is
checked. Removing the `TITLE`, `AUTHOR`, `FAMILY` and `NAME` lines gets further, then:

| File | Then stops at or reports (all false) |
|---|---|
| `LMQTT_Client.scl` (3,068 lines) | syntax error at `Array[*] of Byte` |
| `LMQTT_ConvertToUtf8.scl` | syntax error at `WCHAR#' '` |
| `MqttDb.db` | syntax error at its `VAR` section |
| `IsIPAddress.scl` | `#IsIPAddress := ...` (the return value) as undeclared; system type `IP_V4` unknown |

On a small block with one mistake introduced at a time:

| Caught | Missed |
|---|---|
| missing `;` and `END_IF` (message names only a character) | `Bool` or `String` assigned to an `Int` |
| undeclared `#variable`, unknown type, duplicate declaration | call of a block that does not exist |
| assignment to a `VAR_INPUT` | wrong parameter name of a timer |
| | undeclared name written without `#` |

`TON_TIME` was reported as an unknown type in correct code. Hover, go to definition,
references and completion of locals worked; the outline lists only the `VAR` sections.

**Verdict:** not ready for TIA exports, and not worth wiring into Claude Code yet, as false
errors would mislead. The header lines, `Array[*]`, typed character literals, the return value
and the system types are each small, well-defined fixes to offer upstream (MIT license).
After those, try the corpus again: the parser may stop at further constructs.

### Wiring a server into Claude Code

A plugin declares it in `.claude-plugin/plugin.json` ([reference](https://code.claude.com/docs/en/plugins-reference)):

```json
{
  "name": "scl-lsp",
  "lspServers": {
    "scl": {
      "command": "s7-lsp",
      "extensionToLanguage": { ".scl": "scl", ".udt": "scl", ".db": "scl" }
    }
  }
}
```

This is untested, and the `command` is assumed from the package's entry point.

## The manual

`SCLV4_e.pdf` is *Structured Control Language (SCL) for S7-300/S7-400*, Siemens 1998.

| Good for | Not good for |
|---|---|
| block structure (chapter 8) | S7-1500 types: `LREAL`, `LINT`, `VARIANT` never appear |
| lexical rules (appendix B) | `REGION` never appears |
| operator precedence, control statements (13, 15) | symbolic names, optimised blocks and system instructions as TIA uses them today |
| source order: called blocks before callers (8.1) | a machine-readable grammar: appendix C is syntax diagrams, lost in text extraction |

Use the TIA Portal help of the installed version as the reference, and real exports as the test corpus.

## Parser

| Level | Gives | Effort | Status |
|---|---|---|---|
| 1. Blocks, sections, declarations | safe text edits: add blocks, variables, statements | small | done: `python/scl.py` |
| 2. Statements and expressions to a syntax tree | refactoring, call graph, unused variables | weeks | not started |
| 3. Names and types across files | semantic diagnostics | months: every instruction and library signature is needed | not started |

For level 2: a hand-written recursive descent parser over the tokens of `scl.py`, or a `lark`
grammar as `s7-lsp` uses. It needs error recovery, so that one mistake does not hide the rest
of a file, and positions on every node. Start from exports of real projects: the manual's
grammar would reject current code.

`scl.py` does not check anything inside a body. A file it accepts can still fail in TIA.

## Compile check

TIA is the only authority. What exists today:

```python
with Tia(r"C:\Temp\check\Check.ap21") as tia:
    plc = tia.plc()
    plc.import_sources("Types.udt", "Motor.scl")
    for message in plc.compile()["messages"]:
        print(message["state"], message["text"])
```

- Use a scratch copy of the project: importing overwrites blocks of the same name.
- Keep one session open; starting TIA Portal is the slow part.
- An import that fails reports an error message rather than per-line diagnostics. Compile
  messages name the block, with the line number in the text when TIA gives one.

A compiler of our own would have to reproduce TIA's type rules and instruction set, and its
"no errors" would still need TIA to confirm it. Not worth building.

## Language server, if `s7-lsp` falls short

1. **Diagnostics from TIA** (days): on save, import into a scratch project, compile, map the
   messages back to lines. Accurate, but slow, and Windows with a TIA licence only.
2. **Syntax and symbols** (weeks): a `pygls` server over the level 2 parser: diagnostics,
   outline, go to definition.
3. **Semantics** (months): level 3. Contributing to `s7-lsp` is likely cheaper than starting over.

## Running without "Yes to all"

TIA approves an exact file. Its entry under
`HKLM\SOFTWARE\Siemens\Automation\Openness\AllowList\tia.exe` holds the path, the file's
last-write time (UTC) and its SHA-256 hash in Base64. On this machine the newest entry matches
the current build exactly, and there is one entry for each build that was approved. Normal
users can only read the key; writing it needs administrator rights.

**Done: a stable launcher.** TIA checks the exe only, so `tia.exe` now just loads `tia.core.dll`.
Tested: after a change to the DLL a command ran against TIA with no new approval entry. The cost
is that the approval covers whatever DLL lies beside the exe.

| Way | Clicks | Verdict |
|---|---|---|
| Stable launcher, installed with `install.ps1` | once | **in use** |
| An administrator script that writes the entry after each build | none, after elevation is set up | possible, but removes the protection for whatever that script signs |
| Give your user write rights on the `tia.exe` key | none | any program running as you can approve itself under that name; not advised |
| Click the dialog by UI automation | none | the elevation prompt that follows is on the secure desktop, so it does not work unattended |

The dialog exists so that a person decides which programs may change engineering projects and
reach PLCs. No script for writing the approval entry is included here; the launcher keeps that
first decision with a person.
