using DoomDriver.Progression;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Reads the near-miss perks owned in the current run into <see cref="NearMissPerkModifiers"/>.
    /// A missing RunProgressionManager (test scenes) counts as "no perks".
    /// </summary>
    public static class NearMissPerkSource
    {
        public static NearMissPerkModifiers Read(RunProgressionManager progression)
        {
            if (progression == null) return NearMissPerkModifiers.None;

            return new NearMissPerkModifiers(
                bonusPercent: progression.GetPerkValue(RoguelikePerkType.AdrenalineJunkie),
                razorMultiplierBonus: progression.GetPerkValue(RoguelikePerkType.RazorsEdge),
                streakTimeoutPercent: progression.GetPerkValue(RoguelikePerkType.Daredevil),
                streakShields: UnityEngine.Mathf.RoundToInt(progression.GetPerkSecondaryValue(RoguelikePerkType.Daredevil)),
                xpPerNearMiss: progression.GetPerkValue(RoguelikePerkType.ClipFarming),
                razorXpMultiplier: progression.GetPerkSecondaryValue(RoguelikePerkType.ClipFarming),
                capBonusPercent: progression.GetPerkSecondaryValue(RoguelikePerkType.RazorsEdge));
        }
    }
}
