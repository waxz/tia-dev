"""Python API for TIA Portal Openness, over ``tia.exe serve``.

One ``Tia`` object is one TIA Portal session::

    with Tia(project=r"C:\\Projects\\Line1\\Line1.ap21", no_save=True) as tia:
        for block in tia.plc().blocks.list():
            print(block["folder"], block["name"])

Only the standard library is used. The executable is taken from ``exe``, else the
``TIA_CLI`` environment variable, else this repository's Release build.
"""
import json
import os
import subprocess
import sys
from pathlib import Path

__all__ = ["Tia", "Plc", "TiaError"]

_MARKER = "\x1e"  # starts every reply line of 'tia serve'
_BUILT = Path(__file__).resolve().parents[2] / "bin" / "Release" / "net48" / "tia.exe"


class TiaError(Exception):
    """A command failed. ``code`` is the exit code (1 failed, 2 wrong usage)."""

    def __init__(self, message, code=1, output="", data=None):
        super().__init__(message)
        self.code = code
        self.output = output
        self.data = data


def _path(value):
    # tia.exe runs in its own working directory, so relative paths are resolved here.
    return os.path.abspath(os.fspath(value))


def _options(**values):
    """--name value for each value that is set; --name alone for True."""
    words = []
    for name, value in values.items():
        if value is None or value is False:
            continue
        words.append("--" + name.replace("_", "-"))
        if value is not True:
            words.append(str(value))
    return words


class Tia:
    """A running ``tia serve`` process: TIA Portal starts with the first command that needs it."""

    def __init__(self, project=None, *, attach=None, ui=False, upgrade=False,
                 save=False, no_save=False, exe=None, command=None):
        """``attach`` is a process id or "auto". ``command`` replaces the executable (for tests)."""
        if command is None:
            exe = exe or os.environ.get("TIA_CLI") or _BUILT
            if not os.path.isfile(exe):
                raise TiaError(f"tia.exe not found: {exe} (build it, or set TIA_CLI)")
            command = [os.fspath(exe)]
        arguments = [*command, "serve", *_options(
            project=None if project is None else _path(project),
            attach=attach, ui=ui, upgrade=upgrade, save=save, no_save=no_save)]
        self._process = subprocess.Popen(
            arguments, stdin=subprocess.PIPE, stdout=subprocess.PIPE, encoding="utf-8")
        #: What the last command printed.
        self.output = ""
        #: Its notes and warnings, such as "Project saved." or unanswered download questions.
        self.notes = ""

    def __enter__(self):
        return self

    def __exit__(self, *exception):
        self.close()

    def close(self):
        """Ends the session; TIA Portal closes if this session started it."""
        try:
            self._process.stdin.close()  # also when tia has already exited
        except OSError:
            pass
        self._process.wait()
        self._process.stdout.close()

    def _request(self, words):
        process = self._process
        try:
            process.stdin.write(json.dumps([str(word) for word in words]) + "\n")
            process.stdin.flush()
        except (OSError, ValueError):
            raise TiaError("the tia session has ended") from None
        for line in process.stdout:
            if line.startswith(_MARKER):
                return json.loads(line[len(_MARKER):])
            sys.stderr.write(line)  # anything TIA itself wrote
        raise TiaError(f"tia ended without a reply (exit code {process.wait()})")

    def run(self, *words, check=True):
        """Runs any command of ``tia help`` and returns its structured result, if it has one.

        With ``check=False`` a failed command that still has a result (compile errors,
        a partly failed import or export) returns it instead of raising.
        """
        reply = self._request(words)
        self.output, self.notes = reply["out"], reply["err"]
        code, data = reply["code"], reply["data"]
        if code != 0 and (check or data is None or code == 2):
            raise TiaError((self.notes or self.output).strip(), code, self.output, data)
        return data

    # Session and project

    def info(self):
        return self.run("info")

    def create_project(self, directory, name):
        """Returns the path of the new project file."""
        return self.run("project", "new", _path(directory), name)

    def retrieve_project(self, archive, directory):
        return self.run("project", "retrieve", _path(archive), _path(directory))

    def archive_project(self, directory, name):
        return self.run("project", "archive", _path(directory), name)

    def project_info(self):
        return self.run("project", "info")

    def devices(self):
        return self.run("devices")

    def catalog(self, text):
        return self.run("catalog", text)

    def add_device(self, type_identifier, name, station=None):
        self.run("device", "add", type_identifier, name, *([station] if station else []))
        return self.plc(name)

    def plc(self, name=None):
        """The PLC of that name, or the only one. The name is checked by the first command."""
        return Plc(self, name)


class _Objects:
    """Blocks, data types or tag tables of a PLC or software unit."""

    def __init__(self, plc, kind):
        self._plc = plc
        self._kind = kind

    def list(self, name=None):
        """Dictionaries with name, folder and, by kind, type, number, language, consistent or tags."""
        return self._plc._run(self._kind, "list", *_options(name=name))

    def export(self, directory, name=None, format="xml", check=True):
        """Returns the files written. ``format`` is "xml" or "sd" (blocks and types)."""
        return self._plc._run(self._kind, "export", _path(directory),
                              *_options(name=name, format=format), check=check)

    def import_files(self, *paths, folder=None, check=True):
        """Returns {"imported": [...], "failed": [{"file", "error"}]}."""
        return self._plc._run(self._kind, "import", *map(_path, paths),
                              *_options(folder=folder), check=check)


class Plc:
    def __init__(self, tia, name=None, unit=None):
        self.tia = tia
        self.name = name
        self.unit_name = unit
        self.blocks = _Objects(self, "blocks")
        self.types = _Objects(self, "types")
        self.tags = _Objects(self, "tags")

    def _run(self, *words, check=True):
        return self.tia.run(*words, *_options(device=self.name, unit=self.unit_name), check=check)

    def plug_module(self, type_identifier, name, slot):
        self._run("device", "plug", type_identifier, name, slot)

    def set_ip(self, address, mask=None):
        self._run("device", "ip", address, *_options(mask=mask))

    def units(self):
        return self._run("units", "list")

    def unit(self, name):
        """The same operations inside a software unit."""
        return Plc(self.tia, self.name, name)

    def import_sources(self, *paths, keep=False):
        """Generates blocks from text sources, in the order given."""
        self._run("source", "import", *map(_path, paths), *_options(keep=keep))

    def export_source(self, file, *names, with_dependencies=False):
        self._run("source", "export", _path(file), *names, *_options(with_deps=with_dependencies))
        return _path(file)

    def compile(self, hardware=False):
        """Returns state, errors, warnings and messages; compile errors do not raise."""
        return self._run("compile", *_options(hardware=hardware), check=False)

    def interfaces(self):
        return self._run("interfaces")

    def download(self, mode, interface, *, confirm=False, number=None, target=None, allow_stop=False,
                 start=True, hardware=False, changes=False, trust_plc=False, answers=None):
        """Changes a PLC or PLCSIM instance, so it needs ``confirm=True``.

        ``answers`` maps questions of ``tia download --list-answers`` to choices. Passwords
        come from the environment (TIA_PLC_PASSWORD) as it was when the session started.
        Questions left open are in ``tia.notes``.
        """
        if not confirm:
            raise TiaError("download changes a PLC: check the target, then pass confirm=True", 2)
        words = _options(mode=mode, interface=interface, number=number, target=target,
                         allow_stop=allow_stop, no_start=not start, hardware=hardware,
                         changes=changes, trust_plc=trust_plc, yes=True)
        for question, choice in (answers or {}).items():
            if isinstance(choice, bool):
                choice = "true" if choice else "false"
            words += ["--answer", f"{question}={choice}"]
        return self._run("download", *words, check=False)
