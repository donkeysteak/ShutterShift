using System;
using UnityEngine;

namespace ShutterShift
{
    /// <summary>
    /// The two knobs and the hidden solution. Positions and targets are integers on a grid of <see cref="Steps"/>,
    /// so returning to a position always gives the same picture (prototype rule).
    /// Knob 0 = left = focus (blur), knob 1 = right = lens (double image).
    /// </summary>
    public class FocusModel
    {
        public int Steps { get; private set; }
        public float Tolerance { get; set; }
        public readonly int[] Position = new int[2];
        public readonly int[] Target = new int[2];
        public int SolutionId { get; private set; }

        readonly System.Random rng;

        public FocusModel(int steps, float tolerance, int seed = 0)
        {
            Steps = Mathf.Max(4, steps);
            Tolerance = tolerance;
            rng = seed == 0 ? new System.Random() : new System.Random(seed);
            Position[0] = Position[1] = Steps / 2;
            Target[0] = Target[1] = Steps / 2;
        }

        public float Score(int knob) => ShotEvaluator.KnobScore(Position[knob], Target[knob], Steps, Tolerance);
        public int Accuracy => ShotEvaluator.Accuracy(Score(0), Score(1));
        public ShotResult Evaluate(int hitAt, int criticalAt) => new ShotResult(Accuracy, ShotEvaluator.Classify(Accuracy, hitAt, criticalAt));

        /// <summary>Turn a knob. Returns true if it moved (for the tick sound).</summary>
        public bool Move(int knob, int steps)
        {
            int np = Mathf.Clamp(Position[knob] + steps, 0, Steps);
            if (np == Position[knob]) return false;
            Position[knob] = np;
            return true;
        }

        /// <summary>
        /// New picture: each knob's target is placed so the current position scores about <paramref name="startFocus"/>%
        /// (±7% jitter, random direction, kept 5% away from the ends). D-020.
        /// </summary>
        public void NewSolution(float startFocus)
        {
            int margin = Mathf.RoundToInt(Steps * 0.05f);
            for (int k = 0; k < 2; k++)
            {
                float score = Mathf.Clamp01(startFocus / 100f + (float)(rng.NextDouble() * 0.14 - 0.07));
                int dist = Mathf.Max(1, Mathf.RoundToInt((1f - score) * Tolerance * Steps));
                int dir = rng.NextDouble() < 0.5 ? -1 : 1;
                int p = Position[k];
                if (p + dir * dist < margin || p + dir * dist > Steps - margin) dir = -dir;
                Target[k] = Mathf.Clamp(p + dir * dist, 0, Steps);
            }
            SolutionId++;
        }
    }
}
