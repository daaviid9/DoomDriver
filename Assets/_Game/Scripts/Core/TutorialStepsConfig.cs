using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Core
{
    public enum TutorialStep
    {
        None,
        StartShiftBriefing,
        CourierAppOrders,
        DrivingControls,
        DrivingFomo,
        OngoingShiftProgress,
        BonusOvertime,
        EndShiftSummary
    }

    [Serializable]
    public struct TutorialPrompt
    {
        public TutorialStep Step;
        public string Title;
        [TextArea(3, 6)]
        public string Message;
        public bool IsDrivingStep;
    }

    /// <summary>
    /// ScriptableObject holding configurable onboarding tutorial prompts and titles.
    /// Allows designers to edit tutorial copy in the Unity Inspector without modifying code.
    /// </summary>
    [CreateAssetMenu(fileName = "TutorialStepsConfig", menuName = "DoomDriver/Tutorial Steps Config")]
    public class TutorialStepsConfig : ScriptableObject
    {
        [SerializeField] private List<TutorialPrompt> steps = new List<TutorialPrompt>();

        public bool TryGetPrompt(TutorialStep step, out TutorialPrompt prompt)
        {
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i].Step == step)
                {
                    prompt = steps[i];
                    return true;
                }
            }

            prompt = default;
            return false;
        }
    }
}

