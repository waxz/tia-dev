> **Archived (2026-12-27): moved to [waxz/plc-coding](https://github.com/waxz/plc-coding), folder [`workbench/`](https://github.com/waxz/plc-coding/tree/main/workbench), with this history.** Development continues there. There, a download or a write to a real PLC is refused when an AI agent runs it; see its README, "Safety boundary".

# tia: a command line for TIA Portal Openness

A single .NET Framework 4.8 executable over the installed TIA Portal V21 Openness API.

## Requirements

- TIA Portal V21 with Openness
- your Windows user in the `Siemens TIA Openness` group
- .NET SDK (to build)

## Build

```powershell
dotnet build -c Release
```

The result is `bin\Release\net48\tia.exe` and, with the code, `tia.core.dll`. Siemens assemblies are not copied; they are
loaded from the TIA installation (`TIA_OPENNESS_API` overrides the folder).

On first use TIA Portal asks whether to allow the program; see "Running unattended".

## Use

`tia help` lists every command.

```powershell
$env:TIA_PROJECT = "C:\Projects\Line1\Line1.ap21"

tia info
tia project info
tia blocks list
tia blocks export .\export\blocks
tia blocks export .\export\sd --format sd
tia blocks import .\export\blocks
tia source import .\Types.udt .\Motor.scl
tia compile
tia --attach auto blocks list        # the TIA Portal you already have open
```

Starting TIA Portal takes a while, so run several commands in one session:

```powershell
Get-Content .\build.tia | tia shell
```

```text
source import "C:\src\Motor.scl"
compile
blocks export C:\out\blocks
```

A piped script stops at the first command that fails.

### Saving

A project that `tia` opened, created or retrieved is saved after a command changes it
(`--no-save` turns that off). A project you had open yourself (`--attach`) is left unsaved
unless you pass `--save`.

### Download

`download` changes a PLC or PLCSIM instance and needs `--yes`.

TIA asks questions during a download. These are answered by default:

| Question | Default |
|---|---|
| `CheckBeforeDownload` | `true` |
| `ConsistentBlocksDownload` | `ConsistentDownload` |
| `AlarmTextLibrariesDownload` | `ConsistentDownload` |
| `StartModules` | `StartModule` (not with `--no-start`) |
| `StopModules` | only with `--allow-stop` |

Every other question keeps TIA's default, and is printed afterwards with the `--answer` that
would settle it. TIA aborts the download where it needs an answer. `download --list-answers`
shows every question of the installed version and its choices, without connecting.

Some choices lose data: `DataBlockReinitialization=StopPlcAndReinitialize` resets data block
values, and `ResetModule=DeleteAll` or `InitializeMemory=AcceptAll` clear the PLC.

Passwords come from `TIA_PASSWORD_<Question>`, else `TIA_PLC_PASSWORD`. An unverified PLC
certificate is trusted only with `--trust-plc`.

```powershell
tia interfaces
tia download --list-answers
tia download --mode PN/IE --interface PLCSIM --target "1 X1" --allow-stop --yes `
    --answer DataBlockReinitialization=StopPlcAndReinitialize
```

### Import folders

Block and type names are unique within a PLC, so `--folder` cannot make a second copy of an
object that already exists in another group; a SimaticSD import then fails with
`document import failed`. Import into the object's existing group to replace it.

## Example workflows

PowerShell scripts in `examples/`; each runs its commands in one TIA session and stops at the
first failure. `Get-Help .\examples\Export-Plc.ps1 -Full` shows the parameters.

| Script | Does |
|---|---|
| `New-ProjectFromSources.ps1` | new project with a CPU 1511, blocks generated from `examples/source`, compile |
| `Export-Plc.ps1` | types, tag tables and blocks of a PLC (and of named software units) into folders; does not save the project |
| `Import-Plc.ps1` | imports those folders into a PLC and compiles |

```powershell
.\examples\New-ProjectFromSources.ps1 -Directory C:\Temp\demo
.\examples\Export-Plc.ps1 -Project C:\Temp\demo\Demo\Demo.ap21 -Out C:\Temp\export -Compile
.\examples\Import-Plc.ps1 -Project C:\Projects\Other\Other.ap21 -From C:\Temp\export
```

## Python

`python/tia` drives `tia.exe serve` with the standard library only; one `Tia` object is one
TIA Portal session. `tia.run("blocks", "list")` reaches any command the classes do not wrap.

```python
import sys; sys.path.insert(0, r"C:\path\to\openness\python")
from tia import Tia

with Tia(r"C:\Projects\Line1\Line1.ap21", no_save=True) as tia:
    plc = tia.plc()
    for block in plc.blocks.list():
        print(block["folder"], block["name"], block["type"])
    plc.export_source("Motor.scl", "Motor", with_dependencies=True)
```

`python/scl.py` reads SCL source files block by block and edits them by inserting text. It
does not check statements; `compile` does.

| Script | Does |
|---|---|
| `python/example.py <dir>` | new project from `examples/source`, compile, export |
| `python/workflow_scl_roundtrip.py <dir>` | new project with CPU, input module and IP address; then export a block as SCL, add a function, import, compile |

See [docs/scl-tooling.md](docs/scl-tooling.md) for language server and compile-check options.

## Running unattended

TIA Portal approves `tia.exe` by path, last-write time and hash, and asks again when any of them
changes. `tia.exe` is therefore only a launcher (`launcher/`) for `tia.core.dll`, which holds all
the code. Code changes leave the launcher alone, so one "Yes to all" lasts until the launcher
itself changes or a clean build rewrites it.

For automation, install outside the build folder, approve once, and point Python at it:

```powershell
.\install.ps1 -Destination C:\Tools\tia
[Environment]::SetEnvironmentVariable('TIA_CLI', 'C:\Tools\tia\tia.exe', 'User')
```

Run `install.ps1` again after a build to update; it keeps an identical `tia.exe` untouched.

**The approval covers whatever `tia.core.dll` lies beside the approved exe.** Anything that can
replace that file gets Openness access without a prompt. Install to a folder that only you can
write to, or only administrators if other programs run under your account.

## Example: TCP client on PLCSIM Advanced

`python/workflow_tcp_plcsim.py` creates a project with a TCP client (`examples/tcp/TcpClient.scl`),
builds it, downloads it to a running PLCSIM Advanced instance and serves the PLC from this PC.
Twice a second the PLC sends `(sequence, last value received)` as two big-endian `DInt`; the server
answers `(sequence, 2 * sequence)`, so an echoed value shows that data went both ways.

Start the instance first, in "TCP/IP Single Adapter" mode, then:

```powershell
python python\workflow_tcp_plcsim.py C:\Temp\tcp --download --trust-plc
```

| Option | Default | Meaning |
|---|---|---|
| `--plc-ip` | `192.168.10.20` | address of the instance, written into the project |
| `--pc-ip` | `192.168.10.11` | this PC's address on the PLCSIM adapter, where the server listens |
| `--interface` | `Siemens PLCSIM Virtual Ethernet Adapter` | adapter for the download, see `tia interfaces` |
| `--port` | `2000` | server port |

`--trust-plc` accepts a certificate TIA does not know; use it only for a PLC you know to be yours.
The download stops and restarts the CPU. PLCSIM also needs blocks compiled with simulation support,
which the script switches on with `tia project simulation on`.

Tested on PLCSIM Advanced V8.0: the PLC connected, every telegram after the first echoed the
server's value, and it reconnected to a restarted server. `TcpClient_DB.connectStatus` and
`.lastError` show why a connection fails.

In S7 SCL, reading a timer's `Q` updates the timer. `#t(IN := NOT #t.Q, ...)` can therefore reset
it before the rest of the block sees the pulse; copy `Q` to a variable and use that.

## Web monitor

A browser page that loads a TIA project, shows its tags and data block members, and monitors,
modifies, forces and plots them over classic S7 communication (`python-snap7`).

```powershell
python -m venv .venv
```

```powershell
.venv\Scripts\pip install -r python\webmon\requirements.txt
```

```powershell
cd python
```

```powershell
..\.venv\Scripts\python -m webmon.server --open
```

In the page, enter a `.ap21` file (or a folder with an earlier export) and press **Load**, which
takes about a minute with TIA Portal, then **Connect**. Click a variable to watch it, double-click
a group to watch all of it.

- **Trend panels:** **+ Panel** adds one; fill it with its **+ signal** list or the watch table's
  **Chart** column. On/off signals get their own lanes, text is written where it changes, and each
  number has its own scale. Click a signal's chip for its colour, fixed minimum and maximum, or
  a step line.
- **Layouts:** **Save as** stores the watch list, panels, scales, test controls and script, sizes
  and connection settings as `layouts/<name>.json`. Forces and typed values are not stored. The
  page as you left it also comes back by itself.
- **Interactive test:** add variables as controls (buttons, slider, entry) or indicators, or write
  a script and press **Run test**. Each `expect` reports how long the PLC took to answer:

  ```text
  set Cmd.start = true
  expect Rig_DB.running == true within 1
  expect Rig_DB.speed ~ 600 +- 5 within 3
  wait 0.5
  ```

  The times include the PC's polling, so read them as rough.

The demo project's `Cmd` block takes commands, and `Rig` answers: a motor that ramps to its
setpoint, a tank that fills and drains, and a number echoed back doubled.

What the PLC needs:

- **PUT/GET enabled** (`tia device attribute ProtectionEnablePutGetCommunication true`). It has no
  login: anyone who can reach the PLC can read and write it.
- **"Optimized block access" off** on every DB to monitor, including instance DBs (set it on the
  FB). Optimized DBs are listed as not monitorable. Tags in `%I`, `%Q`, `%M` work as they are.
- A compiled project that matches what is in the PLC. Addresses come from the project; after a
  change, download and load again, or the page reads the wrong bytes.

Limits:

- **Force is not TIA's force.** The value is written again before every sample, and the program or
  the input update can overwrite it in between. Forces end when you disconnect.
- **Sampling is by the PC**, 100 ms at the fastest: shorter pulses can be missed, unlike a TIA trace.
- Not shown: `DTL` and other date types, `WString`, multi-dimensional arrays, arrays of structures.
- The server listens on 127.0.0.1 only and has no login of its own.

To try it on PLCSIM Advanced, this builds and downloads a matching demo project:

```powershell
python python\workflow_monitor_demo.py C:\Temp\monitor --download --trust-plc
```

Tested with PLCSIM Advanced V8.0 and a CPU 1511 V2.8 program: 50 variables at 200 ms.

### Project tree and editors

The monitor page shows the loaded project as TIA does: devices and modules, program blocks, PLC
data types and PLC tags. Each object opens in its own tab; **Online & monitor** (title bar)
opens the watch table, tests and trends. The **Variables** tab of the tree is the flat list. Click a variable there to watch it, or right-click (or ⋯)
to add it to a trend. Drag the bars to resize the tree and the watch table.

There can be several watch tables (**+ Table**) as there are trend panels. Click a variable in a table,
a trend or the list to highlight it everywhere it is shown; its right-click menu jumps to it.

| Object | What can be edited |
|---|---|
| SCL block, data block, data type | its source text (ladder and FBD have none; they are only shown) |
| Tag table | name, data type, address and comment; add and delete tags |
| Device configuration | IP address and mask, writable module settings, plug a new module by order number |

The source editor colours SCL and checks it while you type, offline, with the same checks as the
[SCL language server](#scl-language-server). **Check with TIA** imports and compiles the text in TIA
Portal without saving.

**Save to project (compile)** backs the project folder up under `backups/`, applies the change,
compiles, and saves only if there are no errors; otherwise nothing is written. Nothing is downloaded
to the PLC. Saving is refused if the project was saved elsewhere since it was loaded, and needs the
project not to be open in TIA Portal. A block renamed in its source becomes a new block, and the old
one stays. Modules cannot be removed. Backups are not deleted automatically.

### Quick reload and CPU status

Exporting with TIA takes most of a load, so the last export of each project is kept in
`project_cache/` and used while the project has not been saved since; the status panel says when it
was made. **⟳ TIA** exports again regardless. **Recent…** reopens a project or reconnects to a PLC.
The title bar shows the connected CPU's RUN or STOP state and type; hover for its names, order
number and serial.

### Finding devices

**Scan…** on either page lists the accessible devices of one network interface, as TIA does, and
connects to the one you pick. It sends a PROFINET DCP identify request, so it needs Npcap (TIA or
Wireshark installations bring it) and finds devices that speak PROFINET. It does not assign IP
addresses or names.

## Example: games run by the PLC

Three games whose rules all run in the PLC (`examples/game`); the web page holds the pictures,
sends your input and draws what the game's data block says.

| Game | Code | What it is |
|---|---|---|
| Bolt Rally | `Rally.scl` | paddle and spark against a robot arm the PLC moves, in the spirit of [this PAC game](https://www.instructables.com/Programming-Video-Games-in-Industrial-Machine-Cont/) |
| Night Shift | `NightShift.scl` | a side-scrolling jumper: bring the fuses to the breaker door, two stages |
| Reversi | `Reversi.scl` | the board game, against the PLC |

The idea of several games, with the PLC computing and the screen only placing pictures, follows
[this Mitsubishi PLC game](https://note.com/big_endian/n/n75b5e5f89409?hl=en); the games here are
written for this repository. `Input.scl` holds what the page writes, `Main.scl` calls every game,
and only the one on the screen acts.

Start the web server and open the **PLC games** link. It is its own page, and nothing is built or
downloaded until you ask.

- **Load game into PLC** compiles all the code with TIA Portal, downloads it and connects (a minute
  or two). It replaces the PLC's whole program and switches PUT/GET on. For a simulator with a
  certificate TIA does not know, tick **trust PLC certificate**.
- **Connect** plays games that are already in the PLC from an earlier upload.
- **Code** is an SCL editor. **Check** compiles without touching the PLC, and **Compile and
  upload** downloads. Errors are listed with their file and row; click one to jump there. Edits are
  saved under `game_workspace/`; the files in `examples/game` stay as they are.

Only the page you last touched plays, and the games pause when it is hidden or shows the editor.

## Tests

```powershell
dotnet run -c Release --project tests
python -m unittest discover python
```

They cover argument parsing, import ordering, download answers and exit codes. They need the
installed Openness assemblies but never start TIA Portal, so they do not cover the commands
against a project; the example workflows are the check for those. The runner is a plain console
program, with no test package to install.

## Not covered

HMI, libraries, technology objects, watch tables, safety, R/H systems, going online and
comparing. For those, Siemens' TIA Scripting Python (support entry 109742322) is the
official higher-level tool.

## Sources

Written against the API as documented in the V21 XML files, using as references
[siemens/tia-portal-openness-code-snippets](https://github.com/siemens/tia-portal-openness-code-snippets),
[Repsay/tia-openness-api-client](https://github.com/Repsay/tia-openness-api-client)
(Python, built around the single `Siemens.Engineering.dll` of older versions) and the
TIA Scripting Python 1.4.3 manual.

## SCL language server

Offline checks for `.scl`, `.udt` and `.db` files, without TIA Portal:

- structure: unclosed blocks and brackets, missing `THEN`, `DO` or `;`
- names: undeclared `#` names, missing structure and DB members, unknown `"names"`
- types: assignments, operators and constants, by rules measured from TIA V21 (`sclang/tia_rules.json`)
- calls: parameters of the project's blocks, timers, edge triggers and common math functions

Instructions it does not list are left alone, so a clean result is not proof: TIA's compile is still
the last word. The project's names and types come from the exported sources and tag tables in the
folder. Blocks that have the IEC check switched on are stricter in TIA than here.

Claude Code: `.claude/skills/scl-lsp/` is the plugin. Start `claude` in this folder and accept the
trust prompt, or pass it to any session:

```powershell
claude --plugin-dir .claude\skills\scl-lsp
```

`python` must be on `PATH`. Other editors: run `python -m sclang.lsp` from `python/`. Set
`SCLANG_LOG` to a file to see what the server is asked.

## VS Code extension

SCL colouring, findings while you type, and check and compile with TIA Portal, for AX Code,
Antigravity IDE and other editors built on VS Code: see [vscode/README.md](vscode/README.md).
