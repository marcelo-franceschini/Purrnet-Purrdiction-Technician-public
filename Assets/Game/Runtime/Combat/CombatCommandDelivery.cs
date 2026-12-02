namespace CapsuleGame.Combat
{
    // Local delivery cache, never authoritative state. Repeated uploads retain the
    // captured command identity, aim and original expiry; the server consumes it once.
    public sealed class CombatCommandDelivery
    {
        CombatInput _pending;
        public bool Push(in CombatCommand command)
        {
            if (_pending.count >= CombatContract.MaxCommands) return false;
            _pending.Set(_pending.count++, command);
            return true;
        }

        public void Prune(uint life, ulong tick, uint actorId = 0, ulong ownerId = 0)
        {
            int kept = 0;
            for (int i = 0; i < _pending.count; i++)
            {
                var command = _pending.Get(i);
                if (command.life != life || command.tick > tick || tick - command.tick > CombatContract.BufferTicks)
                {
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
                    InputPipelineJournal.Command(1, actorId, command, tick, 4, ownerId);
#endif
                    continue;
                }
                _pending.Set(kept++, command);
            }
            for (int i = kept; i < CombatContract.MaxCommands; i++) _pending.Set(i, default);
            _pending.count = (byte)kept;
        }

        public void CopyInto(ref CombatInput input, uint life, ulong tick, uint actorId = 0, ulong ownerId = 0)
        {
            Prune(life, tick, actorId, ownerId);
            input.count = _pending.count;
            for (int i = 0; i < CombatContract.MaxCommands; i++) input.Set(i, i < _pending.count ? _pending.Get(i) : default);
        }

        public void Reset() => _pending = default;
    }
}
