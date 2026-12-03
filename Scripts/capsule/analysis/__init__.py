"""Input timing, input pipeline and load reliability analysis.

Port of Scripts/CI/Analyze-InputTiming.ps1, Analyze-InputPipeline.ps1 and
Measure-LoadReliability.ps1. Each analysis writes the same evidence files as its
PowerShell original and returns the same data as a JSON-compatible dict.

PowerShell behaviour that decides validation outcomes is reproduced on purpose:
  - -eq, -ne, -match and -in compare strings case-insensitively, and the evidence
    value on the left sets the comparison type ("0" -ne 0 is False, "0.0" -ne 0 is True);
  - [string] turns 5.0 into "5" and 1E15 into "1E+15"; [long] and [int] round half to
    even and map "" to 0; unsigned parsing follows [uint64]::TryParse;
  - elapsed times are System.Decimal arithmetic (about 29 significant digits);
  - Get-ChildItem -Recurse skips hidden items; Import-Csv trims column names, skips blank
    lines, leaves missing trailing fields null (reported as missing) and ignores surplus values.
Deliberate departures: NaN and infinite numbers in evidence are rejected while parsing
(PowerShell 7 accepts the NaN token and reads 1e400 as Infinity); new CSV files use an
invariant '.' decimal separator; the reliability --profile value is matched
case-insensitively and echoed as typed, as the PowerShell script does.
"""

from .cli import register, run
from .pipeline import analyze_input_pipeline
from .reliability import measure_load_reliability
from .timing import analyze_input_timing

__all__ = ["analyze_input_pipeline", "analyze_input_timing", "measure_load_reliability", "register", "run"]
