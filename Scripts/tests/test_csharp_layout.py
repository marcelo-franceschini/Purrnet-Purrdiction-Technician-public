import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "CI"))
import csharp_layout


def issue_lines(text: str) -> list[int]:
    return sorted({number for number, _message in csharp_layout.layout_issues(text)})


class LayoutRuleTests(unittest.TestCase):
    def test_laid_out_code_has_no_issues(self):
        text = "class A\n{\n    void F()\n    {\n        a();\n        b();\n    }\n}\n"
        self.assertEqual(issue_lines(text), [])

    def test_block_with_a_statement_on_one_line_is_reported(self):
        self.assertEqual(issue_lines("void F() { a(); }\n"), [1])

    def test_lambda_block_on_one_line_is_reported(self):
        self.assertEqual(issue_lines("Foo(() => { a(); });\n"), [1])

    def test_nested_one_line_block_is_reported(self):
        self.assertEqual(issue_lines("if (x) { if (y) { a(); } }\n"), [1])

    def test_two_statements_on_one_line_are_reported(self):
        self.assertEqual(issue_lines("int a = 1; int b = 2;\n"), [1])

    def test_using_directives_on_one_line_are_reported(self):
        self.assertEqual(issue_lines("using A; using B;\n"), [1])

    def test_code_after_a_closing_brace_on_a_statement_line_is_reported(self):
        self.assertEqual(issue_lines("x = 1; }\n"), [1])

    def test_accessor_lists_are_exempt(self):
        self.assertEqual(issue_lines("public int X { get; private set; }\n"), [])
        self.assertEqual(issue_lines("public int X { get { return _x; } set { _x = value; } }\n"), [])
        self.assertEqual(issue_lines("public int X { get => _x; }\n"), [])

    def test_for_header_semicolons_are_not_statements(self):
        self.assertEqual(issue_lines("for (int i = 0; i < n; i++) Step(i);\n"), [])

    def test_single_statement_control_line_is_allowed(self):
        self.assertEqual(issue_lines('if(elapsed>12)Finish($"done {x}");\n'), [])

    def test_switch_body_with_case_labels_on_one_line_is_reported(self):
        self.assertEqual(issue_lines("switch(id){case A:a=1;break;case B:b=2;break;}\n"), [1])

    def test_switch_expression_is_not_reported(self):
        self.assertEqual(issue_lines('var v = x switch { 1 => "a", _ => "b" };\n'), [])

    def test_case_arms_keep_their_statements_on_their_lines(self):
        self.assertEqual(issue_lines("switch (x)\n{\n    case 1: a(); break;\n    default: b(); break;\n}\n"), [])
        wrapped = "switch (x)\n{\n    case 1:input.combat=new C{count=1,\n        a=c};break;\n}\n"
        self.assertEqual(issue_lines(wrapped), [])

    def test_literals_and_comments_are_ignored(self):
        self.assertEqual(issue_lines('var s = "a; b { c(); }";\n'), [])
        self.assertEqual(issue_lines("char c = ';';\n"), [])
        self.assertEqual(issue_lines("// a(); b();\n"), [])
        self.assertEqual(issue_lines('var t = $"{(x ? "{a}" : "b")}";\n'), [])

    def test_preprocessor_lines_are_ignored(self):
        self.assertEqual(issue_lines("#if UNITY_EDITOR\n"), [])

    def test_long_plain_line_is_reported(self):
        self.assertEqual(issue_lines('Log("' + "x" * 170 + '");\n'), [1])

    def test_long_interpolated_line_is_exempt(self):
        self.assertEqual(issue_lines('Log($"' + "x" * 170 + '");\n'), [])

    def test_long_line_inside_a_verbatim_string_is_exempt(self):
        self.assertEqual(issue_lines('var s = @"\n' + "y" * 170 + '\n";\n'), [])

    def test_line_of_exactly_the_limit_is_allowed(self):
        self.assertEqual(issue_lines('Log("' + "x" * (csharp_layout.MAX_LINE - 8) + '");\n'), [])


if __name__ == "__main__":
    unittest.main()
