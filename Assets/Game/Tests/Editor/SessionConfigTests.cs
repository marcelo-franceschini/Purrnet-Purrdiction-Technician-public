using System;
using CapsuleGame;
using NUnit.Framework;
using Unity.Entities;
using UnityEngine;

public class SessionConfigTests
{
    [Test]
    public void BuiltEndpointStartsClient()
    {
        var config = SessionConfig.LoadFromArguments(Array.Empty<string>(), null, false, false, false, "example.com:6001");
        Assert.That(config.HasError, Is.False);
        Assert.That(config.Role, Is.EqualTo(SessionBootRole.Client));
        Assert.That(config.RemoteAddress, Is.EqualTo("example.com"));
        Assert.That(config.Port, Is.EqualTo(6001));
    }

    [TestCase("NaN")]
    [TestCase("Infinity")]
    [TestCase("-Infinity")]
    public void TimeoutRejectsNonFiniteValues(string value)
    {
        var config = SessionConfig.LoadFromArguments(new[] { "-timeout", value }, null, false, false, true);
        Assert.That(config.HasError, Is.True);
    }

    [Test]
    public void ServerRoleOverridesBuiltEndpoint()
    {
        var config = SessionConfig.LoadFromArguments(new[] { "-server" }, null, false, false, false, "example.com:6001");
        Assert.That(config.Role, Is.EqualTo(SessionBootRole.DedicatedServer));
    }

    [Test]
    public void PredictedMovementStateCanBeStoredAndRestoredInEcs()
    {
        using var world = new World("movement-state-test");
        var manager = world.EntityManager;
        var entity = manager.CreateEntity(typeof(CapsuleMotor.MoveState));
        var snapshot = new CapsuleMotor.MoveState { velocity = new Vector3(1, 2, 3), jumpConsumed = 42 };
        snapshot.combat.health = 73;
        manager.SetComponentData(entity, snapshot);
        var changed = snapshot;
        changed.jumpConsumed = 99;
        changed.combat.health = 2;
        manager.SetComponentData(entity, changed);
        manager.SetComponentData(entity, snapshot);
        var restored = manager.GetComponentData<CapsuleMotor.MoveState>(entity);
        Assert.That(restored.velocity, Is.EqualTo(snapshot.velocity));
        Assert.That(restored.jumpConsumed, Is.EqualTo(42));
        Assert.That(restored.combat.health, Is.EqualTo(73));
    }
    [Test]
    public void BotSteeringUsesExplicitTickAndActorId()
    {
        using var world = new World("bot-steering-test");
        var manager = world.EntityManager;
        var first = manager.CreateEntity(typeof(LabBotSteering));
        var second = manager.CreateEntity(typeof(LabBotSteering));
        manager.SetComponentData(first, new LabBotSteering { ActorId = 0 });
        manager.SetComponentData(second, new LabBotSteering { ActorId = 1 });
        var system = world.GetOrCreateSystemManaged<LabBotSteeringSystem>();
        system.Tick = 120;
        system.Update();
        Assert.That(manager.GetComponentData<LabBotSteering>(first).Move, Is.EqualTo(Vector2.up));
        Assert.That(manager.GetComponentData<LabBotSteering>(second).Move, Is.EqualTo(Vector2.left));
        system.Tick = 0;
        system.Update();
        Assert.That(manager.GetComponentData<LabBotSteering>(first).Move, Is.EqualTo(Vector2.right));
        Assert.That(manager.GetComponentData<LabBotSteering>(second).Move, Is.EqualTo(Vector2.up));
    }

}
