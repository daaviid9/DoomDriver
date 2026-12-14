namespace DoomDriver.Progression
{
    /// <summary>
    /// Identifies all run-scoped roguelike Algorithm Perks drafted on level-up.
    /// Values are serialized as ints inside RoguelikePerkDefinition assets:
    /// append new entries at the end only to preserve existing ScriptableObject assets.
    /// </summary>
    public enum RoguelikePerkType
    {
        None = 0,

        // Common
        PeripheralGps = 1,
        RainXWindshield = 2,
        NoPenaltyReroute = 3,
        HeavyFoot = 4,
        ReinforcedFrame = 5,

        // Rare
        FastForwardAlgorithm = 6,
        MonetizedBrainrot = 7,
        PostReelAdrenaline = 8,
        BumperArmor = 9,
        ThermalHotBag = 10,

        // Epic
        // 11 retired (PictureInPicture removed)
        AlgorithmOverdrive = 12,
        ConeCrusher = 13,
        TaxWriteOff = 14,
        VipExpress = 15,

        // Near-miss perks (read by NearMissPerkSource)
        AdrenalineJunkie = 16,
        ClipFarming = 17,
        Daredevil = 18,
        RazorsEdge = 19
    }
}

