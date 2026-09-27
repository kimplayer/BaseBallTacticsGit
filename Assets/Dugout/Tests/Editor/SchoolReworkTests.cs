using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Dugout.Tests
{
    public class SchoolReworkTests
    {
        CampaignEngine Game() => new CampaignEngine(CampaignEngine.NewGame(2026));
        BattleState Battle(CampaignEngine game = null, string school = "fortress")
        {
            game = game ?? Game();
            var match = game.CreateMatchSpec(school, true);
            return BattleEngine.Create(match.allies, match.allyBench, MatchFlow.Opponents(match, 1), match.style, match.maxZones, 1, match.schoolLevel);
        }
        void ResolveRound(BattleState battle)
        {
            BattleEngine.FillWait(battle);
            Assert.That(BattleEngine.BeginResolution(battle, out string error), Is.True, error);
            for (int i = 0; i < 80 && (battle.phase == BattlePhase.FriendlyResolution || battle.phase == BattlePhase.EnemyResolution); i++) BattleEngine.Step(battle);
        }

        [Test]
        public void TrainingAlwaysGrowsAndGuaranteesRelevantTraitByFifthSession()
        {
            var game = Game(); var p = game.State.roster[0]; int original = p.stats.defense;
            game.State.funds = 10000; game.State.materials = 100;
            for (int i = 0; i < 5; i++) { game.State.slots = 3; Assert.That(game.Train(p.id, TrainingStat.Defense), Is.True); }
            Assert.That(p.stats.defense, Is.GreaterThanOrEqualTo(original + 15));
            Assert.That(p.trainingCounts[3], Is.EqualTo(5));
            Assert.That(p.trainingTraits.Count(t => t == TrainingTrait.Guardian), Is.EqualTo(1));
        }

        [Test]
        public void TrainingSaveReplayIsDeterministicAndDoesNotAutoEquipOnLoad()
        {
            var game = Game(); var p = game.State.roster[0];
            p.equipped = new List<SkillId> { SkillId.Single };
            var clone = new CampaignEngine(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(game.State)));
            Assert.That(clone.GetPlayer(p.id).equipped.Count, Is.EqualTo(1));
            Assert.That(game.Train(p.id, TrainingStat.Power), Is.True);
            Assert.That(clone.Train(p.id, TrainingStat.Power), Is.True);
            Assert.That(JsonUtility.ToJson(clone.State), Is.EqualTo(JsonUtility.ToJson(game.State)));
        }

        [Test]
        public void LockedSpecialistTrainingCannotSpendResourcesAndUnlockChangesGrowth()
        {
            var game = Game(); var p = game.State.roster[0]; int funds = game.State.funds;
            Assert.That(game.Train(p.id, TrainingStat.Power, true), Is.False);
            Assert.That(game.State.slots, Is.EqualTo(3)); Assert.That(game.State.funds, Is.EqualTo(funds));
            game.State.unlocks.Add(new SchoolUnlock { feature = SchoolFeature.BattingLab });
            int stat = p.stats.power;
            Assert.That(game.Train(p.id, TrainingStat.Power, true), Is.True);
            Assert.That(p.stats.power - stat, Is.GreaterThanOrEqualTo(6));
            Assert.That(game.State.funds, Is.EqualTo(funds - 100));
        }

        [Test]
        public void GraduationEndsPlayerAndUnlocksSchoolFromAttackDefenseAndSupport()
        {
            var game = Game(); var p = game.State.roster[0];
            p.appearances = 3; p.career.damage = 500; p.career.prevented = 180; p.career.support = 12; p.career.officialWins = 2;
            Assert.That(game.State.unlocks, Is.Empty, "Meeting a threshold before graduation must not unlock anything.");
            game.State.semester = 2; game.State.week = 6; game.State.slots = 0; game.State.scheduledMatchCompleted = true;
            Assert.That(game.AdvanceWeek(), Is.True, game.LastMessage);
            Assert.That(game.GetPlayer(p.id), Is.Null); Assert.That(p.graduated, Is.True);
            Assert.That(game.IsEligible(p), Is.False); Assert.That(game.SetField(p.id, 0), Is.False);
            Assert.That(game.SelectSupport(p.id, "cheer"), Is.False);
            foreach (var feature in new[] { SchoolFeature.BattingLab, SchoolFeature.DefenseLab, SchoolFeature.RegionalScouting, SchoolFeature.TacticalLab })
                Assert.That(game.HasFeature(feature), Is.True, feature.ToString());
            Assert.That(game.State.scoutCandidates.Count(p2 => p2.origin == "광역 스카우트"), Is.EqualTo(2));
            int count = game.State.unlocks.Count;
            var reload = new CampaignEngine(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(game.State)));
            Assert.That(reload.State.unlocks.Count, Is.EqualTo(count));
            Assert.That(reload.GetPlayer(p.id), Is.Null);
        }

        [Test]
        public void PerformanceCreditsOnlyParticipantsAndOnlyOnce()
        {
            var game = Game(); var battle = Battle(game); var match = game.State.pendingMatch;
            var unit = battle.friendlies[0]; unit.damageDealt = 75; unit.preventedDamage = 20; unit.supportActions = 2;
            var bench = battle.friendlies.First(u => u.IsBench); bench.damageDealt = 999;
            Assert.That(game.CompleteMatch(match.id, true, new[] { unit.Id }, null, battle.friendlies), Is.True);
            Assert.That(game.GetPlayer(unit.Id).career.damage, Is.EqualTo(75));
            Assert.That(game.GetPlayer(unit.Id).career.prevented, Is.EqualTo(20));
            Assert.That(game.GetPlayer(bench.Id).career.damage, Is.Zero);
            Assert.That(game.CompleteMatch(match.id, true, new[] { unit.Id }, null, battle.friendlies), Is.False);
            Assert.That(game.GetPlayer(unit.Id).career.damage, Is.EqualTo(75));
        }

        [TestCase(FieldPosition.Shortstop, FieldPosition.SecondBase, FieldPosition.CenterField, 12)]
        [TestCase(FieldPosition.LeftField, FieldPosition.RightField, FieldPosition.Unknown, 8)]
        [TestCase(FieldPosition.FirstBase, FieldPosition.ThirdBase, FieldPosition.Unknown, 8)]
        public void PositionChemistryRequiresLiveFieldMembers(FieldPosition first, FieldPosition second, FieldPosition third, int defense)
        {
            var battle = Battle(); var units = battle.friendlies.Where(u => u.IsField).ToList();
            foreach (var u in battle.friendlies) u.player.position = FieldPosition.Unknown;
            units[0].player.position = first; units[1].player.position = second; units[2].player.position = third;
            int original = units[0].player.stats.defense;
            Assert.That(TeamChemistry.Effective(battle, units[0]).defense, Is.EqualTo(original + defense));
            Assert.That(TeamChemistry.Effective(battle, units[0]).defense, Is.EqualTo(original + defense), "No permanent/stat-stacking mutation.");
            units[1].slot = -1;
            Assert.That(TeamChemistry.Effective(battle, units[0]).defense, Is.EqualTo(original));
            units[1].slot = 1; units[1].hp = 0;
            Assert.That(TeamChemistry.Effective(battle, units[0]).defense, Is.EqualTo(original));
        }

        [Test]
        public void BatteryNeedsCatcherNotAnyBatterAndDoesNotStackDuplicates()
        {
            var battle = Battle(); var units = battle.friendlies.Where(u => u.IsField).ToList();
            foreach (var u in battle.friendlies) u.player.position = FieldPosition.Unknown;
            var pitcher = units.First(u => u.player.role == PlayerRole.Pitcher); pitcher.player.position = FieldPosition.Pitcher;
            int original = pitcher.player.stats.velocity;
            Assert.That(TeamChemistry.Effective(battle, pitcher).velocity, Is.EqualTo(original));
            units[0].player.position = FieldPosition.Catcher; units[1].player.position = FieldPosition.Catcher;
            Assert.That(TeamChemistry.Effective(battle, pitcher).velocity, Is.EqualTo(original + 6));
        }

        [Test]
        public void RomanceAttendanceIsSavedAndOnlyBoostsActualFieldStats()
        {
            var game = Game(); string id = game.State.romanceEventPlayerId;
            Assert.That(game.ResolveRomance(true), Is.True);
            int random = game.State.randomState, contact = game.GetPlayer(id).stats.contact;
            Assert.That(game.ResolveRomance(true), Is.False); Assert.That(game.State.randomState, Is.EqualTo(random));
            var reload = new CampaignEngine(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(game.State)));
            Assert.That(reload.GetPlayer(id).visitorThisWeek, Is.True);
            Assert.That(reload.State.randomState, Is.EqualTo(random));
            var battle = Battle(reload); var unit = BattleEngine.Find(battle, id);
            foreach (var u in battle.friendlies) u.player.position = FieldPosition.Unknown;
            Assert.That(unit.visitorPresent, Is.True);
            Assert.That(TeamChemistry.Effective(battle, unit).contact, Is.EqualTo(contact + 5));
            unit.slot = -1;
            Assert.That(TeamChemistry.Effective(battle, unit).contact, Is.EqualTo(contact));
            Assert.That(reload.GetPlayer(id).stats.contact, Is.EqualTo(contact));
        }

        [Test]
        public void BreakthroughClearsProtectionBeforeDamageAndConsumesTwoAp()
        {
            var battle = Battle(); var actor = battle.friendlies.First(u => u.player.role == PlayerRole.Batter && u.IsField);
            var target = battle.enemies.First(u => u.IsField && u.slot < 3); target.shield = 70;
            if (!actor.player.equipped.Contains(SkillId.Breakthrough)) actor.player.equipped.Add(SkillId.Breakthrough);
            Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId = actor.Id, skill = SkillId.Breakthrough, targetId = target.Id }, out string error), Is.True, error);
            BattleEngine.FillWait(battle); BattleEngine.BeginResolution(battle, out _); BattleEngine.Step(battle);
            Assert.That(target.shield, Is.Zero); Assert.That(actor.supportActions, Is.EqualTo(1));
            Assert.That(actor.damageDealt, Is.GreaterThan(0)); Assert.That(battle.ap, Is.EqualTo(1));
        }

        [Test]
        public void PickoffCanWeakenAnAnnouncedFrontAttackerForOneAp()
        {
            var battle = Battle(); var actor = battle.friendlies.First(u => u.player.role == PlayerRole.Pitcher && u.IsField);
            var target = battle.enemies.First(u => u.IsField && u.slot < 3);
            Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId = actor.Id, skill = SkillId.Pickoff, targetId = target.Id }, out string error), Is.True, error);
            BattleEngine.FillWait(battle); BattleEngine.BeginResolution(battle, out _); BattleEngine.Step(battle);
            Assert.That(target.weak, Is.EqualTo(35)); Assert.That(battle.ap, Is.EqualTo(2));
        }

        [Test]
        public void CoverCreditsOnlyDamageActuallyPreventedAndPersistsAfterJson()
        {
            var battle = Battle(); var actor = battle.friendlies.First(u => u.player.role == PlayerRole.Batter && u.IsField);
            var target = battle.friendlies.First(u => u.player.role == PlayerRole.Pitcher && u.IsField);
            actor.player.equipped.Add(SkillId.Cover);
            battle.enemyPlans.Clear();
            var attacker = battle.enemies.First(u => u.player.role == PlayerRole.Pitcher && u.IsField);
            battle.enemyPlans.Add(new BattleAction { actorId = attacker.Id, skill = SkillId.Attack, targetSlot = target.slot, targetFriendly = true });
            Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId = actor.Id, skill = SkillId.Cover, targetId = target.Id }, out _), Is.True);
            ResolveRound(battle);
            Assert.That(actor.preventedDamage, Is.GreaterThan(0)); Assert.That(actor.supportActions, Is.EqualTo(1));
            var copy = JsonUtility.FromJson<BattleState>(JsonUtility.ToJson(battle));
            Assert.That(BattleEngine.Find(copy, actor.Id).preventedDamage, Is.EqualTo(actor.preventedDamage));
        }

        [Test]
        public void DispelAcceptsWeakOnlyAllyAndRemovesAllDebuffs()
        {
            var battle = Battle(); var actor = battle.friendlies.First(u => u.player.role == PlayerRole.Pitcher && u.IsField);
            var target = battle.friendlies[0]; target.weak = 35;
            Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId = actor.Id, skill = SkillId.Dispel, targetId = target.Id }, out _), Is.True);
            BattleEngine.FillWait(battle); BattleEngine.BeginResolution(battle, out _); BattleEngine.Step(battle);
            Assert.That(target.weak, Is.Zero); Assert.That(actor.supportActions, Is.EqualTo(1));
        }

        [TestCase("fortress")]
        [TestCase("slugger")]
        [TestCase("relay")]
        public void SchoolLevelChangesCompositionAndAdvancedPlansStayWithinBudget(string schoolId)
        {
            var game = Game(); var school = game.GetSchool(schoolId); school.level = 1;
            var basic = game.CreateMatchSpec(schoolId, true); Assert.That(basic.enemies.Count, Is.EqualTo(4));
            game.CompleteMatch(basic.id, false, basic.allies.Select(p => p.id));
            school.level = 3;
            var battle = Battle(game, schoolId); Assert.That(battle.enemies.Count(u => u.IsField), Is.EqualTo(5));
            battle.enemyAp = 6;
            for (int round = 1; round <= 6; round++)
            {
                battle.round = round; BattleEngine.RefreshEnemyPlans(battle);
                Assert.That(battle.enemyPlans.Sum(p => p.Cost), Is.LessThanOrEqualTo(6));
                Assert.That(battle.enemyPlans.Select(p => p.actorId).Distinct().Count(), Is.EqualTo(battle.enemyPlans.Count));
                Assert.That(battle.enemyPlans.All(p => p.targetId == null), Is.True, "Telegraphs remain slot-based.");
            }
            var wounded = battle.enemies.First(u => u.IsField); wounded.hp = 1;
            BattleEngine.RefreshEnemyPlans(battle);
            Assert.That(battle.enemyPlans.Any(a => a.actorId == wounded.Id && a.skill == SkillId.Swap), Is.True);
        }

        [Test]
        public void LegacyMigrationPreservesProgressAndAssignsPositionsWithoutRandomRolls()
        {
            var game = Game(); var state = game.State; state.version = 1;
            foreach (var p in state.roster) { p.position = FieldPosition.Unknown; p.developmentVersion = 0; p.career = null; p.trainingTraits = null; }
            state.cheerAlumniId = "old-cheer"; state.domesticAlumniIds[0] = "old-sponsor";
            int random = state.randomState, funds = state.funds;
            var loaded = new CampaignEngine(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state)));
            Assert.That(loaded.State.randomState, Is.EqualTo(random)); Assert.That(loaded.State.funds, Is.EqualTo(funds));
            Assert.That(loaded.State.version, Is.EqualTo(2));
            Assert.That(loaded.State.roster.All(p => p.position != FieldPosition.Unknown && p.career != null), Is.True);
            Assert.That(loaded.State.cheerAlumniId, Is.Null); Assert.That(loaded.State.domesticAlumniIds.All(string.IsNullOrEmpty), Is.True);
            Assert.That(loaded.ValidateRoster(out _), Is.True);
        }
    }
}
