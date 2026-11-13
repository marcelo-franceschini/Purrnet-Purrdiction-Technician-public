// Authoritative world half for the client Grenade-cover acceptance case.
using System;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEngine;

const string wallName = "AbilityAcceptance grenade blast cover";
if (!PurrNet.NetworkManager.main || !PurrNet.NetworkManager.main.isServer)
    throw new InvalidOperationException("Run this companion only in the host Editor.");
foreach (var old in GameObject.FindObjectsByType<Transform>().Where(t => t.name == wallName).ToArray())
    UnityEngine.Object.Destroy(old.gameObject);
var owner = CombatActor.Actors.Single(a => a && a.IsPlayer && !a.Identity.isOwner && a.Identity.owner.ToString() == "002");
var target = GameObject.Find("Near Target B");
if (!target) throw new InvalidOperationException("Client target B missing on authoritative host.");
var direction = target.transform.position - owner.transform.position; direction.y = 0; direction.Normalize();
var aim = target.transform.position - direction * 1.6f; aim.y = 0;
if (!AbilitySimulation.ValidPlacement(owner.transform.position, aim, AbilityDefinitions.Get(AbilityDefinitionId.Grenade).spec.range))
    throw new InvalidOperationException("Grenade landing point is not valid before cover.");
var wall = new GameObject(wallName);
wall.transform.position = target.transform.position - direction * .8f; wall.transform.position = new Vector3(wall.transform.position.x, 1, wall.transform.position.z);
wall.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
wall.AddComponent<BoxCollider>().size = new Vector3(4, 2, .15f);
Physics.SyncTransforms();
return new { created = true, owner = owner.name, target = target.name,
    validAimAfterCover = AbilitySimulation.ValidPlacement(owner.transform.position, aim, AbilityDefinitions.Get(AbilityDefinitionId.Grenade).spec.range),
    targetBehindCover = !CombatQueries.Visible(aim, target.GetComponent<CombatActor>(), out var failure) && failure == CombatFailure.None };
