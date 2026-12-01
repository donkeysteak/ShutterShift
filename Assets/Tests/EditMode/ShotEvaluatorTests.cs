using NUnit.Framework;

namespace ShutterShift.Tests
{
    public class ShotEvaluatorTests
    {
        const int Steps = 100;
        const float Tol = 0.3f;

        [Test]
        public void OnTargetScoresOne() => Assert.AreEqual(1f, ShotEvaluator.KnobScore(40, 40, Steps, Tol), 1e-5f);

        [Test]
        public void AtToleranceScoresZero() => Assert.AreEqual(0f, ShotEvaluator.KnobScore(10, 40, Steps, Tol), 1e-5f);

        [Test]
        public void ScoreIsSymmetric() =>
            Assert.AreEqual(ShotEvaluator.KnobScore(30, 40, Steps, Tol), ShotEvaluator.KnobScore(50, 40, Steps, Tol), 1e-5f);

        [Test]
        public void AccuracyFloors() => Assert.AreEqual(89, ShotEvaluator.Accuracy(0.8999f, 0.8999f));

        [TestCase(69, ShotOutcome.Miss)]
        [TestCase(70, ShotOutcome.Hit)]
        [TestCase(89, ShotOutcome.Hit)]
        [TestCase(90, ShotOutcome.Critical)]
        public void Bands(int accuracy, ShotOutcome expected) =>
            Assert.AreEqual(expected, ShotEvaluator.Classify(accuracy, 70, 90));

        [Test]
        public void CriticalBelowHitStillNeedsHit() => Assert.AreEqual(ShotOutcome.Critical, ShotEvaluator.Classify(80, 80, 60));

        [Test]
        public void SixtyPercentStartIsAMiss()
        {
            // D-020: each knob 12 steps off (0.6 score each) → 60% → MISS.
            var r = ShotEvaluator.Evaluate(52, 40, 28, 40, Steps, Tol, 70, 90);
            Assert.AreEqual(60, r.Accuracy);
            Assert.AreEqual(ShotOutcome.Miss, r.Outcome);
            Assert.AreEqual(0, r.Damage);
        }

        [Test]
        public void DamageByOutcome()
        {
            Assert.AreEqual(1, new ShotResult(75, ShotOutcome.Hit).Damage);
            Assert.AreEqual(2, new ShotResult(95, ShotOutcome.Critical).Damage);
        }
    }
}
