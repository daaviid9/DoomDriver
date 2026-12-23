using System;

/// <summary>Pure collision damage rules.</summary>
public static class CollisionDamageRules
{
    /// <summary>
    /// Damage of a crash into traffic, growing linearly with the closing speed: minDamage up to minSpeed,
    /// maxDamage from maxSpeed.
    /// </summary>
    public static int ScaleByClosingSpeed(float closingSpeed, float minSpeed, float maxSpeed, int minDamage, int maxDamage)
    {
        if (closingSpeed <= minSpeed || maxSpeed <= minSpeed) return closingSpeed >= maxSpeed ? maxDamage : minDamage;

        float t = Math.Min(1f, (closingSpeed - minSpeed) / (maxSpeed - minSpeed));
        return (int)Math.Round(minDamage + (maxDamage - minDamage) * t);
    }
}
