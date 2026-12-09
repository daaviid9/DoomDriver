using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Central ScriptableObject catalog holding all ReelDefinition assets for DoomTok.
    /// </summary>
    [CreateAssetMenu(fileName = "MainReelCatalog", menuName = "DoomDriver/Phone/Reel Catalog")]
    public class ReelCatalog : ScriptableObject
    {
        [SerializeField] private List<ReelDefinition> reels = new List<ReelDefinition>();

        public IReadOnlyList<ReelDefinition> Reels => reels;

        public void SetReels(List<ReelDefinition> newReels)
        {
            reels = newReels ?? new List<ReelDefinition>();
        }
    }
}
