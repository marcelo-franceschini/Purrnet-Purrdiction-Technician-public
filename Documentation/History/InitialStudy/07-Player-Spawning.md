# Automatic player spawning and lifecycle

## Documented distinctions

Ordinary PurrNet objects can network-spawn through Instantiate under their network rules. Predicted prefabs instead use the predicted hierarchy and its registry; creation remains server-authoritative. Do not apply the ordinary Instantiate recipe to our predicted player. [Ordinary spawning](https://purrnet.dev/docs/systems-and-modules/network-identity/spawning-and-despawning), [Predicted Hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy)

The community controller guide identifies PredictedPlayerSpawner with an assigned player prefab. The page does not fully specify its reconnect, duplicate prevention, or spawn-point policy; inspect those behaviors in the selected package before relying on them. [Community guide](https://purrnet.dev/docs/community-guides/character-controller-client-side-prediction)

For a custom ordinary-network lifecycle coordinator, onPlayerLoadedScene is the documented readiness event. A host receives server/client event copies, so filter asServer. Subscribe/unsubscribe at the appropriate spawn lifecycle. [Connection & Player Events](https://purrnet.dev/docs/systems-and-modules/network-manager/connection-and-player-events)

## Proposed baseline

Assign the one controller prefab to PredictedPlayerSpawner and register it in PredictedPrefabs. Use the built-in spawner as the only spawn owner if it meets the following acceptance contract. Do not add an ordinary PlayerSpawner in parallel.

1. Admit/authenticate the player and wait for gameplay scene readiness.
2. Server chooses a valid unobstructed spawn with capsule clearance and ground support.
3. Create exactly one player root in the predicted hierarchy, passing the player's PlayerID as owner.
4. Initialize pose, velocities, contact mode, facing, dash timer, and jump forgiveness consistently.
5. Owner input activates for that pawn; each client's camera binds only to its local pawn.
6. Other clients and late joiners receive the current authoritative pawn state.
7. Disconnect/scene teardown deletes or deliberately retains the pawn according to the selected reconnect policy.

If the built-in spawner does not satisfy this contract, replace it with one server coordinator; do not stack both. A custom spawn call can use the documented shape:

```text
predictionManager.hierarchy.Create(playerPrefab, position, rotation, playerId)
```

This is API orientation, not a complete compilable coordinator. Validate success/null results, scene association, ownership, and lifetime. A client-only Create outside authoritative simulation will be undone by verification. [Predicted Hierarchy](https://purrnet.dev/docs/client-side-prediction/predicted-hierarchy)

## Proposed lifecycle policies

Maintain a server membership mapping per player and gameplay world, with one active pawn root per entry. Repeated ready notifications must not create duplicates. Clear stale mappings on deletion and world teardown. Do not use client-supplied spawn coordinates or trust a client-supplied PlayerID.

Initially choose despawn on disconnect and fresh safe spawn on reconnect. Persistent same-pawn reconnection is a future policy, not implied by cookie identity. Validate host local player, dedicated server without a local camera, scene reload, and clients joining at different times.

If all spawn points are blocked, defer/retry within a bounded server policy or report failure; never spawn overlapping capsules simply to satisfy a join callback. Multiple simultaneous joins need reservation or collision rechecks.

## Version-sensitive ordinary network components on predicted prefabs

For PurrDiction 1.4+, ordinary NetworkIdentity-derived components inside predicted prefabs mirror automatically after authoritative topology verification. The old PredictedIdentitySpawner is obsolete; earlier versions use it. Predicted lifetime/ownership/visibility are the source of truth for the mirror; ordinary despawn-on-owner-disconnect rules do not tear it down. [Network Identities in Predicted Prefabs](https://purrnet.dev/docs/client-side-prediction/built-in-components/predicted-identity-spawner)

PredictedIdentitySpawner is not PredictedPlayerSpawner. Removing the obsolete bridge does not remove the need to create player pawns. Pure movement does not require an extra ordinary metadata/RPC component; add one only for a concrete need.
