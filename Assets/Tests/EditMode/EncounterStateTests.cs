using NUnit.Framework;
using UnityEngine;

namespace ShutterShift.Tests
{
    public class EncounterStateTests
    {
        EncounterConfig cfg;

        [SetUp]
        public void SetUp()
        {
            cfg = ScriptableObject.CreateInstance<EncounterConfig>();
            cfg.advanceOnShot = false;   // the D-015 photo rules; the D-027 tests turn it on
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(cfg);

        static void Run(EncounterState s, float seconds, float dt = 0.02f)
        {
            for (float t = 0; t < seconds - 1e-4f; t += dt) s.Tick(dt);
        }

        static ShotResult Good => new ShotResult(80, ShotOutcome.Hit);
        static ShotResult Crit => new ShotResult(95, ShotOutcome.Critical);
        static ShotResult Bad => new ShotResult(40, ShotOutcome.Miss);

        [Test]
        public void RaisingFreezesForTheWindow()
        {
            var s = new EncounterState(cfg);
            s.Raise();
            Assert.IsTrue(s.Frozen);
            Assert.AreEqual(FreezeKind.Raise, s.FreezeKind);
            float p = s.Progress;
            Run(s, 5f);
            Assert.AreEqual(p, s.Progress, 1e-4f, "frozen: no approach");
        }

        [Test]
        public void WindowRunsOutThenAttackKnocksCameraDown()
        {
            var s = new EncounterState(cfg);
            bool attacked = false;
            s.Attacked += _ => attacked = true;
            s.Raise();
            Run(s, cfg.freezeWindow - 0.5f);
            Assert.IsTrue(s.Trembling);
            Run(s, 0.6f);
            Assert.IsTrue(attacked);
            Assert.IsFalse(s.Raised);
            Assert.IsTrue(s.InCooldown);
            Assert.AreEqual(cfg.freezeWindow, s.HoldLeft, 1e-4f, "attack refills the window");
        }

        [Test]
        public void AttackLunges()
        {
            cfg.stepApproach = false;   // the lunge shows as progress only when she creeps
            var s = new EncounterState(cfg);
            s.Raise();
            float before = s.Progress;
            Run(s, cfg.freezeWindow + 0.05f);
            float lungeProgress = cfg.lunge / cfg.StageDuration(0) / cfg.stages;
            Assert.AreEqual(before + lungeProgress, s.Progress, 0.01f);
        }

        [Test]
        public void MissStartsCooldownAndShesWalking()
        {
            cfg.stepApproach = false;   // creeping mode: she visibly walks during the cooldown
            var s = new EncounterState(cfg);
            s.Raise();
            Run(s, 1f);
            s.Shoot(Bad);
            Assert.IsTrue(s.InCooldown);
            Assert.IsFalse(s.Frozen);
            Assert.IsTrue(s.Raised, "a miss does not drop the camera");
            Assert.AreEqual(cfg.freezeWindow - 1f, s.HoldLeft, 0.05f, "remaining time is kept");
            float p = s.Progress;
            Run(s, 1f);
            Assert.Greater(s.Progress, p);
        }

        [Test]
        public void ShotsAreBlockedDuringCooldown()
        {
            var s = new EncounterState(cfg);
            int blocked = 0;
            s.ShotBlocked += () => blocked++;
            s.Raise();
            s.Shoot(Bad);
            Run(s, 1f);
            s.Shoot(Good);
            Assert.AreEqual(1, blocked);
            Assert.AreEqual(cfg.hp, s.Hp);
        }

        [Test]
        public void CooldownEndRefreezesWithRemainingTime()
        {
            var s = new EncounterState(cfg);
            s.Raise();
            Run(s, 2f);
            s.Shoot(Bad);
            Run(s, cfg.missCooldown + 0.05f);
            Assert.IsTrue(s.Frozen);
            Assert.AreEqual(cfg.freezeWindow - 2f, s.FreezeLeft, 0.1f);
        }

        [Test]
        public void GoodPhotoDamagesThenAttacks()
        {
            var s = new EncounterState(cfg);
            int attacks = 0;
            s.Attacked += _ => attacks++;
            s.Raise();
            s.Shoot(Good);
            Assert.AreEqual(cfg.hp - 1, s.Hp);
            Assert.AreEqual(FreezeKind.Hit, s.FreezeKind);
            Run(s, cfg.hitAttackDelay + 0.05f);
            Assert.AreEqual(1, attacks);
            Assert.IsFalse(s.Raised);
        }

        [Test]
        public void CriticalDealsTwoAndEnoughWins()
        {
            cfg.hp = 3;
            var s = new EncounterState(cfg);
            bool won = false;
            s.Won += () => won = true;
            s.Raise();
            s.Shoot(Crit);
            Assert.AreEqual(1, s.Hp);
            Run(s, cfg.hitAttackDelay + cfg.attackCooldown + 0.1f);
            s.Raise();
            s.Shoot(Good);
            Assert.IsTrue(won);
            Assert.AreEqual(EncounterMode.Won, s.Mode);
        }

        [Test]
        public void StageChangeIsAnAttack()
        {
            var s = new EncounterState(cfg);
            int attacks = 0, stage = 0;
            s.Attacked += _ => attacks++;
            s.StageAdvanced += st => stage = st;
            Run(s, cfg.StageDuration(0) + cfg.takeoverDuration + 0.2f);
            Assert.AreEqual(1, stage);
            Assert.AreEqual(1, attacks);
        }

        [Test]
        public void ReachingYouLoses()
        {
            var s = new EncounterState(cfg);
            bool lost = false;
            s.Lost += () => lost = true;
            float total = 0;
            for (int i = 0; i < cfg.stages; i++) total += cfg.StageDuration(i);
            Run(s, total + 30f, 0.05f);
            Assert.IsTrue(lost);
            Assert.AreEqual(1f, s.Progress);
        }

        [Test]
        public void ShakesOnceTwiceThreeTimesThenMovesOneStage()
        {
            var s = new EncounterState(cfg);
            var shakes = new System.Collections.Generic.List<int>();
            bool screamed = false;
            s.Shook += (n, last) => { shakes.Add(n); if (last) screamed = true; };
            Run(s, cfg.StageDuration(0) * 0.95f);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, shakes);
            Assert.IsTrue(screamed, "the third shake is the scream");
            Assert.AreEqual(0, s.Stage);
            Assert.AreEqual(0f, s.Progress, 1e-4f, "she holds her distance until the time runs out");
            Run(s, cfg.StageDuration(0) * 0.05f + cfg.stepMoveTime + 0.1f);
            Assert.AreEqual(1, s.Stage);
            Assert.AreEqual(1f / cfg.stages, s.Progress, 1e-3f, "one stage closer");
        }

        [Test]
        public void ShortShakesAtAThirdAndTwoThirdsThenTheLongShake()
        {
            var s = new EncounterState(cfg);
            float len = cfg.StageDuration(0);
            Run(s, len / 3f + 0.05f);
            Assert.AreEqual(1, s.ShakesThisStage, "once at 1/3");
            Run(s, len / 3f);
            Assert.AreEqual(2, s.ShakesThisStage, "twice at 2/3");
            Assert.IsFalse(s.FinalShaking);
            Run(s, len / 3f - cfg.finalShakeSeconds - 0.2f);
            Assert.AreEqual(2, s.ShakesThisStage, "not yet");
            Run(s, 0.3f);
            Assert.AreEqual(3, s.ShakesThisStage);
            Assert.IsTrue(s.FinalShaking, "shakes non-stop for the last seconds");
            Assert.AreEqual(0, s.Stage);
            Run(s, cfg.finalShakeSeconds);
            Assert.AreEqual(1, s.Stage, "then she moves");
            Assert.IsFalse(s.FinalShaking);
        }

        [Test]
        public void LongShakeFitsAfterTheSecondOnShortStages()
        {
            cfg.stageTime = 6f;   // 2/3 = 4 s, so a full 3 s shake would come before the second one
            var s = new EncounterState(cfg);
            var order = new System.Collections.Generic.List<int>();
            s.Shook += (n, last) => order.Add(n);
            Run(s, 5.9f);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, order);
        }

        [Test]
        public void ShakesStartOverEachStage()
        {
            var s = new EncounterState(cfg);
            int count = 0;
            s.Shook += (n, last) => count++;
            Run(s, cfg.StageDuration(0) + cfg.StageDuration(1) * 0.95f);
            Assert.AreEqual(6, count);
        }

        [Test]
        public void FrozenSheNeitherShakesNorMoves()
        {
            var s = new EncounterState(cfg);
            int count = 0;
            s.Shook += (n, last) => count++;
            s.Raise();
            Run(s, cfg.freezeWindow - 0.2f);
            Assert.AreEqual(0, count);
            Assert.AreEqual(0, s.Stage);
        }

        [Test]
        public void NoShakesMeansNoticeLinesInstead()
        {
            cfg.shakeAt = new float[0];
            cfg.finalShakeSeconds = 0f;
            var s = new EncounterState(cfg);
            int shakes = 0, takeovers = 0;
            s.Shook += (n, last) => shakes++;
            s.Takeover += _ => takeovers++;
            Run(s, cfg.StageDuration(0) * 0.6f);
            Assert.AreEqual(0, shakes);
            Assert.AreEqual(1, takeovers);
        }

        [Test]
        public void HitMovesHerOneStageAfterTheRecoil()
        {
            cfg.advanceOnShot = true;
            var s = new EncounterState(cfg);
            int attacks = 0;
            s.Attacked += _ => attacks++;
            s.Raise();
            s.Shoot(Good);
            Assert.AreEqual(0, s.Stage, "she recoils first");
            Run(s, cfg.hitAttackDelay + 0.05f);
            Assert.AreEqual(1, s.Stage);
            Run(s, cfg.takeoverDuration + 0.2f);
            Assert.AreEqual(1, attacks, "the step closer is her attack, not a lunge on top");
            Assert.IsFalse(s.Raised);
        }

        [Test]
        public void MissMovesHerOneStageAtOnce()
        {
            cfg.advanceOnShot = true;
            var s = new EncounterState(cfg);
            s.Raise();
            Run(s, 1f);
            s.Shoot(Bad);
            Assert.AreEqual(1, s.Stage);
            Assert.IsTrue(s.InCooldown);
        }

        [Test]
        public void PhotoOnTheLastStageThatDoesNotWinLoses()
        {
            cfg.advanceOnShot = true;
            cfg.stages = 1;
            var s = new EncounterState(cfg);
            s.Raise();
            s.Shoot(Bad);
            Assert.AreEqual(EncounterMode.Lost, s.Mode);
        }

        [Test]
        public void RaiseDoesNothingDuringCooldown()
        {
            var s = new EncounterState(cfg);
            s.Raise();
            Run(s, cfg.freezeWindow + 0.1f); // attack → cooldown, camera down
            s.Raise();
            Assert.IsTrue(s.Raised);
            Assert.IsFalse(s.Frozen, "no freeze until the cooldown passes");
            Run(s, cfg.attackCooldown);
            Assert.IsTrue(s.Frozen);
        }
    }
}
