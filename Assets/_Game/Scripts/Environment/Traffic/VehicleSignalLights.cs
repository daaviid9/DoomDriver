using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Blinkers and brake lights of one traffic car. Blinkers are small emissive blocks on the four corners that
    /// are switched on and off (no real-time lights, no per-instance materials). Visual only: TrafficVehicle
    /// tells it what to show.
    /// </summary>
    public class VehicleSignalLights : MonoBehaviour
    {
        [SerializeField] private Renderer[] leftBlinkers;
        [SerializeField] private Renderer[] rightBlinkers;

        [Tooltip("The existing red tail lights; they brighten while braking.")]
        [SerializeField] private Light[] brakeLights;

        [SerializeField, Min(0.1f)] private float flashesPerSecond = 1.5f;
        [SerializeField, Min(0f)] private float tailLightIntensity = 15f;
        [SerializeField, Min(0f)] private float brakeLightIntensity = 45f;

        private TurnSignal signal;
        private bool isLit;
        private bool isBraking;
        private float elapsed;

        private void Awake() => ResetLights();

        public void ResetLights()
        {
            signal = TurnSignal.None;
            elapsed = 0f;
            isLit = false;
            ApplyBlinkers();
            isBraking = false;
            ApplyBrakeLights();
            enabled = false;
        }

        public void SetSignal(TurnSignal newSignal)
        {
            if (newSignal == signal) return;
            signal = newSignal;
            elapsed = 0f;
            isLit = signal != TurnSignal.None;
            ApplyBlinkers();
            // Update only runs while something blinks.
            enabled = isLit;
        }

        public void SetBraking(bool braking)
        {
            if (braking == isBraking) return;
            isBraking = braking;
            ApplyBrakeLights();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            bool lit = TurnSignalPattern.IsLit(elapsed, flashesPerSecond);
            if (lit == isLit) return;
            isLit = lit;
            ApplyBlinkers();
        }

        private void ApplyBlinkers()
        {
            SetVisible(leftBlinkers, isLit && (signal == TurnSignal.Left || signal == TurnSignal.Hazard));
            SetVisible(rightBlinkers, isLit && (signal == TurnSignal.Right || signal == TurnSignal.Hazard));
        }

        private void ApplyBrakeLights()
        {
            if (brakeLights == null) return;
            for (int i = 0; i < brakeLights.Length; i++)
            {
                if (brakeLights[i] != null) brakeLights[i].intensity = isBraking ? brakeLightIntensity : tailLightIntensity;
            }
        }

        private static void SetVisible(Renderer[] renderers, bool visible)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = visible;
            }
        }
    }
}
