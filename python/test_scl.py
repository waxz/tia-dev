import unittest

from scl import SclError, SclSource, Variable, tokenize

SOURCE = """\ufeffTYPE "Status"
VERSION : 0.1
   STRUCT
      running : Bool;
   END_STRUCT;
END_TYPE

FUNCTION_BLOCK "Motor"
{ S7_Optimized_Access := 'TRUE' }
VERSION : 0.1
   VAR_INPUT
      start, stop : Bool;   // END_VAR in a comment
   END_VAR
   VAR
      data { S7_SetPoint := 'True'} : Struct
         text : String[20] := 'BEGIN ; $' END_VAR';
      END_STRUCT;
      limit : Int := 5;
   END_VAR

BEGIN
   (* END_FUNCTION_BLOCK *)
   #data.text := 'x';
END_FUNCTION_BLOCK
""".replace("\n", "\r\n")


class ParserTests(unittest.TestCase):
    def test_blocks_sections_and_variables(self):
        source = SclSource(SOURCE)
        self.assertEqual([("TYPE", "Status"), ("FUNCTION_BLOCK", "Motor")],
                         [(b.kind, b.name) for b in source.blocks])
        motor = source.block("motor")
        self.assertEqual([Variable("start", "Bool"), Variable("stop", "Bool")], motor.variables("VAR_INPUT"))
        self.assertEqual(["data", "limit"], [v.name for v in motor.variables("VAR")])
        self.assertEqual("Int", motor.variables("VAR")[1].type)
        self.assertIn("#data.text := 'x';", motor.body)

    def test_function_and_data_block(self):
        source = SclSource('FUNCTION "F" : Void\nBEGIN\nEND_FUNCTION\n'
                           'DATA_BLOCK "D"\n"Motor"\nBEGIN\nEND_DATA_BLOCK\n')
        self.assertEqual("Void", source.block("F").return_type)
        self.assertEqual("DATA_BLOCK", source.block("D").kind)

    def test_edits_keep_the_rest_of_the_text(self):
        source = SclSource(SOURCE)
        source.add_variable("Motor", "VAR_INPUT", "reset : Bool;")
        source.add_variable("Motor", "VAR_OUTPUT", "worn : Bool;")
        source.add_statement("Motor", "#worn := \"IsWorn\"(#limit);")
        source.add_block('FUNCTION "IsWorn" : Bool\nBEGIN\n   #IsWorn := TRUE;\nEND_FUNCTION', before="Motor")

        self.assertEqual(["Status", "IsWorn", "Motor"], [b.name for b in source.blocks])
        motor = source.block("Motor")
        self.assertEqual(["start", "stop", "reset"], [v.name for v in motor.variables("VAR_INPUT")])
        self.assertEqual([Variable("worn", "Bool")], motor.variables("VAR_OUTPUT"))
        self.assertTrue(motor.body.rstrip().endswith('"IsWorn"(#limit);'))
        self.assertNotIn("\n", source.text.replace("\r\n", ""))  # one kind of line end
        kept = iter(source.text.splitlines())
        self.assertTrue(all(line in kept for line in SOURCE.lstrip("\ufeff").splitlines()))

    def test_duplicates_are_refused(self):
        source = SclSource(SOURCE)
        with self.assertRaises(ValueError):
            source.add_variable("Motor", "VAR_OUTPUT", "Start : Bool;")
        with self.assertRaises(ValueError):
            source.add_block('FUNCTION "motor" : Void\nBEGIN\nEND_FUNCTION')

    def test_errors_give_the_position(self):
        with self.assertRaises(SclError) as raised:
            SclSource('FUNCTION_BLOCK "A"\nBEGIN\n')
        self.assertIn("END_FUNCTION_BLOCK", str(raised.exception))
        with self.assertRaisesRegex(SclError, "line 2, column 1"):
            SclSource("\nnonsense")
        with self.assertRaises(SclError):
            tokenize("a := 'open")


if __name__ == "__main__":
    unittest.main()
