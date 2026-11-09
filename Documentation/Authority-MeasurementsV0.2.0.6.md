# V0.2.0.6 measured combat runs

Generated from retained reports. The primary table selects completed passing runs with the current full source identity; current-source failures appear separately below. Missing profiles remain NO QUALIFYING PASS until completed.

Source: a7a6ee6dca8ec9f58fe7eec65a09ff9def98438e271ed4bb30d65c866c080879
Configuration: f0dc308708561e3c99853b06d5673bc9e341ea19e686240422a04fc861b862fe

| Profile | Status | Clients | Unique actions accepted / attempted | Action p95 ms | RTT p95 ms | Server Hz | Forward p99 / max ms | Minimum free RAM MiB |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| baseline | NO QUALIFYING PASS | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| impaired | NO QUALIFYING PASS | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| burst | NO QUALIFYING PASS | n/a | n/a | n/a | n/a | n/a | n/a | n/a |
| recovery | NO QUALIFYING PASS | n/a | n/a | n/a | n/a | n/a | n/a | n/a |

Action delay is same-host generated request emission to server acceptance, including scheduling. RTT is the framework estimator sampled over time. Neither is a per-packet WAN measurement. Recovery deliberately includes unaccepted requests during outage; all are retained. CPU core percent can exceed100 when multiple threads are active; divide by12 for this machine-wide fraction.

Full per-client latency/acceptance/pose data,CPU/memory/GC/bandwidth histories,exact joined requests and maximum timings remain in the evidence archive. Thirty headless clients share one12-logical-CPU/16GiB Windows PC with the server; sampling/generator overhead is included. Memory-window growth is not a leak-freedom proof.

## Selected run identities


## Completed failed runs for the current source

| Run | Mode / duration / client FPS | Accepted / attempted | Unseen at sanitizer | Forward p99 / max ms |
| --- | --- | --- | --- | --- |
| cec190768e7646fcb00ee23965a939ff | burst / 600s / 15 | 36332 / 38541 | 2209 | 14.36 / 90.56 |
| 022c48ea32bf4f6db604f9166dbe50c4 | burst / 120s / 30 | 7193 / 10182 | 2989 | 11.31 / 44.46 |
| e1dfa2a66db94222be997f537c26bd27 | mixed / 600s / 30 | n/a / n/a | n/a | 3.51 / 85.01 |
| d7bdbdc955b1461a8e6b76154ce0c6af | mixed / 600s / 30 | n/a / n/a | n/a | 5.30 / 80.29 |
| 319e142c43d2412693ddf909fcb1ade2 | mixed / 120s / 30 | n/a / n/a | n/a | 2.54 / 87.79 |

A failed run stays failed even if one performance metric passes. Timing from memory-stopped runs covers their ramp, not a completed steady combat window. Full failure reasons remain in result.json. Missing sanitizer receipts identify the observed boundary, not the underlying packet/drop mechanism.

## Supplemental smaller-client coverage

These runs establish a separate operating point and do not replace failed or incomplete thirty-client gates. Recovery deliberately includes outage/churn.

| Run | Mode / clients / duration / impairment / recovery | Result | Accepted / attempted | Action p95 ms | Forward p99 / max ms |
| --- | --- | --- | --- | --- | --- |
| 0574dd19099d4a1f942a7bfb37246c47 | mixed / 16 / 120s / 0ms,0ms,0% / False | PASS | 647 / 647 | 48.71 | 2.38 / 45.12 |
| 2eb73d8463f64c76ab0aa508b0af1711 | mixed / 16 / 120s / 100ms,20ms,3% / False | PASS | 651 / 651 | 185.72 | 2.43 / 25.47 |
| d9430ff6ff494a97b5f5214ed8802a82 | mixed / 16 / 120s / 0ms,0ms,0% / True | PASS | 723 / 724 | 47.15 | 2.18 / 21.33 |
| c4be7b43e7ee47a6b6dad642900f86c0 | burst / 16 / 120s / 0ms,0ms,0% / False | PASS | 4204 / 4204 | 99.95 | 3.02 / 33.00 |

See [qualification](Authority-QualificationV0.2.0.6.md) for failure history,remaining limits and publication scope.
