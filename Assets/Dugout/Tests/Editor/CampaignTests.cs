using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Dugout.Tests
{
    public sealed class CampaignTests
    {
        private CampaignEngine NewCampaign(int seed = 2026) => new CampaignEngine(CampaignEngine.NewGame(seed));

        private void SpendPreparation(CampaignEngine game)
        {
            while (game.State.slots > 0) Assert.That(game.Rest(), Is.True, game.LastMessage);
        }

        private void FinishWeek(CampaignEngine game, bool win = true)
        {
            SpendPreparation(game);
            if (game.HasScheduledMatch)
            {
                var match = game.CreateMatchSpec(game.ScheduledSchoolId, false);
                Assert.That(match, Is.Not.Null, game.LastMessage);
                Assert.That(game.CompleteMatch(match.id, win, match.allies.Select(p => p.id)), Is.True);
                game.DeclineTransfer();
            }
            Assert.That(game.AdvanceWeek(), Is.True, game.LastMessage);
        }

        [Test]
        public void NewGame_HasValidMixedFieldAndExactlyTwoBench()
        {
            var game = NewCampaign();
            Assert.That(game.State.roster.Count, Is.EqualTo(9));
            Assert.That(game.ValidateRoster(out string reason), Is.True, reason);
            Assert.That(game.State.fieldIds.Count(id => !string.IsNullOrEmpty(id)), Is.EqualTo(4));
            Assert.That(game.State.benchIds.Count, Is.EqualTo(2));
            Assert.That(game.State.roster.Any(p => p.learned.Count > 4 && p.equipped.Count == 4), Is.True);
            Assert.That(game.State.roster.All(p => !p.learned.Contains(SkillId.Combo)), Is.True);
        }

        [Test]
        public void PreparationSlots_BlockUnboundedFriendliesAndPrematureCalendar()
        {
            var game = NewCampaign();
            Assert.That(game.AdvanceWeek(), Is.False);
            for (int i = 0; i < 3; i++)
            {
                var match = game.CreateMatchSpec("fortress", true);
                Assert.That(match, Is.Not.Null);
                Assert.That(game.CompleteMatch(match.id, false, new string[0]), Is.True);
            }
            Assert.That(game.State.slots, Is.Zero);
            Assert.That(game.CreateMatchSpec("fortress", true), Is.Null);
            Assert.That(game.Rest(), Is.False);
            Assert.That(game.AdvanceWeek(), Is.True);
            Assert.That(game.State.week, Is.EqualTo(2));
            Assert.That(game.CreateMatchSpec(game.ScheduledSchoolId, false), Is.Null, "Must finish prep before the scheduled match.");
            SpendPreparation(game);
            Assert.That(game.AdvanceWeek(), Is.False, "A scheduled match cannot be skipped.");
        }

        [Test]
        public void ResultRewards_AreExactlyOnce_AndOnlyUsedBenchPaysCondition()
        {
            var game = NewCampaign();
            var match = game.CreateMatchSpec("fortress", true);
            var used = match.allyBench[0]; var unused = match.allyBench[1];
            int usedBefore = used.condition, unusedBefore = unused.condition;
            Assert.That(game.CompleteMatch(match.id, true, new[] { used.id, "unregistered-id" }), Is.True);
            Assert.That(used.condition, Is.EqualTo(usedBefore - 15));
            Assert.That(unused.condition, Is.EqualTo(unusedBefore));
            Assert.That(match.allies.All(p => p.condition == 85 && p.appearances == 1), Is.True);
            Assert.That(unused.xp, Is.GreaterThan(0));
            int funds = game.State.funds, materials = game.State.materials, xp = used.xp;
            Assert.That(game.CompleteMatch(match.id, true, new[] { used.id }), Is.False);
            Assert.That(game.State.funds, Is.EqualTo(funds));
            Assert.That(game.State.materials, Is.EqualTo(materials));
            Assert.That(used.xp, Is.EqualTo(xp));
        }

        [Test]
        public void RetirementAndGraduation_ApplyToBothSchools_AndPreserveEnoughPlayers()
        {
            var game = NewCampaign();
            var seniorIds = game.State.roster.Where(p => p.year == 3).Select(p => p.id).ToList();
            string originalCaptain = game.State.roster.First(p => p.captain).id;
            var enemySeniors = game.State.schools.SelectMany(s => s.roster).Where(p => p.year == 3).Select(p => p.id).ToList();
            for (int i = 0; i < 6; i++) FinishWeek(game);
            Assert.That(game.State.semester, Is.EqualTo(2));
            Assert.That(game.State.roster.Count, Is.GreaterThanOrEqualTo(13));
            Assert.That(seniorIds.All(id => !game.IsEligible(game.GetPlayer(id))), Is.True);
            Assert.That(game.SetBench(seniorIds[0], 0), Is.False);
            Assert.That(game.SetField(seniorIds[0], 2), Is.False);
            Assert.That(game.ValidateRoster(out string reason), Is.True, reason);
            var friendly = game.CreateMatchSpec("fortress", true);
            Assert.That(friendly.allies.Concat(friendly.allyBench).All(game.IsEligible), Is.True);
            Assert.That(friendly.enemies.Concat(friendly.enemyBench).All(game.IsEligible), Is.True);
            Assert.That(game.CompleteMatch(friendly.id, false, new string[0]), Is.True);
            for (int i = 0; i < 6; i++) FinishWeek(game);
            Assert.That(game.State.year, Is.EqualTo(2));
            Assert.That(game.State.semester, Is.EqualTo(1));
            Assert.That(seniorIds.All(id => game.GetPlayer(id) == null), Is.True);
            Assert.That(game.State.alumni.Count, Is.EqualTo(seniorIds.Count));
            Assert.That(game.State.alumni.Find(a => a.player.id == originalCaptain).player.graduated, Is.True);
            Assert.That(game.IsEligible(game.State.alumni[0].player), Is.False);
            Assert.That(game.State.schools.SelectMany(s => s.roster).Any(p => enemySeniors.Contains(p.id)), Is.False);
            Assert.That(game.ValidateRoster(out reason), Is.True, reason);
        }

        [Test]
        public void TransferPity_RemovesActualPersistentOpponentAndNeverDuplicates()
        {
            var game = NewCampaign();
            var school = game.GetSchool("fortress");
            school.transferFailures = 4;
            var match = game.CreateMatchSpec(school.id, true);
            Assert.That(game.CompleteMatch(match.id, true, new string[0]), Is.True);
            Assert.That(game.State.pendingTransferIds.Count, Is.EqualTo(1));
            string id = game.State.pendingTransferIds[0];
            var source = school.roster.Find(p => p.id == id);
            Assert.That(game.AcceptTransfer(id), Is.True);
            Assert.That(game.GetPlayer(id), Is.SameAs(source));
            Assert.That(school.roster.Any(p => p.id == id), Is.False);
            Assert.That(source.origin, Is.EqualTo(school.name));
            Assert.That(game.AcceptTransfer(id), Is.False);
            Assert.That(game.State.roster.Count(p => p.id == id), Is.EqualTo(1));
            var next = game.CreateMatchSpec(school.id, true);
            Assert.That(next.enemies.Concat(next.enemyBench).Any(p => p.id == id), Is.False);
        }

        [Test]
        public void JsonRoundTrip_PreservesPendingMatchRandomStateAndEnemyGeneration()
        {
            var game = NewCampaign();
            var match = game.CreateMatchSpec("relay", true);
            var ids = game.State.schools.SelectMany(s => s.roster).Select(p => p.id).ToArray();
            int random = game.State.randomState;
            var saved = JsonUtility.ToJson(game.State);
            var loaded = new CampaignEngine(JsonUtility.FromJson<CampaignState>(saved));
            Assert.That(loaded.State.pendingMatch.id, Is.EqualTo(match.id));
            Assert.That(loaded.State.randomState, Is.EqualTo(random));
            Assert.That(loaded.State.schools.SelectMany(s => s.roster).Select(p => p.id), Is.EqualTo(ids));
            Assert.That(loaded.CompleteMatch(match.id, true, match.allies.Select(p => p.id)), Is.True);
            Assert.That(loaded.State.pendingMatch, Is.Null);
            Assert.That(loaded.CompleteMatch(match.id, true, new string[0]), Is.False);
        }

        [Test]
        public void AlumniSupportIsDisabledAndNeverProvidesPassiveFunds()
        {
            var game = NewCampaign();
            var sponsorA = game.State.roster[0]; var sponsorB = game.State.roster[1];
            game.State.alumni.Add(new AlumniData { player = sponsorA, role = AlumniRole.Sponsor });
            game.State.alumni.Add(new AlumniData { player = sponsorB, role = AlumniRole.Sponsor });
            Assert.That(game.SelectSupport(sponsorA.id, "domestic0"), Is.False);
            Assert.That(game.SelectSupport(sponsorB.id, "domestic1"), Is.False);
            Assert.That(game.Rest(), Is.True);
            Assert.That(game.SelectSupport(null, "domestic0"), Is.False);
            Assert.That(game.SetAlumniRole(sponsorA.id, AlumniRole.Cheer), Is.False);
            SpendPreparation(game);
            int funds = game.State.funds;
            Assert.That(game.AdvanceWeek(), Is.True);
            Assert.That(game.State.funds, Is.EqualTo(funds), "Graduates cannot provide weekly support.");
            Assert.That(game.AdvanceWeek(), Is.False);
            Assert.That(game.State.funds, Is.EqualTo(funds));
            Assert.That(game.SelectSupport(null, "domestic0"), Is.False);
        }

        [Test]
        public void JointTraining_UnlocksComboAfterThreeSessions_WithoutAutoEquipping()
        {
            var game = NewCampaign();
            var batter = game.State.roster.First(p => p.role == PlayerRole.Batter);
            var pitcher = game.State.roster.First(p => p.role == PlayerRole.Pitcher);
            for (int i = 0; i < 3; i++) Assert.That(game.JointTrain(batter.id, pitcher.id), Is.True);
            Assert.That(batter.learned, Does.Contain(SkillId.Combo));
            Assert.That(pitcher.learned, Does.Contain(SkillId.Combo));
            Assert.That(batter.equipped.Contains(SkillId.Combo), Is.False);
            Assert.That(batter.condition, Is.EqualTo(70));
            Assert.That(game.SetEquipped(batter.id, new List<SkillId> { SkillId.Combo }), Is.True);
            Assert.That(game.SetEquipped(batter.id, new List<SkillId> { SkillId.Fastball }), Is.False);
            Assert.That(game.SetEquipped(batter.id, new List<SkillId> { SkillId.Single, SkillId.Double, SkillId.HomeRun, SkillId.Cover, SkillId.Dispel }), Is.False);
        }

        [Test]
        public void JuniorPromise_RequiresActualParticipation_NotBenchRegistration()
        {
            var game = NewCampaign();
            var junior = game.GetPlayer(game.State.benchIds[0]);
            Assert.That(junior.year, Is.LessThan(3));
            Assert.That(game.PromiseJunior(junior.id), Is.True);
            var match = game.CreateMatchSpec("slugger", true);
            Assert.That(game.CompleteMatch(match.id, false, match.allies.Select(p => p.id)), Is.True);
            Assert.That(junior.xp, Is.EqualTo(10), "Unused bench receives participation share only, not the promise reward.");
            Assert.That(game.State.promisedPlayerId, Is.Null);
            Assert.That(game.PromiseJunior(junior.id), Is.False, "The semester event cannot be farmed.");
        }
    }
}
