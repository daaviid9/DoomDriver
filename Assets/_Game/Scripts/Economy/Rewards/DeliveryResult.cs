using System;

/// <summary>Immutable, cent-rounded accounting input/output. Backend supplies final line amounts.</summary>
public sealed class DeliveryResult
{
    public decimal BaseFee { get; }
    public decimal TimeTip { get; }
    public decimal DamagePenalty { get; }
    public decimal MissedTurnPenalty { get; }
    public decimal NearMissBonus { get; }
    // Provisional policy: successful deliveries never create wallet debt.
    public decimal NetEarnings => Math.Max(0m, BaseFee + TimeTip + NearMissBonus - DamagePenalty - MissedTurnPenalty);
    public bool IsPlaceholder { get; }
    public float ElapsedSeconds { get; }
    public int DamageHp { get; }
    public int NearMissCount { get; }

    public DeliveryResult(decimal baseFee, decimal timeTip, decimal damagePenalty,
        decimal missedTurnPenalty, bool isPlaceholder = false, float elapsedSeconds = 0, int damageHp = 0,
        decimal nearMissBonus = 0m, int nearMissCount = 0)
    {
        if (nearMissCount < 0) throw new ArgumentOutOfRangeException(nameof(nearMissCount));

        BaseFee = Money(baseFee);
        TimeTip = Money(timeTip);
        DamagePenalty = Money(damagePenalty);
        MissedTurnPenalty = Money(missedTurnPenalty);
        IsPlaceholder = isPlaceholder;
        ElapsedSeconds = elapsedSeconds;
        DamageHp = damageHp;
        NearMissBonus = Money(nearMissBonus);
        NearMissCount = nearMissCount;
    }

    /// <summary>Copy with a different missed-turn penalty; every other line is preserved.</summary>
    public DeliveryResult WithMissedTurnPenalty(decimal missedTurnPenalty)
    {
        return new DeliveryResult(BaseFee, TimeTip, DamagePenalty, missedTurnPenalty, IsPlaceholder,
            ElapsedSeconds, DamageHp, NearMissBonus, NearMissCount);
    }

    private static decimal Money(decimal value)
    {
        if (value < 0m || value > 1000000m) throw new ArgumentOutOfRangeException(nameof(value));
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
