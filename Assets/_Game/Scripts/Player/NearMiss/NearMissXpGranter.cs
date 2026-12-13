using System;
using DoomDriver.Progression;
using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Clip Farming perk: turns near-misses into run XP (RAZOR counts more), tying driving skill
    /// into the level-up loop. Only grants XP; scoring stays in NearMissTracker.
    /// </summary>
    public class NearMissXpGranter : MonoBehaviour
    {
        [Tooltip("Defaults to the NearMissTracker on this GameObject.")]
        [SerializeField] private NearMissTracker tracker;

        /// <summary>Fired with the XP amount after a near-miss granted XP (for optional HUD feedback).</summary>
        public event Action<float> OnXpGranted;

        private void Awake()
        {
            if (tracker == null) tracker = GetComponent<NearMissTracker>();
        }

        private void OnEnable()
        {
            if (tracker != null) tracker.OnNearMiss += HandleNearMiss;
        }

        private void OnDisable()
        {
            if (tracker != null) tracker.OnNearMiss -= HandleNearMiss;
        }

        private void HandleNearMiss(NearMissAward award, ObstacleType type)
        {
            RunProgressionManager progression = RunProgressionManager.Instance;
            if (progression == null) return;

            float xp = tracker.Perks.CalculateXp(award.Tier);
            if (xp <= 0f) return;

            progression.GrantXp(xp);
            OnXpGranted?.Invoke(xp);
        }
    }
}
