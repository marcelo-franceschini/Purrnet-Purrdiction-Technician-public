# V0.2.0.6 executed hostile-client cases

Source: a7a6ee6dca8ec9f58fe7eec65a09ff9def98438e271ed4bb30d65c866c080879. Run: 72790cb605164eedb7199d1b759db000. Dedicated server, one innocent client and one attacking client. All 30 cases passed. Separate same-PC non-loopback admission was denied LocalOnly without a pawn.

| Case | Server accepted casts | Rejections added | Attacker movement m | Outcome |
| --- | --- | --- | --- | --- |
| nan-movement | 0 | 0 | 0.000 | PASS |
| extreme-movement | 0 | 0 | 0.108 | PASS |
| malformed-trigger | 0 | 1 | 0.000 | PASS |
| replay-flood | 0 | 1 | 0.000 | PASS |
| oversized-batch | 0 | 0 | 0.000 | PASS |
| nan-aim | 0 | 1 | 0.000 | PASS |
| infinite-aim | 0 | 1 | 0.000 | PASS |
| coordinate-aim | 0 | 1 | 0.000 | PASS |
| wrong-life | 0 | 1 | 0.000 | PASS |
| expired-command | 0 | 1 | 0.000 | PASS |
| future-command | 0 | 1 | 0.000 | PASS |
| sequence-jump | 0 | 1 | 0.000 | PASS |
| retired-shield | 0 | 1 | 0.000 | PASS |
| not-equipped | 0 | 1 | 0.000 | PASS |
| wrong-owner | 0 | 0 | 0.000 | PASS |
| unknown-entity | 0 | 0 | 0.000 | PASS |
| outer-window | 0 | 0 | 0.000 | PASS |
| outer-overflow | 0 | 0 | 0.000 | PASS |
| counter-burst | 0 | 0 | 0.000 | PASS |
| local-state | 0 | 0 | 0.000 | PASS |
| local-delete-other | 0 | 0 | 0.000 | PASS |
| local-projectile | 0 | 0 | 0.000 | PASS |
| forged-server-frame | 0 | 0 | 0.000 | PASS |
| claimed-modifier | 1 | 0 | 0.000 | PASS |
| cooldown-burst | 3 | 12 | 0.000 | PASS |
| repeated-command | 1 | 25 | 0.000 | PASS |
| duplicate-roster | 1 | 0 | 0.000 | PASS |
| four-presses | 1 | 0 | 0.000 | PASS |
| legal-control | 1 | 0 | 0.000 | PASS |
| outer-future | 0 | 0 | 0.000 | PASS |

Each assertion also checked innocent-player pose/jump/dash/topology, server resources and frozen modifier, bounded query instances, absence of duplicate hits, and exact permitted damage. Positive controls deliberately accept legal casts. A claimed press modifier is ignored in favor of the server selection; the 32-input-tick cooldown burst admits three legal casts at server cooldown deadlines, including its final still-live buffered intent; duplicate requests admit one. The independent acceptance ledger accounts for all eight legal activations with at least 18 ticks between Bolt cooldown commits and original command age at most six ticks.

Zero gameplay rejections for malformed transport windows or wrong ownership can mean the framework discarded the request before gameplay accounting. Raw ingress counters, wire metadata, before/after server state, client reconciliation and exact declared denial logs are retained. This finite matrix does not certify arbitrary UDP parsers or public-service authorization.

See [qualification](Authority-QualificationV0.2.0.6.md) for retained failed attempts and test corrections.
