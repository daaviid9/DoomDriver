namespace DoomDriver.Progression
{
    /// <summary>
    /// Strategy contract for reactive or stateful roguelike perk effects coordinated by RunPerkEffectCoordinator.
    /// Keeps RunProgressionManager free of gameplay system dependencies and giant switch blocks.
    /// </summary>
    public interface IRunPerkEffect
    {
        RoguelikePerkType PerkType { get; }
        void OnPerkLevelChanged(int newLevel, float primaryValue, float secondaryValue);
        void OnReset();
    }

    /// <summary>
    /// Optional extension for perk effects that update a timer during active deliveries (e.g. Post-Reel Adrenaline).
    /// </summary>
    public interface ITickablePerkEffect : IRunPerkEffect
    {
        bool NeedsTick { get; }
        void Tick(float deltaTime);
    }

    /// <summary>
    /// Optional extension for perk effects with per-delivery lifecycle state.
    /// </summary>
    public interface IDeliveryLifecyclePerkEffect : IRunPerkEffect
    {
        void OnDeliveryStarted();
        void OnDeliveryEnded();
    }
}

