"""Constants of the input analysis: output file names, profiles, evidence field lists and scopes."""

from __future__ import annotations

TIMING_OUTPUT = "pipeline-analysis.json"
TIMING_TRIALS = "pipeline-trials.csv"
PIPELINE_OUTPUT = "input-pipeline-analysis.json"
RELIABILITY_OUTPUT = "action-reliability.json"
LATENCY_CSV = "action-latency.csv"
UNACCEPTED_CSV = "unaccepted-requests.csv"
PROFILES = ("Qualification", "Diagnostic")

REQUEST_FIELDS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter")
INGRESS_FIELDS = ("actor", "life", "sequence", "trigger", "ability", "modifier", "requestTick", "simulationTick", "counter")
ACCEPTANCE_FIELDS = ("actor", "life", "sequence", "activation", "requestTick", "serverTick", "ability", "modifier", "acceptedCounter")
PIPELINE_HEADER = ("event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,"
                   "firstTick,tickCount,counter,ability,modifier,trigger,validAim,aimX,aimY,aimZ")
TRIAL_FIELDS = ("trial", "requestedStallMs", "actualPauseMs", "actor", "life", "sequence", "originalTick",
                "sanitizerReceipts", "accepted", "freshAvailabilityToCaptureMs", "captureToAcceptanceMs")
LATENCY_FIELDS = ("role", "actor", "life", "sequence", "ability", "modifier", "requestTick", "acceptedTick",
                  "schedulingTicks", "localEmissionToServerAcceptanceMs", "requestSource")
UNACCEPTED_FIELDS = ("actor", "life", "sequence", "tick", "ability", "modifier", "emittedCounter",
                     "observedAtServerSanitizer", "observedTrigger", "observedTick", "observedOriginalTick")

TIMING_METHOD = ("Exact emission/sanitizer/acceptance identity, payload, lifetime and monotonic chronology checks; "
                 "missing requests remain in cohort.")
PIPELINE_SCOPE = ("Complete emitted Press cohort retained. An observed old/pruned copy does not establish the fate of "
                  "every resend. Repeated window headers are not physical packet identities; unlocalized losses without "
                  "physical network observation are recorded as etapa desconhecida.")
RTT_DISTINCTION = ("localEmissionToServerAcceptanceMs measures generator-to-authoritative acceptance, separate from "
                   "Transport RTT (ping) and visible UI prediction.")
RELIABILITY_SCOPE = ("Same-host monotonic counters validated against parent-process bounds during collection; generator "
                     "emission to server acceptance, including scheduling. Raw sanitizer receipts distinguish owned "
                     "inputs observed there from requests not observed there; absence is not proof of network packet "
                     "loss. This is not hardware-input latency, client-visible acknowledgment delay, arbitrary-WAN "
                     "one-way delay or a packet delivery ratio.")
