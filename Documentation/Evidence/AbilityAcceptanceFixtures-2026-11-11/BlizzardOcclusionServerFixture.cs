// Temporary server-side companion for the client occlusion case. Keep the
// runtime-only wall alive on the authoritative host while the client fixture
// installs its matching local wall and sends one ordinary input gesture.
using System;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEngine;

const string wallName = "AbilityAcceptance authoritative occlusion wall";
foreach (var old in GameObject.FindObjectsByType<Transform>().Where(t => t.name == wallName).ToArray())
    UnityEngine.Object.Destroy(old.gameObject);
if (!PurrNet.NetworkManager.main || !PurrNet.NetworkManager.main.isServer)
    throw new InvalidOperationException("Run this companion only in the host Editor.");
var remote = CombatActor.Actors.Single(a => a && a.IsPlayer && !a.Identity.isOwner && a.Identity.owner.ToString() == "002");
var point = new Vector3(-14.1327477f, 0, -4.859909f);
var delta = point - (remote.transform.position + Vector3.up);
if (!AbilitySimulation.ValidPlacement(remote.transform.position, point, AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range))
    throw new InvalidOperationException("Recorded client aim point is no longer valid before occlusion.");
var wall = new GameObject(wallName);
wall.transform.position = remote.transform.position + Vector3.up + delta * .15f;
wall.transform.position = new Vector3(wall.transform.position.x, .8f, wall.transform.position.z);
wall.transform.rotation = Quaternion.LookRotation(new Vector3(delta.x, 0, delta.z), Vector3.up);
wall.AddComponent<BoxCollider>().size = new Vector3(4, 1.2f, .15f);
Physics.SyncTransforms();
return new { created = true, remote = remote.name, point = new { x = point.x, y = point.y, z = point.z },
    validAfterWall = AbilitySimulation.ValidPlacement(remote.transform.position, point, AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range) };
