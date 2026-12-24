"""A block-level parser for SCL source files, as TIA Portal exports and imports them.

It finds the blocks of a file, their variable sections and their bodies, and edits them by
inserting text, so everything it does not touch stays byte for byte. It does not parse
expressions or statements and does not check types: TIA Portal's compile does that.

    source = SclSource(text)
    motor = source.block("Motor")
    motor.variables("VAR_OUTPUT")          # [Variable("status", '"MotorStatus"')]
    source.add_variable("Motor", "VAR_OUTPUT", "worn : Bool;")
"""
import re
from dataclasses import dataclass

__all__ = ["SclSource", "Block", "Section", "Variable", "SclError", "tokenize"]

BLOCKS = {
    "FUNCTION_BLOCK": "END_FUNCTION_BLOCK",
    "FUNCTION": "END_FUNCTION",
    "ORGANIZATION_BLOCK": "END_ORGANIZATION_BLOCK",
    "DATA_BLOCK": "END_DATA_BLOCK",
    "TYPE": "END_TYPE",
}
SECTIONS = {"VAR", "VAR_INPUT", "VAR_OUTPUT", "VAR_IN_OUT", "VAR_TEMP", "VAR CONSTANT"}

_TOKEN = re.compile(r"""
      (?P<comment>//[^\n]*|\(\*.*?\*\)|/\*.*?\*/)
    | (?P<attribute>\{(?:'(?:\$.|[^'$])*'|[^'}])*\})
    | (?P<string>'(?:\$.|[^'$\n])*')
    | (?P<name>"[^"\n]*")
    | (?P<word>[^\W\d]\w*)
    | (?P<number>\d[\w.#]*)
    | (?P<symbol>:=|=>|<>|<=|>=|\.\.|\*\*|[-+*/=<>&;:,.()\[\]#%])
    | (?P<space>\s+)
""", re.VERBOSE | re.DOTALL)


class SclError(Exception):
    def __init__(self, message, text, position):
        line = text.count("\n", 0, position) + 1
        column = position - text.rfind("\n", 0, position)
        super().__init__(f"line {line}, column {column}: {message}")
        self.line, self.column = line, column


@dataclass(frozen=True)
class Token:
    kind: str
    text: str
    start: int
    end: int

    @property
    def word(self):
        """The keyword this token may be; SCL keywords ignore case."""
        return self.text.upper() if self.kind == "word" else None


def tokenize(text):
    """All tokens but white space and comments."""
    tokens, position = [], 0
    while position < len(text):
        match = _TOKEN.match(text, position)
        if not match:
            raise SclError(f"unexpected {text[position]!r}", text, position)
        if match.lastgroup not in ("space", "comment"):
            tokens.append(Token(match.lastgroup, match.group(), match.start(), match.end()))
        position = match.end()
    return tokens


@dataclass(frozen=True)
class Variable:
    name: str
    type: str


@dataclass
class Section:
    kind: str
    variables: list
    end: int  # where its END_VAR starts


@dataclass
class Block:
    kind: str
    name: str
    return_type: str
    start: int
    end: int
    sections: list
    begin: int = None  # where BEGIN starts
    body_end: int = None  # where the END_ keyword starts
    body: str = ""

    def section(self, kind):
        return next((s for s in self.sections if s.kind == kind.upper()), None)

    def variables(self, kind):
        section = self.section(kind)
        return section.variables if section else []


class SclSource:
    def __init__(self, text):
        self.text = text.lstrip("\ufeff")
        self.blocks = _Parser(self.text).blocks()

    def block(self, name):
        for block in self.blocks:
            if block.name.lower() == name.lower():
                return block
        raise KeyError(name)

    def _insert(self, position, addition):
        newline = "\r\n" if "\r\n" in self.text else "\n"
        addition = addition.replace("\r\n", "\n").replace("\n", newline)
        self.__init__(self.text[:position] + addition + self.text[position:])

    def add_block(self, code, before=None):
        """A block must come before the blocks that call it."""
        parsed = _Parser(code).blocks()
        for block in parsed:
            if any(b.name.lower() == block.name.lower() for b in self.blocks):
                raise ValueError(f"block {block.name} is already there")
        position = self.block(before).start if before else len(self.text)
        gap = "" if before or self.text.endswith("\n") else "\n"
        self._insert(position, gap + code.rstrip() + "\n\n")

    def add_variable(self, block_name, kind, declaration):
        """Adds "name : type;" to a section, creating the section when the block has none."""
        block, kind = self.block(block_name), kind.upper()
        name = declaration.split(":")[0].strip()
        if any(v.name.lower() == name.lower() for s in block.sections for v in s.variables):
            raise ValueError(f"{block.name} already declares {name}")
        section = block.section(kind)
        if section:
            self._insert(self._line_start(section.end), f"      {declaration}\n")
        elif block.begin is not None:
            self._insert(self._line_start(block.begin), f"   {kind}\n      {declaration}\n   END_VAR\n")
        else:
            raise ValueError(f"{block.name} takes no {kind}")

    def add_statement(self, block_name, statement):
        """Appends a statement at the end of the block's code."""
        block = self.block(block_name)
        if block.begin is None:
            raise ValueError(f"{block.name} has no code")
        self._insert(self._line_start(block.body_end), f"   {statement}\n")

    def _line_start(self, position):
        start = self.text.rfind("\n", 0, position) + 1
        return start if not self.text[start:position].strip() else position


class _Parser:
    def __init__(self, text):
        self.text = text
        self.tokens = tokenize(text)
        self.index = 0

    def peek(self):
        return self.tokens[self.index] if self.index < len(self.tokens) else None

    def take(self, what="more text"):
        token = self.peek()
        if token is None:
            raise SclError(f"expected {what} at the end", self.text, len(self.text))
        self.index += 1
        return token

    def fail(self, message, token):
        raise SclError(message, self.text, token.start)

    def blocks(self):
        found = []
        while self.peek():
            found.append(self.block())
        return found

    def block(self):
        first = self.take("a block")
        kind = first.word
        if kind not in BLOCKS:
            self.fail(f"expected a block, found {first.text!r}", first)
        name = self.take("the block name")
        if name.kind not in ("name", "word"):
            self.fail(f"expected the block name, found {name.text!r}", name)
        block = Block(kind, name.text.strip('"'), None, first.start, 0, [])
        if kind == "FUNCTION":
            self.expect(":")
            block.return_type = self.take("the return type").text.strip('"')
        closing = BLOCKS[kind]
        if kind == "TYPE":  # a STRUCT or an alias: nothing inside to edit
            block.end = self.until(closing).end
            return block

        while True:
            token = self.take(closing)
            if token.word in SECTIONS:
                block.sections.append(self.section(token))
            elif token.word == "STRUCT":  # a data block declared as one structure
                self.until("END_STRUCT")
            elif token.word == "BEGIN":
                block.begin = token.start
                closing_token = self.until(closing)
                block.body_end = closing_token.start
                block.body = self.text[token.end:closing_token.start]
                block.end = closing_token.end
                return block
            elif token.word == closing:
                block.end = token.end
                return block
            elif token.word and (token.word in BLOCKS or token.word.startswith("END_")):
                self.fail(f"{token.text} inside {block.name}, which lacks {closing}", token)

    def expect(self, symbol):
        token = self.take(repr(symbol))
        if token.text != symbol:
            self.fail(f"expected {symbol!r}, found {token.text!r}", token)

    def until(self, word):
        while True:
            token = self.take(word)
            if token.word == word:
                return token

    def section(self, first):
        kind = first.word
        following = self.peek()
        if kind == "VAR" and following and following.word == "CONSTANT":
            self.take()
            kind = "VAR CONSTANT"
        elif following and following.word in ("RETAIN", "NON_RETAIN", "DB_SPECIFIC"):
            self.take()
        variables, statement, depth = [], [], 0
        while True:
            token = self.take("END_VAR")
            if token.word == "END_VAR" and depth == 0:
                return Section(kind, variables, token.start)
            if token.word == "STRUCT":
                depth += 1
            elif token.word == "END_STRUCT":
                depth -= 1
            if token.text == ";" and depth == 0:
                variables.extend(self.declaration(statement))
                statement = []
            elif token.kind != "attribute":
                statement.append(token)

    def declaration(self, tokens):
        """name {, name} : type [:= value]"""
        colon = next((i for i, t in enumerate(tokens) if t.text == ":"), None)
        if colon is None or colon + 1 >= len(tokens):
            self.fail("a declaration is 'name : type;'", tokens[0]) if tokens else None
            return []
        end = next((i for i, t in enumerate(tokens) if i > colon and t.text == ":="), len(tokens))
        type_text = " ".join(self.text[tokens[colon + 1].start:tokens[end - 1].end].split())
        return [Variable(t.text.strip('"'), type_text) for t in tokens[:colon] if t.kind in ("word", "name")]
