# V0.2.0.7 evidence index

This is a development checkpoint for the demonstrated input timing correction. It is **NOT fully production qualified**. The [validation report](../../Input-Fix-ValidationV0.2.0.7.md) explains the results and remaining work.

| Archive | Purpose | Verified entries | SHA-256 |
| --- | --- | --- | --- |
| [input-diagnosis.zip](input-diagnosis.zip) | Original diagnosis, unchanged shipping baseline, controlled reproduction and rejected/unfinished attempts | 720 | `09c8493a012b1319c8dfc19e68b6bcf30ae9e9ba5bb550f97351f932f4464c61` |
| [input-fix-validation.zip](input-fix-validation.zip) | Candidate comparisons, final regression/functional/load/console receipts, build identities and reviewed correction source | 1,884 | `3f4c9bced4cbef5690301af4558ce6018fa8d50df344931bf180f170ab38806b` |

The diagnosis identity is [archive-identity.json](archive-identity.json); the correction identity is [input-fix-identity.json](input-fix-identity.json). Each ZIP contains an evidence manifest. Creation verified every listed file's size and SHA-256 against its archive entry. The correction archive is 5,896,960 bytes; its identity covers source `cda64c8639a5da43740b853eefac79457b7ab1feab15e64fae91a1d814481136` and configuration `6aad28bc4096f5db75ca2ad74bfca00189e642740b515bd1c41510bb591e62ba`.

The correction archive includes the eight passing regression reports (1,766 assertions), final 43-case controlled timing matrix, seven functional qualification entries, ordinary assembly inspection, server-loss test, completed and incomplete matching load attempts, and the connected ParrelSync console gate. It retains the failed application-only candidate and invalid rendered fixture metadata. Invalid rendered screenshots and raw Unity batch logs are excluded. Valid rendered comparisons contain game-view evidence; input events were injected through Windows, not measured from a physical human click.

Eight- and sixteen-client recorded profiles were lossless. The short thirty-client burst accepted 7,866 of 7,876 requests. Its existing 99% runner gate passed, but ten requests never reached the sanitizer and their exact loss stage remains unresolved. Thirty-client lossless, long, mixed and impaired qualification remains open. A RAM-floor stop is incomplete, and the floor was not weakened.

Hashes establish archived contents; they do not establish a UVCS check-in. These files were assembled before publication. Use repository history and the local ignored `TestResults/InputFix/publication-receipt.json` for the actual changeset. No executable binaries, cloud deployment or production qualification is implied by these archives.

After the recorded clean connected-session gate, later Editor launches following a PC restart produced a Visual Studio integration warning. The package derives its UDP messaging port from the Editor process ID; observed ports 56394, 56302 and 56422 fall in Windows' reserved UDP ranges 56299–56398 and 56399–56498. No listener owned the first failed port. Reopening also selected reserved ports, so restart alone is not a durable correction. This affects IDE messaging, independently of the gameplay transport on UDP 5000. The warning remains a host/editor integration limitation; no Windows reservation, firewall rule, IDE preference or upstream package was changed to hide it. The local warning receipt is `TestResults/InputFix/post-restart-editor-warning.json`. The earlier clean console gate remains evidence of that recorded session, not a claim that all later cold launches are warning-free.
