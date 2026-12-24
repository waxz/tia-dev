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
