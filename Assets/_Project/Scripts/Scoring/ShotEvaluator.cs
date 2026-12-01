using UnityEngine;

namespace ShutterShift
{
    public enum ShotOutcome
    {
        Miss,
        Hit,
        Critical
    }

    public readonly struct ShotResult
    {
        public readonly int Accuracy;      // whole percent, 0–100
        public readonly ShotOutcome Outcome;

        public ShotResult(int accuracy, ShotOutcome outcome)
        {
            Accuracy = accuracy;
            Outcome = outcome;
        }

        public bool IsGood => Outcome != ShotOutcome.Miss;
        public int Damage => Outcome == ShotOutcome.Critical ? 2 : Outcome == ShotOutcome.Hit ? 1 : 0;   // D-016

        public override string ToString() => $"{Accuracy}% {Outcome}";
    }

    /// <summary>
    /// Pure scoring rules: D-007 bands, D-010 mean formula, D-020 tolerance on a step grid.
    /// No MonoBehaviour and no scene, so it is unit tested in EditMode.
    /// </summary>
    public static class ShotEvaluator
    {
        /// <summary>0–1 score for one knob: 1 on target, 0 at or beyond tolerance × steps away.</summary>
        public static float KnobScore(int position, int target, int steps, float tolerance)
        {
            if (steps <= 0 || tolerance <= 0f) return position == target ? 1f : 0f;
            float error = Mathf.Abs(position - target) / (float)steps;
            return Mathf.Clamp01(1f - error / tolerance);
        }

        /// <summary>Whole-percent accuracy from both knob scores (mean, floored: 89.99 → 89).</summary>
        /// <summary>Same score for an in-between (animated) knob position: drives the smooth focus look, never the shot.</summary>
        public static float KnobScore(float position, int target, int steps, float tolerance)
        {
            if (steps <= 0 || tolerance <= 0f) return Mathf.Approximately(position, target) ? 1f : 0f;
            float error = Mathf.Abs(position - target) / steps;
            return Mathf.Clamp01(1f - error / tolerance);
        }

        public static int Accuracy(float scoreA, float scoreB)
        {
            return Mathf.FloorToInt((scoreA + scoreB) * 0.5f * 100f + 1e-4f);
        }

        public static ShotOutcome Classify(int accuracy, int hitAt, int criticalAt)
        {
            if (accuracy >= Mathf.Max(criticalAt, hitAt)) return ShotOutcome.Critical;
            if (accuracy >= hitAt) return ShotOutcome.Hit;
            return ShotOutcome.Miss;
        }

        public static ShotResult Evaluate(int posA, int targetA, int posB, int targetB, int steps, float tolerance, int hitAt, int criticalAt)
        {
            int accuracy = Accuracy(KnobScore(posA, targetA, steps, tolerance), KnobScore(posB, targetB, steps, tolerance));
            return new ShotResult(accuracy, Classify(accuracy, hitAt, criticalAt));
        }
    }
}
