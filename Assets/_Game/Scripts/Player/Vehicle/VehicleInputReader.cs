using System;
using UnityEngine;

namespace DoomDriver.Player
{
    /// <summary>
    /// Reads player vehicle input (steering, high beams) via Unity's New Input System (InputSystem_Actions).
    /// Adheres to SoC: owns input lifecycle and exposes MoveInput, OnMovePerformed and OnHighBeamsPressed.
    /// </summary>
    public class VehicleInputReader : MonoBehaviour
    {
        private InputSystem_Actions controls;
        private Vector2 moveInput = Vector2.zero;

        public Vector2 MoveInput => moveInput;
        public event Action<Vector2> OnMovePerformed;
        public event Action OnHighBeamsPressed;

        private void Awake()
        {
            controls = new InputSystem_Actions();

            controls.Player.Move.performed += ctx =>
            {
                moveInput = ctx.ReadValue<Vector2>();
                OnMovePerformed?.Invoke(moveInput);
            };

            controls.Player.Move.canceled += _ =>
            {
                moveInput = Vector2.zero;
            };

            controls.Player.HighBeams.performed += _ => OnHighBeamsPressed?.Invoke();
        }

        private void OnEnable()
        {
            controls?.Enable();
        }

        private void OnDisable()
        {
            controls?.Disable();
        }

        public void ResetInput()
        {
            moveInput = Vector2.zero;
        }
    }
}

