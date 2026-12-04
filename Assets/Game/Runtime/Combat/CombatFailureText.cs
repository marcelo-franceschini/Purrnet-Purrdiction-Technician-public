namespace CapsuleGame.Combat
{
    /// <summary>Player-facing explanation of why an ability input was refused.</summary>
    public static class CombatFailureText
    {
        public static string Describe(CombatFailure failure)
        {
            switch (failure)
            {
                case CombatFailure.Cooldown: return "That ability is cooling down.";
                case CombatFailure.Resource: return "Not enough mana.";
                case CombatFailure.Placement: return "Choose a clear surface within range.";
                case CombatFailure.Aim: return "Aim at the training floor or a surface.";
                case CombatFailure.Busy: return "Finish the current action or recovery.";
                case CombatFailure.Stunned: return "Actions unavailable while stunned.";
                case CombatFailure.NotEquipped: return "Select that weapon first.";
                case CombatFailure.Expired: return "That input expired; press again.";
                case CombatFailure.Silenced: return "Silenced: spells are unavailable.";
                case CombatFailure.HistoryUnavailable: return "Hit history unavailable for that shot.";
                case CombatFailure.Capacity: return "Too many active attacks; try again shortly.";
                case CombatFailure.Cancelled: return "Action cancelled.";
                default: return "Action unavailable; press again.";
            }
        }
    }
}
