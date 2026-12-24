"""Create a project, then change its SCL code through a text file.

    python python/workflow_scl_roundtrip.py C:\\Temp\\roundtrip

1. New project: CPU 1511, one input module, IP address; import an SCL block; compile; save.
2. Open it again: export the block as SCL text, parse it, add a function and call it,
   import the text, compile, save.
The CPU is firmware V2.8, which compiles without protection passwords; V2.9 asks for them.
"""
import sys
from pathlib import Path

from scl import SclSource
from tia import Tia

SOURCES = Path(__file__).resolve().parent.parent / "examples" / "source"
CPU = "OrderNumber:6ES7 511-1AK02-0AB0/V2.8"
INPUTS = "OrderNumber:6ES7 521-1BL00-0AB0/V2.1"

FUNCTION = """\
FUNCTION "IsWornOut" : Bool
{ S7_Optimized_Access := 'TRUE' }
VERSION : 0.1
   VAR_INPUT
      starts : Int;
      limit : Int;
   END_VAR

BEGIN
   #IsWornOut := #starts >= #limit;
END_FUNCTION
"""


def compile_or_stop(plc, hardware=False):
    result = plc.compile(hardware=hardware)
    what = "Hardware" if hardware else "Software"
    print(f"{what} compile: {result['errors']} error(s), {result['warnings']} warning(s)")
    if result["errors"]:
        raise SystemExit("\n".join(m["text"] for m in result["messages"] if m["state"] == "Error"))


def create(directory):
    with Tia() as tia:
        project = tia.create_project(directory, "RoundTrip")
        print("Created", project)
        plc = tia.add_device(CPU, "PLC_1")
        plc.plug_module(INPUTS, "Inputs", 2)
        plc.set_ip("192.168.0.10", mask="255.255.255.0")
        plc.import_sources(SOURCES / "Types.udt", SOURCES / "Motor.scl", SOURCES / "Motor_DB.db")
        compile_or_stop(plc, hardware=True)
        compile_or_stop(plc)
    return project


def change(project, text_file):
    with Tia(project) as tia:
        plc = tia.plc("PLC_1")
        plc.export_source(text_file, "Motor", with_dependencies=True)
        print("Exported", text_file)

        source = SclSource(text_file.read_text(encoding="utf-8-sig"))
        print("Parsed:", ", ".join(f"{b.kind} {b.name}" for b in source.blocks))
        source.add_block(FUNCTION, before="Motor")
        source.add_variable("Motor", "VAR_OUTPUT", "wornOut : Bool;")
        source.add_statement("Motor", '#wornOut := "IsWornOut"(starts := #status.starts, limit := 1000);')

        updated = text_file.with_name(text_file.stem + "_updated.scl")
        updated.write_text(source.text, encoding="utf-8-sig", newline="")
        plc.import_sources(updated)
        print("Imported", updated)
        compile_or_stop(plc)

        # Read it back from TIA, not from the file just written.
        check = text_file.with_name("check.scl")
        plc.export_source(check, "Motor", with_dependencies=True)
        result = SclSource(check.read_text(encoding="utf-8-sig"))
        names = [b.name for b in result.blocks]
        outputs = [v.name for v in result.block("Motor").variables("VAR_OUTPUT")]
        if "IsWornOut" not in names or "wornOut" not in outputs:
            raise SystemExit(f"The project does not hold the change: {names}, outputs {outputs}")
        print("Project now holds:", ", ".join(names))


def main(directory):
    directory = Path(directory).resolve()
    project = create(directory)
    change(project, directory / "Motor.scl")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit("usage: python workflow_scl_roundtrip.py <new directory>")
    main(sys.argv[1])
