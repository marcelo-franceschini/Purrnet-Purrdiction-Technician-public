"""Combat load run: one dedicated server plus separate headless client processes.

Merges Scripts/CI/Invoke-CombatLoad.ps1 (Windows PowerShell original, including its
Measure-LoadReliability.ps1 and Analyze-InputPipeline.ps1 checks) with the Linux port that lived in
Scripts/Linux/tests/load.py. Stdlib only, Python 3.10+. Peers come from capsule.peers; machine and
process metrics come from capsule.common. Reports land in TestResults/<Target>/Load-<variant>/<runId>,
Peers' default directory, because the analysis tools match the directory name against the runId.
"""

from .cli import register, run
from .combat import combat_load
from .reliability import measure_reliability

__all__ = ["combat_load", "measure_reliability", "register", "run"]
