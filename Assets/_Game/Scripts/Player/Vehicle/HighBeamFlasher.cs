using System;
using UnityEngine;

namespace DoomDriver.Player
{
    /// <summary>
    /// Flashes the player's headlights when the high-beam button is pressed and announces it. How traffic reacts is
    /// decided by TrafficSimulation.
    /// </summary>
    public class HighBeamFlasher : MonoBehaviour
    {
        [SerializeField] private VehicleInputReader input;
        [SerializeField] private Light[] headlights;

        [SerializeField, Min(1f)] private float intensityMultiplier = 5f;
        [SerializeField, Min(1)] private int pulses = 2;
        [Tooltip("Length of one pulse and of the pause after it.")]
        [SerializeField, Min(0.02f)] private float pulseSeconds = 0.12f;
        [SerializeField, Min(0f)] private float cooldownSeconds = 1f;

        private float[] normalIntensities;
        private float sinceFlash = float.PositiveInfinity;
        private bool isBright;

        public event Action OnFlashed;

        private void Awake()
        {
            if (input == null) input = GetComponent<VehicleInputReader>();
            if (headlights == null) headlights = Array.Empty<Light>();

            normalIntensities = new float[headlights.Length];
            for (int i = 0; i < headlights.Length; i++)
            {
                if (headlights[i] != null) normalIntensities[i] = headlights[i].intensity;
            }
        }

        private void OnEnable()
        {
            if (input != null) input.OnHighBeamsPressed += HandlePressed;
        }

        private void OnDisable()
        {
            if (input != null) input.OnHighBeamsPressed -= HandlePressed;
            sinceFlash = float.PositiveInfinity;
            SetBright(false);
        }

        private void Update()
        {
            sinceFlash += Time.deltaTime;
            int phase = sinceFlash < pulses * 2 * pulseSeconds ? (int)(sinceFlash / pulseSeconds) : 1;
            SetBright(phase % 2 == 0);
        }

        private void HandlePressed()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.DeliveryActive) return;
            if (PauseController.Instance != null && PauseController.Instance.IsPaused) return;
            if (sinceFlash < cooldownSeconds) return;

            sinceFlash = 0f;
            OnFlashed?.Invoke();
        }

        private void SetBright(bool bright)
        {
            if (isBright == bright) return;
            isBright = bright;
            for (int i = 0; i < headlights.Length; i++)
            {
                if (headlights[i] != null) headlights[i].intensity = normalIntensities[i] * (bright ? intensityMultiplier : 1f);
            }
        }
    }
}
