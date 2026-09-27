using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Dugout.Tests
{
    public class BattleTests
    {
        private static PlayerData Player(string id, PlayerRole role)
        {
            return new PlayerData
            {
                id = id, name = id, role = role, tag = "battery",
                comboPartners = new List<string> { "a", "b", "c", "d" },
                stats = new PlayerStats { hp = 500, contact = 100, power = 70, defense = 40, velocity = 70, breaking = 60 },
                equipped = new List<SkillId> { SkillId.Single, SkillId.Double, SkillId.HomeRun, SkillId.Cover, SkillId.Fastball, SkillId.Curveball, SkillId.Strikeout, SkillId.Pickoff, SkillId.Dispel, SkillId.Combo }
            };
        }

        private static List<PlayerData> Opponents(string prefix = "e") => new List<PlayerData>
        {
            Player(prefix + "0", PlayerRole.Batter), Player(prefix + "1", PlayerRole.Batter),
            Player(prefix + "2", PlayerRole.Pitcher), Player(prefix + "3", PlayerRole.Pitcher),
            Player(prefix + "4", PlayerRole.Batter), Player(prefix + "5", PlayerRole.Pitcher)
        };

        private static BattleState State(SchoolStyle style = SchoolStyle.Relay, int maxZones = 2)
        {
            return BattleEngine.Create(new[] { Player("a", PlayerRole.Batter), Player("b", PlayerRole.Batter),
                Player("c", PlayerRole.Pitcher), Player("d", PlayerRole.Pitcher) },
                new[] { Player("x", PlayerRole.Batter), Player("y", PlayerRole.Pitcher) }, Opponents(), style, maxZones);
        }

        private static void Add(BattleState s, string actor, SkillId skill, string target = null, string bench = null, string partner = null)
        {
            string error;
            Assert.IsTrue(BattleEngine.Plan(s, new BattleAction { actorId = actor, skill = skill, targetId = target, benchId = bench, partnerId = partner }, out error), error);
        }

        private static void Begin(BattleState s)
        {
            BattleEngine.FillWait(s); string error;
            Assert.IsTrue(BattleEngine.BeginResolution(s, out error), error);
        }

        private static void FinishRound(BattleState s)
        {
            for (int i = 0; i < 40 && BattleEngine.Step(s); i++) { }
            Assert.AreEqual(BattlePhase.Planning, s.phase);
        }

        [Test]
        public void RosterRequiresBothRolesAndExactlyTwoDistinctBenchPlayers()
        {
            string error;
            var field = new[] { Player("a", PlayerRole.Batter), Player("b", PlayerRole.Batter), Player("c", PlayerRole.Batter) };
            Assert.IsFalse(BattleEngine.ValidateRoster(field, new[] { Player("x", PlayerRole.Pitcher), Player("y", PlayerRole.Batter) }, out error));
            field[2].role = PlayerRole.Pitcher;
            Assert.IsFalse(BattleEngine.ValidateRoster(field, new[] { Player("x", PlayerRole.Pitcher) }, out error));
            Assert.IsFalse(BattleEngine.ValidateRoster(field, new[] { Player("a", PlayerRole.Pitcher), Player("y", PlayerRole.Batter) }, out error));
            Assert.IsTrue(BattleEngine.ValidateRoster(field, new[] { Player("x", PlayerRole.Pitcher), Player("y", PlayerRole.Batter) }, out error));
        }

        [Test]
        public void CommandsReserveApReplaceInPlaceAndRejectOverbudget()
        {
            var s = State(); string error;
            Add(s, "a", SkillId.Double, "e0");
            Assert.AreEqual(3, s.ap); Assert.AreEqual(1, BattleEngine.AvailableAp(s));
            Assert.IsFalse(BattleEngine.Plan(s, new BattleAction { actorId = "c", skill = SkillId.Curveball, targetId = "e0" }, out error));
            Add(s, "a", SkillId.Single, "e0");
            Assert.AreEqual(1, s.plans.Count); Assert.AreEqual(2, BattleEngine.AvailableAp(s));
            Assert.IsTrue(BattleEngine.RemovePlan(s, "a")); Assert.AreEqual(3, BattleEngine.AvailableAp(s));
        }

        [Test]
        public void EveryReadyPlayerNeedsAnExplicitCommandAndWaitRegeneratesToSix()
        {
            var s = State(); string error;
            Assert.IsFalse(BattleEngine.BeginResolution(s, out error));
            Begin(s); FinishRound(s);
            Assert.AreEqual(2, s.round); Assert.AreEqual(6, s.ap);
            Begin(s); FinishRound(s);
            Assert.AreEqual(6, s.ap);
        }

        [Test]
        public void InvalidatedTargetRefundsReservedApButConsumesCommand()
        {
            var s = State(); Add(s, "c", SkillId.Fastball, "e0"); Begin(s);
            BattleEngine.Find(s, "e0").retired = true;
            Assert.IsTrue(BattleEngine.Step(s));
            Assert.AreEqual(3, s.ap); Assert.Contains("c", s.acted);
            Assert.IsTrue(s.log.Exists(x => x.Contains("취소")));
        }

        [Test]
        public void MeleeRequiresFrontAndDoesNotAutomaticallyAdvance()
        {
            var s = State(); string error;
            var a = BattleEngine.Find(s, "a"); a.slot = 5;
            Assert.IsFalse(BattleEngine.Validate(s, new BattleAction { actorId = "a", skill = SkillId.Attack, targetId = "e0" }, out error));
            Assert.AreEqual(5, a.slot);
            a.slot = 0;
            Assert.IsFalse(BattleEngine.Validate(s, new BattleAction { actorId = "a", skill = SkillId.Attack, targetId = "e2" }, out error));
            BattleEngine.Find(s, "e0").retired = BattleEngine.Find(s, "e1").retired = true;
            Assert.IsTrue(BattleEngine.Validate(s, new BattleAction { actorId = "a", skill = SkillId.Attack, targetId = "e2" }, out error));
        }

        [Test]
        public void VoluntarySwapRetiresOutgoingAndIncomingWaitsUntilNextRound()
        {
            var s = State(); var outgoing = BattleEngine.Find(s, "a"); outgoing.marks = 2; outgoing.shield = 40;
            Add(s, "a", SkillId.Swap, bench: "x"); Begin(s); BattleEngine.Step(s);
            var incoming = BattleEngine.Find(s, "x");
            Assert.IsTrue(outgoing.retired); Assert.IsFalse(outgoing.IsBench);
            Assert.AreEqual(0, incoming.slot); Assert.AreEqual(2, incoming.readyRound);
            Assert.AreEqual(0, incoming.marks); Assert.AreEqual(0, incoming.shield);
            string error; Assert.IsFalse(BattleEngine.Validate(s, new BattleAction { actorId = "x", skill = SkillId.Wait }, out error));
            FinishRound(s); Assert.IsTrue(BattleEngine.Validate(s, new BattleAction { actorId = "x", skill = SkillId.Wait }, out error));
        }

        [Test]
        public void EmptyFieldWithBenchPausesForHumanReplacementNotDefeat()
        {
            var s = State(); Begin(s);
            foreach (var u in s.friendlies) if (u.IsField) u.hp = 0;
            BattleEngine.Step(s);
            Assert.AreEqual(BattlePhase.Replacement, s.phase);
            Assert.IsTrue(BattleEngine.Find(s, "x").IsBench);
            Assert.IsFalse(BattleEngine.Step(s));
            string error;
            Assert.IsTrue(BattleEngine.Substitute(s, "x", 0, out error), error);
            Assert.AreEqual(BattlePhase.Replacement, s.phase);
            Assert.IsTrue(BattleEngine.Substitute(s, "y", 1, out error), error);
            Assert.AreEqual(BattlePhase.FriendlyResolution, s.phase);
            Assert.AreEqual(0, s.pendingReplacementSlots.Count);
            Assert.AreEqual(2, BattleEngine.Find(s, "x").readyRound);
        }

        [Test]
        public void OnlyNoFieldAndNoBenchIsDefeat()
        {
            var s = State(); Begin(s);
            foreach (var u in s.friendlies) u.hp = 0;
            BattleEngine.Step(s);
            Assert.AreEqual(BattlePhase.Lost, s.phase); Assert.AreEqual("enemy", s.winner);
        }

        [Test]
        public void ComboReservesAndConsumesBothActorsAndCanBeCancelledFromEither()
        {
            var s = State(); string error;
            Add(s, "a", SkillId.Combo, "e0", partner: "c");
            Assert.AreEqual(3, BattleEngine.ReservedAp(s));
            Assert.IsFalse(BattleEngine.Plan(s, new BattleAction { actorId = "c", skill = SkillId.Wait }, out error));
            Assert.IsTrue(BattleEngine.RemovePlan(s, "c")); Assert.AreEqual(0, s.plans.Count);
            Add(s, "a", SkillId.Combo, "e0", partner: "c"); Begin(s); BattleEngine.Step(s);
            Assert.Contains("a", s.acted); Assert.Contains("c", s.acted); Assert.AreEqual(0, s.ap);
        }

        [Test]
        public void GraduatedPlayersCannotProvideBattleCheerEvenFromLegacySave()
        {
            var s = State(); s.cheerAvailable = true; var a = BattleEngine.Find(s, "a"); a.hp = 400; string error;
            Assert.IsFalse(BattleEngine.Cheer(s, out error)); Assert.AreEqual(0, BattleEngine.ReservedAp(s));
            Begin(s); BattleEngine.Step(s);
            Assert.IsFalse(s.cheerUsed); Assert.AreEqual(3, s.ap); Assert.AreEqual(400, a.hp); Assert.AreEqual(0, a.shield);
            FinishRound(s); Assert.IsFalse(BattleEngine.Cheer(s, out error));
        }

        [Test]
        public void NextZonePreservesHpOutAndUsedBenchButResetsStatusAndAp()
        {
            var s = State(); Add(s, "a", SkillId.Swap, bench: "x"); Begin(s); BattleEngine.Step(s);
            var x = BattleEngine.Find(s, "x"); x.hp = 143; x.marks = 2; x.weak = 20; x.shield = 40;
            foreach (var u in s.enemies) u.hp = 0;
            BattleEngine.Step(s); Assert.AreEqual(BattlePhase.ZoneWon, s.phase);
            string error; Assert.IsTrue(BattleEngine.NextZone(s, Opponents("n"), out error), error);
            Assert.AreEqual(2, s.zone); Assert.AreEqual(1, s.round); Assert.AreEqual(3, s.ap);
            Assert.AreEqual(143, x.hp); Assert.IsTrue(x.IsField); Assert.AreEqual(1, x.readyRound);
            Assert.AreEqual(0, x.marks + x.weak + x.shield);
            Assert.IsTrue(BattleEngine.Find(s, "a").retired); Assert.IsTrue(BattleEngine.Find(s, "y").IsBench);
        }

        [Test]
        public void EnemyTelegraphsAreSlotBasedAndStayFixedWhenAllyMoves()
        {
            var s = State(); var attack = s.enemyPlans.Find(a => a.skill == SkillId.Attack || a.skill == SkillId.Fastball || a.skill == SkillId.Single);
            Assert.IsNotNull(attack); Assert.IsTrue(string.IsNullOrEmpty(attack.targetId));
            int slot = attack.targetSlot;
            var target = s.friendlies.Find(u => u.IsField && u.slot == slot); target.slot = 5;
            Assert.AreEqual(slot, attack.targetSlot);
        }

        [Test]
        public void SchoolsHaveDifferentIntentPatternsAndNeverExceedEnemyAp()
        {
            var fortress = State(SchoolStyle.Fortress); Assert.IsTrue(fortress.enemyPlans.Exists(a => a.skill == SkillId.Defend));
            var slugger = State(SchoolStyle.Slugger); Assert.IsTrue(slugger.enemyPlans.Exists(a => a.skill == SkillId.Defend));
            slugger.round = 2; slugger.enemyAp = 6; BattleEngine.RefreshEnemyPlans(slugger);
            Assert.IsTrue(slugger.enemyPlans.Exists(a => a.skill == SkillId.HomeRun));
            var relay = State(SchoolStyle.Relay); Assert.IsTrue(relay.enemyPlans.Exists(a => a.skill == SkillId.Fastball));
            foreach (var s in new[] { fortress, slugger, relay })
            {
                int total = 0; var actors = new HashSet<string>();
                foreach (var a in s.enemyPlans) { total += a.Cost; Assert.IsTrue(actors.Add(a.actorId)); }
                Assert.LessOrEqual(total, s.enemyAp);
            }
        }

        [Test]
        public void SnapshotDoesNotChangeWhenCampaignPlayerConditionOrStatsChange()
        {
            var field = new[] { Player("a", PlayerRole.Batter), Player("b", PlayerRole.Pitcher), Player("c", PlayerRole.Batter) };
            var s = BattleEngine.Create(field, new[] { Player("x", PlayerRole.Batter), Player("y", PlayerRole.Pitcher) }, Opponents(), SchoolStyle.Fortress);
            field[0].condition = 0; field[0].stats.power = 1; field[0].equipped.Clear();
            var unit = BattleEngine.Find(s, "a");
            Assert.AreEqual(100, unit.player.condition); Assert.AreEqual(70, unit.player.stats.power); Assert.Greater(unit.player.equipped.Count, 0);
        }

        [Test]
        public void ConditionOnlyBelowFortyReducesOutputByTenPercent()
        {
            var s = State(); var a = BattleEngine.Find(s, "a");
            a.player.condition = 100; Assert.AreEqual(1f, a.ConditionMultiplier);
            a.player.condition = 40; Assert.AreEqual(1f, a.ConditionMultiplier);
            a.player.condition = 39; Assert.AreEqual(.9f, a.ConditionMultiplier);
            Add(s, "a", SkillId.Defend); Begin(s); BattleEngine.Step(s);
            Assert.AreEqual(36, a.shield);
            Assert.IsTrue(a.participated); Assert.IsFalse(BattleEngine.Find(s, "x").participated);
        }

        [Test]
        public void JsonRoundTripResumesSameActionAndRandomSequence()
        {
            var s = State(); Add(s, "a", SkillId.Double, "e0"); Begin(s);
            var restored = JsonUtility.FromJson<BattleState>(JsonUtility.ToJson(s));
            BattleEngine.Step(s); BattleEngine.Step(restored);
            Assert.AreEqual(JsonUtility.ToJson(s), JsonUtility.ToJson(restored));
        }
    }
}
