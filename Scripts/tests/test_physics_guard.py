import tempfile
import unittest
from pathlib import Path

from capsule import repo_checks

REPOSITORY = Path(__file__).resolve().parents[2]


def problems_for(files: dict[str, str]) -> list[str]:
    with tempfile.TemporaryDirectory() as scratch:
        root = Path(scratch)
        for rel, text in files.items():
            path = root / rel
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")
        problems: list[str] = []
        repo_checks._check_runtime_physics_nonalloc(root, problems)
        return problems


RUNTIME = "Assets/Game/Runtime/Probe.cs"


class RuntimePhysicsGuardTests(unittest.TestCase):
    def test_allocating_overload_in_runtime_is_reported_with_its_line(self):
        problems = problems_for({RUNTIME: "class A\n{\n    void F()\n    {\n        var hits = Physics.OverlapSphere(p, r);\n    }\n}\n"})
        self.assertEqual(len(problems), 1)
        self.assertTrue(problems[0].startswith(f"{RUNTIME}:5: Physics.OverlapSphere allocates"), problems[0])

    def test_every_allocating_name_is_reported(self):
        names = ["OverlapSphere", "OverlapCapsule", "OverlapBox", "RaycastAll", "SphereCastAll", "CapsuleCastAll", "BoxCastAll"]
        text = "\n".join(f"var h = Physics.{name}(a, b);" for name in names) + "\n"
        problems = problems_for({RUNTIME: text})
        self.assertEqual(len(problems), len(names), problems)

    def test_nonalloc_and_out_parameter_overloads_pass(self):
        text = ("int n = Physics.OverlapSphereNonAlloc(p, r, buffer, mask);\n"
                "int m = Physics.RaycastNonAlloc(origin, d, hits, length, mask);\n"
                "bool hit = Physics.SphereCast(origin, radius, d, out var contact, length, mask);\n"
                "bool any = Physics.Raycast(ray, out var surface, 200, mask);\n")
        self.assertEqual(problems_for({RUNTIME: text}), [])

    def test_a_commented_out_call_is_ignored(self):
        self.assertEqual(problems_for({RUNTIME: "// var hits = Physics.RaycastAll(a, b);\n"}), [])

    def test_editor_and_test_folders_are_not_scanned(self):
        text = "var hits = Physics.RaycastAll(a, b);\n"
        self.assertEqual(problems_for({"Assets/Game/Editor/Probe.cs": text, "Assets/Game/Tests/Probe.cs": text}), [])

    def test_the_repository_runtime_has_no_allocating_physics_call(self):
        problems: list[str] = []
        repo_checks._check_runtime_physics_nonalloc(REPOSITORY, problems)
        self.assertEqual(problems, [])


if __name__ == "__main__":
    unittest.main()
