"""Tests of the Python API. None starts TIA Portal.

    python -m unittest discover python
"""
import os
import sys
import tempfile
import unittest
from pathlib import Path

from tia import _BUILT, Tia, TiaError

# Stands in for 'tia.exe serve': echoes each request back as the result.
FAKE = r"""
import json, sys
for line in sys.stdin:
    words = json.loads(line)
    if words[0] == "die":
        sys.exit(3)
    print("stray output")
    code = {"fail": 1, "usage": 2, "compile": 1}.get(words[0], 0)
    data = None if words[0] in ("fail", "usage") else {"words": words, "arguments": sys.argv[1:]}
    print("\x1e" + json.dumps({"code": code, "out": "printed", "err": "noted " + words[0], "data": data}),
          flush=True)
"""


class ClientTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        script = Path(folder.name, "fake.py")
        script.write_text(FAKE, encoding="utf-8")
        self.command = [sys.executable, str(script)]
        self.tia = Tia(command=self.command)
        self.addCleanup(self.tia.close)

    def test_session_options_follow_serve(self):
        with Tia("demo.ap21", no_save=True, command=self.command) as tia:
            arguments = tia.run("info")["arguments"]
        self.assertEqual(["serve", "--project", os.path.abspath("demo.ap21"), "--no-save"], arguments)

    def test_words_keep_quotes_spaces_and_non_ascii(self):
        words = ['a "b"', r"C:\x y\z", "Förderer"]
        self.assertEqual(words, self.tia.run(*words)["words"])
        self.assertEqual("printed", self.tia.output)

    def test_plc_adds_device_and_unit(self):
        words = self.tia.plc("PLC_1").unit("U1").blocks.list(name="M*")["words"]
        self.assertEqual(["blocks", "list", "--name", "M*", "--device", "PLC_1", "--unit", "U1"], words)

    def test_paths_are_made_absolute(self):
        words = self.tia.plc().types.import_files("a.xml", folder="F")["words"]
        self.assertEqual(["types", "import", os.path.abspath("a.xml"), "--folder", "F"], words)

    def test_download_needs_confirm(self):
        with self.assertRaises(TiaError) as raised:
            self.tia.plc().download("PN/IE", "PLCSIM")
        self.assertEqual(2, raised.exception.code)

    def test_download_words(self):
        words = self.tia.plc().download(
            "PN/IE", "PLCSIM", confirm=True, allow_stop=True, start=False,
            answers={"UpgradeTargetDevice": False, "DataBlockReinitialization": "NoAction"})["words"]
        self.assertEqual(
            ["download", "--mode", "PN/IE", "--interface", "PLCSIM", "--allow-stop", "--no-start", "--yes",
             "--answer", "UpgradeTargetDevice=false", "--answer", "DataBlockReinitialization=NoAction"], words)

    def test_failure_raises_with_the_message(self):
        with self.assertRaises(TiaError) as raised:
            self.tia.run("fail")
        self.assertEqual((1, "noted fail"), (raised.exception.code, str(raised.exception)))
        self.tia.run("info")  # the session goes on

    def test_compile_errors_return_a_result(self):
        self.assertEqual("compile", self.tia.plc().compile()["words"][0])

    def test_wrong_usage_raises_even_unchecked(self):
        with self.assertRaises(TiaError):
            self.tia.run("usage", check=False)

    def test_ended_process_is_reported(self):
        with self.assertRaisesRegex(TiaError, "exit code 3"):
            self.tia.run("die")
        with self.assertRaises(TiaError):
            self.tia.run("info")


@unittest.skipUnless(_BUILT.is_file(), "tia.exe is not built")
class ExecutableTests(unittest.TestCase):
    """The real protocol, with commands that need no TIA Portal session."""

    def test_round_trip(self):
        with Tia() as tia:
            self.assertIsNone(tia.run("help"))
            self.assertIn("Openness", tia.output)
            with self.assertRaises(TiaError) as raised:
                tia.run("Förderer")
            self.assertEqual(2, raised.exception.code)
            self.assertIn("Förderer", str(raised.exception))


if __name__ == "__main__":
    unittest.main()
