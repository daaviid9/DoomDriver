namespace DoomDriver.Progression
{
    /// <summary>
    /// Pure C# contract for rarity tiers so RunProgressionState stays decoupled from ScriptableObject.
    /// </summary>
    public interface IPerkRarityData
    {
        string RarityId { get; }
        string DisplayName { get; }
        float DropWeight { get; }
    }

    /// <summary>
    /// Pure C# contract for roguelike perk definitions so drafting and stat queries are unit-testable without Unity assets.
    /// </summary>
    public interface IRoguelikePerkData
    {
        string Id { get; }
        RoguelikePerkType PerkType { get; }
        string Title { get; }
        IPerkRarityData Rarity { get; }
        int MaxLevel { get; }
        float GetValueForLevel(int level);
        float GetSecondaryValueForLevel(int level);
    }
}

