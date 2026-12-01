using NUnit.Framework;

namespace ShutterShift.Tests
{
    public class FocusModelTests
    {
        [Test]
        public void NewSolutionStartsNearSixtyPercent()
        {
            for (int seed = 1; seed <= 50; seed++)
            {
                var m = new FocusModel(100, 0.3f, seed);
                m.NewSolution(60);
                Assert.That(m.Accuracy, Is.InRange(50, 70), $"seed {seed}");
                Assert.That(m.Target[0], Is.InRange(0, 100));
            }
        }

        [Test]
        public void ReturningToAPositionGivesTheSameScore()
        {
            var m = new FocusModel(100, 0.3f, 7);
            m.NewSolution(60);
            int a = m.Accuracy;
            m.Move(0, 5);
            m.Move(0, -5);
            Assert.AreEqual(a, m.Accuracy);
        }

        [Test]
        public void MoveClampsAndReportsChange()
        {
            var m = new FocusModel(100, 0.3f, 1);
            Assert.IsTrue(m.Move(0, 500));
            Assert.AreEqual(100, m.Position[0]);
            Assert.IsFalse(m.Move(0, 1));
        }

        [Test]
        public void OnTargetIsCritical()
        {
            var m = new FocusModel(100, 0.3f, 3);
            m.NewSolution(60);
            m.Move(0, m.Target[0] - m.Position[0]);
            m.Move(1, m.Target[1] - m.Position[1]);
            Assert.AreEqual(100, m.Accuracy);
            Assert.AreEqual(ShotOutcome.Critical, m.Evaluate(70, 90).Outcome);
        }
    }
}
