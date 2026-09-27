using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Dugout.Tests
{
    public class PlaythroughTests
    {
        [TestCase("fortress")]
        [TestCase("slugger")]
        [TestCase("relay")]
        public void RealRosterMatchTerminatesAndCanResumeEveryStep(string school)
        {
            var campaign = new CampaignEngine(CampaignEngine.NewGame());
            var match = campaign.CreateMatchSpec(school, true);
            var battle = BattleEngine.Create(match.allies, match.allyBench, MatchFlow.Opponents(match, 1), match.style, match.maxZones, 7, match.schoolLevel);
            int steps = Simulate(battle, match, true);
            Assert.That(steps, Is.LessThan(600), "Battle did not terminate");
            Assert.That(battle.phase == BattlePhase.Won || battle.phase == BattlePhase.Lost, Is.True);
            Debug.Log($"PLAYTHROUGH {school}: {battle.phase} round={battle.round} steps={steps}");
            Assert.That(campaign.CompleteMatch(match.id, battle.phase == BattlePhase.Won, battle.friendlies.Where(u => u.participated).Select(u => u.Id)), Is.True);
            Assert.That(campaign.State.pendingMatch, Is.Null);
        }

        [Test]
        public void SpecialMatchGroupsAreDistinctAndPersistAcrossSave()
        {
            var campaign = new CampaignEngine(CampaignEngine.NewGame());
            campaign.State.week = 6; campaign.State.slots = 0; campaign.State.semifinalWon = true;
            var match = campaign.CreateMatchSpec(campaign.ScheduledSchoolId, false);
            Assert.That(match.maxZones, Is.EqualTo(3));
            Assert.That(match.groups.Count, Is.EqualTo(3));
            var ids = match.groups.SelectMany(g => g.players).Select(p => p.id).ToList();
            Assert.That(ids.Count, Is.EqualTo((match.enemies.Count + 2) * 3));
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), "An out player must not reappear in a later zone");
            var clone = JsonUtility.FromJson<MatchSpec>(JsonUtility.ToJson(match));
            Assert.That(clone.groups.SelectMany(g => g.players).Select(p => p.id), Is.EqualTo(ids));
        }

        [Test]
        public void SavedHomeStateDoesNotBecomeAnEmptyBattle()
        {
            var original = new GameSave { campaign = CampaignEngine.NewGame(), inBattle = false };
            var copy = JsonUtility.FromJson<GameSave>(JsonUtility.ToJson(original));
            Assert.That(copy.inBattle, Is.False);
            Assert.That(copy.campaign.roster.Count, Is.EqualTo(9));
        }

        [Test]
        public void JointTrainingUnlocksOnlyTheTrainedPairRegardlessOfTags()
        {
            var campaign = new CampaignEngine(CampaignEngine.NewGame());
            var batter = campaign.State.roster[0]; var pitcher = campaign.State.roster[2];
            batter.tag = "철벽"; pitcher.tag = "배터리";
            for (int i = 0; i < 3; i++) Assert.That(campaign.JointTrain(batter.id, pitcher.id), Is.True);
            campaign.SetEquipped(batter.id, new List<SkillId> { SkillId.Combo });
            campaign.AdvanceWeek();
            var match = campaign.CreateMatchSpec("relay", true);
            var battle = BattleEngine.Create(match.allies, match.allyBench, MatchFlow.Opponents(match, 1), match.style, 1);
            var action = new BattleAction { actorId = batter.id, partnerId = pitcher.id, skill = SkillId.Combo, targetId = battle.enemies[0].Id };
            Assert.That(BattleEngine.Plan(battle, action, out string error), Is.True, error);
            action.partnerId = match.allies.Last(p => p.role == PlayerRole.Pitcher).id;
            Assert.That(BattleEngine.Plan(battle, action, out _), Is.False);
        }

        [Test]
        public void GraduatesCannotTeachOrChangeAJunior()
        {
            var campaign = new CampaignEngine(CampaignEngine.NewGame());
            var senior = campaign.State.roster[0];
            var junior = campaign.State.roster.First(p => p.year == 1 && p.role == PlayerRole.Batter);
            Assert.That(junior.learned.Contains(SkillId.HomeRun), Is.False);
            campaign.State.alumni.Add(new AlumniData { player = senior, role = AlumniRole.Teacher });
            Assert.That(campaign.SelectSupport(senior.id, "domestic0"), Is.False);
            int before = campaign.State.materials;
            Assert.That(campaign.Teach(senior.id, junior.id, SkillId.HomeRun), Is.False);
            Assert.That(junior.learned.Contains(SkillId.HomeRun), Is.False);
            Assert.That(junior.equipped.Contains(SkillId.HomeRun), Is.False);
            Assert.That(campaign.State.materials, Is.EqualTo(before));
            Assert.That(campaign.Teach(senior.id, junior.id, SkillId.HomeRun), Is.False);
        }

        // Deliberately an explicit test driver, never invoked by the playable game.
        public static int Simulate(BattleState battle, MatchSpec match, bool roundTrip)
        {
            for (int steps = 0; steps < 600; steps++)
            {
                if (battle.phase == BattlePhase.Won || battle.phase == BattlePhase.Lost) return steps;
                if (battle.phase == BattlePhase.ZoneWon)
                {
                    Assert.That(BattleEngine.NextZone(battle, MatchFlow.Opponents(match, battle.zone + 1), out string zoneError), Is.True, zoneError);
                    continue;
                }
                if (battle.phase == BattlePhase.Replacement)
                {
                    var bench = battle.friendlies.First(u => u.IsBench);
                    Assert.That(BattleEngine.Substitute(battle, bench.Id, battle.pendingReplacementSlots[0], out string error), Is.True, error);
                    continue;
                }
                if (battle.phase == BattlePhase.Planning)
                {
                    PlanRound(battle);
                    Assert.That(BattleEngine.BeginResolution(battle, out string error), Is.True, error);
                }
                if (roundTrip)
                {
                    var restored = JsonUtility.FromJson<BattleState>(JsonUtility.ToJson(battle));
                    BattleEngine.Step(restored); BattleEngine.Step(battle);
                    Assert.That(JsonUtility.ToJson(restored), Is.EqualTo(JsonUtility.ToJson(battle)), "Saving must preserve random sequence and pending actions.");
                }
                else BattleEngine.Step(battle);
            }
            return 600;
        }

        public static void PlanRound(BattleState battle)
        {
            var predicted = battle.enemies.Where(u => u.IsField).ToDictionary(u => u.Id, u => (float)u.hp);
            foreach (var unit in battle.friendlies.Where(u => u.IsField && u.readyRound <= battle.round))
            {
                if (unit.player.role == PlayerRole.Batter && unit.slot >= 3)
                {
                    int free = Enumerable.Range(0, 3).Where(i => !battle.friendlies.Any(u => u.IsField && u.slot == i)).DefaultIfEmpty(-1).First();
                    if (free >= 0 && BattleEngine.Plan(battle, new BattleAction { actorId = unit.Id, skill = SkillId.Move, targetSlot = free }, out _)) continue;
                }
                var possible = BattleEngine.PossibleTargets(battle, unit.Id, SkillId.Attack).Where(u => !u.friendly).ToList();
                var target = possible.Where(u => predicted[u.Id] > 0).OrderBy(u => predicted[u.Id]).FirstOrDefault() ?? possible.FirstOrDefault();
                if (target == null) { BattleEngine.Plan(battle, new BattleAction { actorId = unit.Id, skill = SkillId.Defend }, out _); continue; }
                SkillId skill = SkillId.Attack;
                var preferences = unit.player.role == PlayerRole.Batter ? new[] { SkillId.Double, SkillId.Single } : new[] { SkillId.Strikeout, SkillId.Fastball };
                foreach (var option in preferences)
                    if (unit.player.equipped.Contains(option) && BattleEngine.AvailableAp(battle) >= SkillBook.Cost(option) && BattleEngine.Validate(battle, new BattleAction { actorId = unit.Id, skill = option, targetId = target.Id }, out _)) { skill = option; break; }
                Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId = unit.Id, skill = skill, targetId = target.Id }, out string planError), Is.True, planError);
                float raw = unit.player.role == PlayerRole.Batter ? 12 + unit.player.stats.power * .8f : 10 + unit.player.stats.velocity * .7f;
                if (skill == SkillId.Double) raw = 20 + unit.player.stats.power * 1.5f;
                if (skill == SkillId.Single) raw = 15 + unit.player.stats.power * 1.1f;
                if (skill == SkillId.Fastball) raw = 14 + unit.player.stats.velocity * .95f;
                if (skill == SkillId.Strikeout) raw = 20 + unit.player.stats.velocity * 1.6f + unit.player.stats.breaking * .5f;
                predicted[target.Id] -= raw * 100 / (100 + target.player.stats.defense) * unit.ConditionMultiplier;
            }
            BattleEngine.FillWait(battle);
        }
    }
}
