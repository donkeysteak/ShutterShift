using UnityEngine;

namespace ShutterShift
{
    /// <summary>Numbers for the ending screen. Reset when the story starts.</summary>
    public static class GameStats
    {
        public static int Shots, Hits, Criticals, Misses, KnockedDown, Caught, Exorcised;
        static float startTime;

        public static void Reset()
        {
            Shots = Hits = Criticals = Misses = KnockedDown = Caught = Exorcised = 0;
            startTime = Time.time;
        }

        public static void Shot(ShotOutcome o)
        {
            Shots++;
            if (o == ShotOutcome.Critical) { Criticals++; Hits++; }
            else if (o == ShotOutcome.Hit) Hits++;
            else Misses++;
        }

        public static int Accuracy => Shots == 0 ? 0 : Mathf.RoundToInt(100f * Hits / Shots);

        public static string PlayTime
        {
            get
            {
                int s = Mathf.Max(0, Mathf.RoundToInt(Time.time - startTime));
                return $"{s / 60}:{s % 60:00}";
            }
        }

        public static string Summary() =>
            $"Spirits exorcised   {Exorcised}\n" +
            $"Photos taken   {Shots}\n" +
            $"Hits   {Hits}   ·   Critical hits   {Criticals}   ·   Misses   {Misses}\n" +
            $"Accuracy   {Accuracy}%\n" +
            $"Knocked down   {KnockedDown}   ·   Caught   {Caught}\n" +
            $"Time   {PlayTime}";
    }
}
