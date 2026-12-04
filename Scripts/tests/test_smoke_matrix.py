"""The modifier matrix counts in capsule.smoke must follow the Unity scenario they describe.

The matrix is skills x modifiers plus overlapping-cast cases. The upstream PowerShell gate was
changed from 33 cases and 30 pairs to 39 cases and 42 accepted casts; these tests keep the Python
constants tied to the C# source so a future change in either place fails here, not in a long run.
"""

import re
import unittest
from pathlib import Path

from capsule import smoke

REPOSITORY = Path(__file__).resolve().parents[2]
CONTRACT = REPOSITORY / "Assets/Game/Runtime/Combat/CombatContract.cs"
SCENARIO = REPOSITORY / "Assets/Game/Runtime/Combat/ModifierSmokeScenario.cs"


def captured(pattern: str, text: str) -> str:
    """Return the first group of the pattern, or fail with the pattern that no longer matches."""
    found = re.search(pattern, text)
    if found is None:
        raise AssertionError(f"The C# source no longer matches {pattern!r}")
    return found.group(1)


class ModifierMatrixTests(unittest.TestCase):
    def setUp(self):
        self.contract = CONTRACT.read_text(encoding="utf-8")
        self.scenario = SCENARIO.read_text(encoding="utf-8")

    def test_pairs_are_skills_times_modifiers_in_the_scenario(self):
        modifiers = int(captured(r"ModifierCount\s*=\s*(\d+)", self.contract))
        skills_list = captured(r"Skills\s*=\s*\{([^}]*)\}", self.scenario)
        skills = skills_list.count("AbilityId.")
        self.assertEqual(smoke.MODIFIER_MATRIX_PAIRS, skills * modifiers)

    def test_overlap_cases_match_the_scenario_completion_rule(self):
        overlap = int(captured(r"Complete=>_stage>=PairCount\+(\d+)", self.scenario))
        self.assertEqual(smoke.MODIFIER_MATRIX_OVERLAP_CASES, overlap)

    def test_published_totals_are_39_cases_and_42_casts(self):
        self.assertEqual(smoke.MODIFIER_MATRIX_CASES, 39)
        self.assertEqual(smoke.MODIFIER_MATRIX_CASTS, 42)


if __name__ == "__main__":
    unittest.main()
