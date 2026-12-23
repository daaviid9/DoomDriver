using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Designer-tunable moving traffic settings.
    /// Asset lives in Assets/_Game/Data/Gameplay/TrafficConfig.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "TrafficConfig", menuName = "DoomDriver/Gameplay/Traffic Config")]
    public class TrafficConfig : ScriptableObject
    {
        [SerializeField] private TrafficSettings settings = new TrafficSettings();

        public TrafficSettings Settings => settings;
    }
}
