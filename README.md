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

The result is `bin\Release\net48\tia.exe`. Siemens assemblies are not copied; they are
loaded from the TIA installation (`TIA_OPENNESS_API` overrides the folder).

On first use TIA Portal asks whether to allow the program. "Yes to all" records this
exact file, so the question returns after each rebuild.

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

`download` changes a PLC or PLCSIM instance. It needs `--yes`, and only stops the CPU with
`--allow-stop`. Questions about deleting data, overwriting a memory card or resetting the
module are left unanswered, so TIA aborts where it needs an answer. The PLC password comes
from `TIA_PLC_PASSWORD`; an unverified PLC certificate is trusted only with `--trust-plc`.

```powershell
tia interfaces
tia download --mode PN/IE --interface PLCSIM --target "1 X1" --allow-stop --yes
```

### Import folders

Block and type names are unique within a PLC, so `--folder` cannot make a second copy of an
object that already exists in another group; a SimaticSD import then fails with
`document import failed`. Import into the object's existing group to replace it.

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
