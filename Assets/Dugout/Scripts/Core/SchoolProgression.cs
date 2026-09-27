using System;
using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    public sealed partial class CampaignEngine
    {
        public bool HasFeature(SchoolFeature feature) => State.unlocks.Any(u => u.feature == feature);

        void NormalizeProgression()
        {
            bool migrating = State.version < 2;
            if (State.pendingMatch != null && string.IsNullOrEmpty(State.pendingMatch.id)) State.pendingMatch = null;
            if (State.unlocks == null) State.unlocks = new List<SchoolUnlock>();
            foreach (var roster in new[] { State.roster, State.scoutCandidates }.Concat(State.schools.Select(s => s.roster)))
            {
                int batterIndex = 0, pitcherIndex = 0;
                foreach (var p in roster)
                {
                    PlayerDevelopment.Normalize(p, p.role == PlayerRole.Batter ? batterIndex++ : pitcherIndex++);
                    var skill = p.role == PlayerRole.Batter ? SkillId.Breakthrough : SkillId.Pickoff;
                    Learn(p, skill);
                    if (migrating && p.equipped.Count < 4 && !p.equipped.Contains(skill)) p.equipped.Add(skill);
                }
            }
            State.cheerAlumniId = null; State.domesticAlumniIds = new string[2];
            foreach (var a in State.alumni)
            {
                PlayerDevelopment.Normalize(a.player); a.player.graduated = true; a.player.captain = false;
                a.player.visitorInvited = a.player.visitorThisWeek = false;
                if (a.unlocked == null) a.unlocked = new List<SchoolFeature>();
                State.roster.RemoveAll(p => p.id == a.player.id);
                if (migrating) UnlockGraduation(a);
            }
            foreach (var school in State.schools)
            {
                if (school.level < 1) school.level = 1;
                if (school.name == "연계고") school.name = "균형고";
            }
            if (State.pendingMatch != null)
            {
                var match = State.pendingMatch;
                match.cheerBonus = 0;
                if (match.schoolLevel < 1) match.schoolLevel = GetSchool(match.schoolId)?.level ?? 1;
                if (match.visitorIds == null) match.visitorIds = new List<string>();
                var copies = match.allies.Concat(match.allyBench).Concat(match.enemies).Concat(match.enemyBench)
                    .Concat(match.groups.SelectMany(g => g.players));
                foreach (var p in copies)
                {
                    var source = State.roster.Concat(State.schools.SelectMany(s => s.roster)).FirstOrDefault(x => x.id == p.id);
                    if (p.position == FieldPosition.Unknown && source != null) p.position = source.position;
                    PlayerDevelopment.Normalize(p);
                }
            }
            if (migrating && string.IsNullOrEmpty(State.romanceEventPlayerId))
                State.romanceEventPlayerId = State.roster.FirstOrDefault(p => IsEligible(p) && !p.romanceResolved)?.id;
            State.version = 2;
        }

        void Graduate(PlayerData player)
        {
            player.graduated = true; player.captain = false;
            player.visitorThisWeek = player.visitorInvited = false;
            var archive = new AlumniData { player = player, graduatedYear = State.year };
            State.alumni.Add(archive); State.roster.Remove(player);
            UnlockGraduation(archive);
            State.relationships.RemoveAll(r => r.a == player.id || r.b == player.id);
            foreach (var p in State.roster) p.comboPartners.Remove(player.id);
            if (State.romanceEventPlayerId == player.id) State.romanceEventPlayerId = null;
        }

        void UnlockGraduation(AlumniData archive)
        {
            foreach (var feature in PlayerDevelopment.GraduationFeatures(archive.player))
            {
                if (HasFeature(feature)) continue;
                State.unlocks.Add(new SchoolUnlock { feature = feature, graduateId = archive.player.id,
                    graduateName = archive.player.name, year = archive.graduatedYear });
                archive.unlocked.Add(feature);
                Note(archive.player.name + "의 졸업 성과 · 학교 기능 발견: " + PlayerDevelopment.FeatureName(feature));
            }
        }

        void RecordPerformance(MatchSpec match, HashSet<string> appeared, bool won, IEnumerable<BattleUnit> performance)
        {
            var rows = performance == null ? new List<BattleUnit>() : performance.Where(u => u.friendly && u.participated)
                .GroupBy(u => u.Id).Select(g => g.First()).ToList();
            foreach (var p in State.roster.Where(p => appeared.Contains(p.id)))
            {
                var row = rows.FirstOrDefault(u => u.Id == p.id);
                if (row != null)
                {
                    p.career.damage += Math.Max(0, row.damageDealt); p.career.prevented += Math.Max(0, row.preventedDamage);
                    p.career.support += Math.Max(0, row.supportActions); p.career.knockouts += Math.Max(0, row.knockouts);
                }
                if (!won) continue;
                p.career.wins++;
                if (!match.friendly) p.career.officialWins++;
                if (!match.friendly && State.week == 6) p.career.championships++;
            }
        }

        public bool ResolveRomance(bool invite)
        {
            if (!CanEdit()) return false;
            var p = GetPlayer(State.romanceEventPlayerId);
            if (!IsEligible(p) || p.romanceResolved) return Fail("현재 선택할 관계 이벤트가 없습니다.");
            p.romanceResolved = true; p.partnerName = new[] { "지은", "서우", "하린", "유진" }[Next(4)];
            p.visitorInvited = invite; p.visitorThisWeek = invite;
            State.romanceEventPlayerId = null;
            return Note(p.name + "의 연애 소식 · " + (invite ? p.partnerName + "이(가) 이번 주 경기를 관람합니다. 실제 출전 시 컨택·수비 +5." : "조용히 축하했습니다. 경기 관람 보너스는 없습니다."));
        }

        void ScheduleRelationships()
        {
            foreach (var p in State.roster)
            {
                p.visitorThisWeek = IsEligible(p) && p.visitorInvited && Next(100) < 40;
                if (p.visitorThisWeek) Note(p.name + "의 연인 " + p.partnerName + " · 이번 주 경기 관람 예정 (컨택·수비 +5)");
            }
            if (!IsEligible(GetPlayer(State.romanceEventPlayerId))) State.romanceEventPlayerId = null;
            if (string.IsNullOrEmpty(State.romanceEventPlayerId))
            {
                var candidates = EligibleRoster().Where(p => !p.romanceResolved).ToList();
                if (candidates.Count > 0 && Next(100) < 35) State.romanceEventPlayerId = candidates[Next(candidates.Count)].id;
            }
        }
    }
}
