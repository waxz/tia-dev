"""Builds a project from the sources in examples/source, compiles it and exports its blocks.

    python python/example.py C:\\Temp\\demo
"""
import sys
from pathlib import Path

from tia import Tia

SOURCES = Path(__file__).resolve().parent.parent / "examples" / "source"
CPU = "OrderNumber:6ES7 511-1AK02-0AB0/V2.9"


def main(directory):
    with Tia() as tia:
        print("Project:", tia.create_project(directory, "Demo"))
        plc = tia.add_device(CPU, "PLC_1")

        # Data types first, then the blocks using them, then instance data blocks.
        plc.import_sources(*(SOURCES / name for name in ("Types.udt", "Motor.scl", "Motor_DB.db")))

        result = plc.compile()
        print(f"Compile: {result['errors']} error(s), {result['warnings']} warning(s)")
        if result["errors"]:
            return 1

        for block in plc.blocks.list():
            print(f"  {block['type']:<12} {block['number']:>4}  {block['name']}")
        for file in plc.blocks.export(Path(directory) / "export"):
            print("Exported", file)
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit("usage: python example.py <directory>")
    sys.exit(main(sys.argv[1]))
