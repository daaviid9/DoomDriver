using UnityEngine;

public enum ObstacleType { Car, Barricade, Edge }

public class ObstacleData : MonoBehaviour
{
    public ObstacleType obstacleType;
    
    // Basic damage (if not overridden by player script)
    public int damageAmount = 100;

    [Header("Perk Interaction")]
    [Tooltip("When true, this obstacle resists the Cone Crusher perk even if it is not a Car.")]
    [SerializeField] private bool preventConeCrusher = false;

    public bool IsCrushableNonTraffic => obstacleType != ObstacleType.Car && !preventConeCrusher;

    [Header("Audio")]
    public AudioClip engineLoop;
    [Range(0f, 1f)]
    public float engineVolume = 0.1f;
}
