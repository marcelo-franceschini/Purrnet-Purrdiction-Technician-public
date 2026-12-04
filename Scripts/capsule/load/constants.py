"""Constants of the combat load run: run modes, profiles, budgets, report fields and CSV columns."""

from __future__ import annotations

import re

MODES = ("mixed", "burst")
PROFILES = ("Qualification", "Diagnostic")
SKILLS = ("strike", "bolt", "ray", "ground", "channel", "charge")
DEFAULT_STAGES = (2, 8, 16)
STEADY_PHASES = ("steady", "recovery-after")
RTT_PHASES = ("steady", "recovery-after", "outage-recovery", "outage", "recovery-before")
BUDGET_FIELDS = ("minimumFreePhysicalMiB", "minimumMeanServerHz", "maximumForwardP99Ms",
                 "maximumMeanMachineCpuPercent", "maximumServerPayloadSentMiBPerSecond",
                 "maximumObserverResidentMiBAcrossPeers")
# Union of the PowerShell and Linux status classifiers.
INCOMPLETE_PATTERN = re.compile(r"memory pressure|Missing|Timeout:|Timed out|Incomplete/faulted|forced")
CONCURRENCY = ("One dedicated server and separate full headless Unity client processes on the same PC; "
               "profiles run sequentially")
RTT_ESTIMATOR = ("PurrNet TickManager RTT estimate sampled over time; not a per-packet delay or configured "
                 "loss measurement")
MEASUREMENT_NOTE = ("Application payload counters, colocated generators and sampling overhead included; "
                    "memory-window change is not a leak-freedom proof")
RTT_DISTINCTION = ("localEmissionToServerAcceptanceMs measures generator-to-authoritative acceptance, separate "
                   "from Transport RTT (ping) and visible UI prediction.")
RELIABILITY_SCOPE = ("Same-host monotonic counters validated against parent-process bounds during collection; "
                     "generator emission to server acceptance, including scheduling. Raw sanitizer receipts "
                     "distinguish owned inputs observed there from requests not observed there; absence is not "
                     "proof of network packet loss. This is not hardware-input latency, client-visible "
                     "acknowledgment delay, arbitrary-WAN one-way delay or a packet delivery ratio.")
REQUEST_FIELDS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter")
INGRESS_FIELDS = ("actor", "life", "sequence", "trigger", "ability", "modifier", "requestTick", "simulationTick",
                  "counter")
ACCEPTANCE_FIELDS = ("actor", "life", "sequence", "activation", "requestTick", "serverTick", "ability", "modifier",
                     "acceptedCounter")
LATENCY_COLUMNS = ("role", "actor", "life", "sequence", "ability", "modifier", "requestTick", "acceptedTick",
                   "schedulingTicks", "localEmissionToServerAcceptanceMs", "requestSource")
UNACCEPTED_COLUMNS = ("key", "role", "actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter",
                      "observedAtServerSanitizer", "observedTrigger", "observedTick", "observedOriginalTick")
# Same columns as the PowerShell timeseries.csv header, plus maxAckLagTicks from the Linux port.
CSV_COLUMNS = ("sample", "phase", "elapsedSeconds", "role", "owner", "utc", "simulationTick", "verifiedTick",
               "ticksPerSecond", "rttEstimateMs", "inputSends", "inputBytes", "inputTicks", "rollbackBatches",
               "starvationJumps", "minLeadSnaps", "leadPauses", "cpuCorePercent", "cpuMachinePercent",
               "privateMiB", "workingMiB", "managedMiB", "nativeMiB", "freePhysicalMiB", "gc0", "gc1", "gc2",
               "attempted", "accepted", "rejected", "hits", "damage", "players", "bolts", "areas", "queryWork",
               "duplicateHits", "overflows", "payloadSent", "payloadReceived", "clockCounter", "clockFrequency",
               "machineCpuPercent", "maxAckLagTicks")

_STAMP = re.compile(r"^(.*?T\d{2}:\d{2}:\d{2})(\.\d+)?(.*)$")
