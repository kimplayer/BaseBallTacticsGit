using System;
using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    // Prototype proposals from v0.4: six weeks/semester, two league wins qualify,
    // 20% transfer chance with fifth-win pity, all second-semester seniors retire.
    // All generated rosters and random state persist; opening a screen never rerolls.
    public sealed partial class CampaignEngine
    {
        public CampaignState State { get; private set; }
        public string LastMessage { get; private set; }
        public static int TrainingCost => DugoutBalance.Current.trainingCost;
        public static int ScoutCost => DugoutBalance.Current.scoutCost;
        public CampaignEngine(CampaignState state)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            NormalizeProgression();
            LastMessage = State.news.Count > 0 ? State.news[0] : "이번 주 일정을 준비하세요.";
        }

        public static CampaignState NewGame(int seed = 2026)
        {
            var state = new CampaignState { seed = seed, randomState = seed == 0 ? 2026 : seed };
            var game = new CampaignEngine(state);
            string[] names = { "강태오", "윤서진", "이도현", "한지우", "박민준", "정하람", "최시온", "오유찬", "임건우" };
            PlayerRole[] roles = { PlayerRole.Batter, PlayerRole.Batter, PlayerRole.Pitcher, PlayerRole.Batter, PlayerRole.Batter, PlayerRole.Pitcher, PlayerRole.Batter, PlayerRole.Batter, PlayerRole.Batter };
            int[] years = { 3, 2, 3, 1, 2, 1, 1, 2, 1 };
            for (int i = 0; i < names.Length; i++) state.roster.Add(game.MakePlayer(names[i], roles[i], years[i], "한울고", SchoolStyle.Relay, i));
            int positionIndex = 0;
            foreach (var player in state.roster.Where(p => p.role == PlayerRole.Batter)) player.position = PlayerDevelopment.BatterPositions[positionIndex++];
            state.roster[0].captain = true;
            state.captainHistoryIds.Add(state.roster[0].id);
            game.AutoLineup();
            game.AddSchool("fortress", "철벽고", SchoolStyle.Fortress, "타자가 호수비로 에이스를 보호합니다. 전술 해제·표식 분산·투구 집중으로 공략하세요.");
            game.AddSchool("slugger", "강타고", SchoolStyle.Slugger, "AP를 모아 전열 홈런을 예고합니다. 전열 이동과 기본 방어로 큰 타격에 대비하세요.");
            game.AddSchool("relay", "균형고", SchoolStyle.Relay, "전황에 따라 엄호·표식·집중 공격을 연결합니다. 보호를 돌파하거나 위협적인 공격을 견제하세요.");
            game.RefreshScouts();
            state.romanceEventPlayerId = state.roster[1].id;
            game.Note("한울고 야구부에 오신 것을 환영합니다. 준비 활동은 주 3회, 정규 리그는 2·3·4주에 열립니다.");
            return state;
        }

        public string TournamentName => State.semester == 1 ? "선수배" : "대통령배";
        public string ScheduledSchoolId
        {
            get
            {
                if (State.week >= 2 && State.week <= 4) return State.schools[(State.week - 2) % State.schools.Count].id;
                if (State.week == 5 && State.leagueWins >= 2) return State.schools[(State.year + State.semester) % State.schools.Count].id;
                if (State.week == 6 && State.semifinalWon) return State.schools[(State.year + State.semester + 1) % State.schools.Count].id;
                return null;
            }
        }
        public bool HasScheduledMatch => ScheduledSchoolId != null && !State.scheduledMatchCompleted;
        public string CalendarTitle
        {
            get
            {
                string school = ScheduledSchoolId == null ? null : GetSchool(ScheduledSchoolId).name;
                if (school == null) return State.week >= 5 ? "비진출 / 자유 육성 주간" : "개막 준비 주간";
                string kind = State.week <= 4 ? "주말리그" : TournamentName + (State.week == 5 ? " 준결승" : " 결승");
                return kind + " · " + school + (State.scheduledMatchCompleted ? " · 경기 완료" : "");
            }
        }

        public PlayerData GetPlayer(string id) => State.roster.Find(p => p.id == id);
        public SchoolData GetSchool(string id) => State.schools.Find(s => s.id == id);
        public bool IsEligible(PlayerData player) => player != null && !player.graduated && player.year >= 1 && player.year <= 3 && !(State.semester == 2 && player.year == 3);
        public List<PlayerData> EligibleRoster() => State.roster.Where(IsEligible).ToList();

        public bool Train(string playerId, TrainingStat stat, bool advanced = false)
        {
            var player = GetPlayer(playerId);
            if (!CanPrepare()) return false;
            if (!IsEligible(player)) return Fail("훈련할 현역 출전 선수를 선택하세요.");
            if (!Enum.IsDefined(typeof(TrainingStat), stat)) return Fail("훈련 능력치를 선택하세요.");
            if (advanced && !HasFeature(PlayerDevelopment.TrainingFacility(stat))) return Fail("해당 전문 훈련 시설이 아직 잠겨 있습니다. 학교 성장에서 졸업 조건을 확인하세요.");
            var tuning = DugoutBalance.Current;
            int cost = Math.Max(0, advanced ? tuning.advancedTrainingCost : TrainingCost), materials = Math.Max(0, advanced ? tuning.advancedTrainingMaterials : tuning.trainingMaterials);
            if (State.funds < cost || State.materials < materials) return Fail("훈련에는 운영비 " + cost + "과 재료 " + materials + "이 필요합니다.");
            BeginActivity(); State.funds -= cost; State.materials -= materials;
            int increase = Math.Max(0, stat == TrainingStat.HP ? tuning.hpGrowth : tuning.statGrowth);
            if (player.aptitude == stat) increase += stat == TrainingStat.HP ? 2 : 1;
            if (advanced) increase += Math.Max(0, stat == TrainingStat.HP ? tuning.advancedHpGrowth : tuning.advancedStatGrowth);
            int chance = PlayerDevelopment.TraitChance(player, stat);
            player.trainingCounts[(int)stat]++;
            var trait = (TrainingTrait)(int)stat;
            bool gained = !player.trainingTraits.Contains(trait) && Next(100) < chance;
            if (gained) player.trainingTraits.Add(trait);
            AddStat(player.stats, stat, increase);
            GainXp(player, Math.Max(0, tuning.trainingXp));
            player.condition = Math.Max(0, player.condition - Math.Max(0, tuning.trainingConditionCost));
            return Note(player.name + (advanced ? " 전문" : " 개인") + " 훈련 · " + StatName(stat) + " +" + increase + " · 경험치 +" + tuning.trainingXp + " · 컨디션 -" + tuning.trainingConditionCost + (gained ? " · 새 특성: " + PlayerDevelopment.TraitName(trait) : ""));
        }

        public bool JointTrain(string firstId, string secondId)
        {
            if (!CanPrepare()) return false;
            var a = GetPlayer(firstId); var b = GetPlayer(secondId);
            if (!IsEligible(a) || !IsEligible(b) || a == b) return Fail("서로 다른 현역 출전 선수 두 명을 선택하세요.");
            int cost = Math.Max(0, DugoutBalance.Current.jointTrainingCost), conditionCost = Math.Max(0, DugoutBalance.Current.trainingConditionCost);
            if (State.funds < cost) return Fail("합동 훈련에는 운영비 " + cost + "이 필요합니다.");
            BeginActivity(); State.funds -= cost;
            a.condition = Math.Max(0, a.condition - conditionCost); b.condition = Math.Max(0, b.condition - conditionCost);
            var relationship = GetRelationship(a.id, b.id, true);
            relationship.trainingCount++;
            relationship.level = Math.Min(3, relationship.trainingCount);
            int xp = State.roster.Any(p => p.captain && IsEligible(p)) ? 23 : 20;
            if (HasFeature(SchoolFeature.TacticalLab)) { xp += 10; a.stats.defense += 2; b.stats.defense += 2; }
            GainXp(a, xp); GainXp(b, xp);
            if (relationship.trainingCount >= 3 && a.role != b.role)
            {
                Learn(a, SkillId.Combo); Learn(b, SkillId.Combo);
                if (!a.comboPartners.Contains(b.id)) a.comboPartners.Add(b.id);
                if (!b.comboPartners.Contains(a.id)) b.comboPartners.Add(a.id);
                return Note(a.name + " · " + b.name + " 배터리 연계 습득! 장착 기술에서 선택하면 두 선수의 행동으로 사용할 수 있습니다.");
            }
            return Note(a.name + " · " + b.name + " 합동 훈련 · 관계 " + relationship.level + "/3 · 컨디션 각각 -" + conditionCost);
        }

        public bool Analyze(string schoolId)
        {
            if (!CanPrepare()) return false;
            var school = GetSchool(schoolId);
            if (school == null) return Fail("분석할 학교를 선택하세요.");
            if (school.analyzedYear == State.year && school.analyzedSemester == State.semester && school.analyzedWeek == State.week) return Fail("이번 주에 이미 분석한 학교입니다.");
            BeginActivity();
            school.analyzedYear = State.year; school.analyzedSemester = State.semester; school.analyzedWeek = State.week;
            return Note(school.name + " 분석 완료 · " + school.tactic + " 대기 선수 기술도 학교 정보에서 확인하세요.");
        }

        public bool Scout(string candidateId)
        {
            if (!CanPrepare()) return false;
            var player = State.scoutCandidates.Find(p => p.id == candidateId);
            if (player == null || !IsEligible(player)) return Fail("영입 가능한 후보를 선택하세요.");
            bool regional = player.origin == "광역 스카우트";
            if (regional && !HasFeature(SchoolFeature.RegionalScouting)) return Fail("광역 스카우트가 잠겨 있습니다.");
            int cost = Math.Max(0, regional ? DugoutBalance.Current.regionalScoutCost : ScoutCost);
            if (State.funds < cost) return Fail("스카우트에는 운영비 " + cost + "이 필요합니다.");
            BeginActivity(); State.funds -= cost;
            State.scoutCandidates.Remove(player); State.roster.Add(player);
            return Note(player.name + " 영입 · " + player.year + "학년 " + player.RoleName + " · 운영비 -" + cost);
        }

        public bool Rest() => Rest(State.roster.OrderBy(p => p.condition).Take(3).Select(p => p.id));
        public bool Rest(IEnumerable<string> playerIds)
        {
            if (!CanPrepare()) return false;
            var ids = playerIds == null ? new List<string>() : playerIds.Distinct().ToList();
            if (ids.Count < 1 || ids.Count > 3 || ids.Any(id => GetPlayer(id) == null)) return Fail("휴식할 선수를 1~3명 선택하세요.");
            BeginActivity();
            int recovery = Math.Max(0, HasFeature(SchoolFeature.RecoveryRoom) ? DugoutBalance.Current.recoveryRoomRecovery : DugoutBalance.Current.restRecovery);
            foreach (string id in ids) GetPlayer(id).condition = Math.Min(100, GetPlayer(id).condition + recovery);
            return Note(string.Join(" · ", ids.Select(id => GetPlayer(id).name)) + " 휴식 · 컨디션 +" + recovery + " (최대 100)");
        }

        public bool SetField(string playerId, int slot)
        {
            if (!CanEdit()) return false;
            if (slot < 0 || slot > 5) return Fail("배치 칸은 0~5입니다.");
            if (string.IsNullOrEmpty(playerId)) { State.fieldIds[slot] = null; return Note("필드 배치를 해제했습니다."); }
            var player = GetPlayer(playerId);
            if (!IsEligible(player)) return Fail("해당 선수는 이번 학기에 출전할 수 없습니다.");
            if (State.fieldIds.Count(id => !string.IsNullOrEmpty(id)) >= 5 && string.IsNullOrEmpty(State.fieldIds[slot]) && !State.fieldIds.Contains(playerId)) return Fail("필드는 최대 5명입니다.");
            RemoveFromLineup(playerId); State.fieldIds[slot] = playerId;
            return Note(player.name + " · " + (slot < 3 ? "전열" : "후열") + " 배치");
        }

        public bool SetBench(string playerId, int benchIndex)
        {
            if (!CanEdit()) return false;
            if (benchIndex < 0 || benchIndex > 1) return Fail("대기 칸은 0~1입니다.");
            while (State.benchIds.Count < 2) State.benchIds.Add(null);
            if (string.IsNullOrEmpty(playerId)) { State.benchIds[benchIndex] = null; return Note("대기 배치를 해제했습니다."); }
            var player = GetPlayer(playerId);
            if (!IsEligible(player)) return Fail("해당 선수는 이번 학기 대기 명단에 등록할 수 없습니다.");
            RemoveFromLineup(playerId); State.benchIds[benchIndex] = playerId;
            return Note(player.name + " 대기 선수 등록");
        }

        public bool SetCaptain(string playerId)
        {
            if (!CanEdit()) return false;
            var player = GetPlayer(playerId);
            if (!IsEligible(player)) return Fail("현역 적격 선수만 주장이 될 수 있습니다.");
            foreach (var p in State.roster) p.captain = p == player;
            if (!State.captainHistoryIds.Contains(playerId)) State.captainHistoryIds.Add(playerId);
            return Note(player.name + " 주장 선출 · 합동 훈련 경험치 +3");
        }

        public bool SetEquipped(string playerId, List<SkillId> skills)
        {
            if (!CanEdit()) return false;
            var player = GetPlayer(playerId);
            if (player == null || skills == null) return Fail("선수와 기술을 선택하세요.");
            if (skills.Count > 4 || skills.Distinct().Count() != skills.Count) return Fail("서로 다른 특수 기술을 최대 4개 장착할 수 있습니다.");
            if (skills.Any(skill => !player.learned.Contains(skill) || SkillBook.Cost(skill) == 0 || !RoleAllows(player, skill))) return Fail("습득한 적격 특수 기술만 장착할 수 있습니다.");
            player.equipped = new List<SkillId>(skills);
            return Note(player.name + " 장착 기술 변경 · " + skills.Count + "/4");
        }

        public bool ValidateRoster(out string reason)
        {
            var fields = State.fieldIds.Where(id => !string.IsNullOrEmpty(id)).ToList();
            var bench = State.benchIds.Where(id => !string.IsNullOrEmpty(id)).ToList();
            reason = null;
            if (fields.Count < 3 || fields.Count > 5) reason = "필드에 3~5명을 배치하세요.";
            else if (bench.Count != 2) reason = "대기 선수 2명을 등록하세요.";
            else if (fields.Concat(bench).Distinct().Count() != fields.Count + bench.Count) reason = "한 선수를 중복 등록할 수 없습니다.";
            else if (fields.Concat(bench).Any(id => !IsEligible(GetPlayer(id)))) reason = "출전 불가 선수가 명단에 있습니다.";
            else if (!fields.Any(id => GetPlayer(id).role == PlayerRole.Batter) || !fields.Any(id => GetPlayer(id).role == PlayerRole.Pitcher)) reason = "필드에는 타자와 투수가 각각 최소 1명 필요합니다.";
            return reason == null;
        }

        public MatchSpec CreateMatchSpec(string schoolId, bool friendly)
        {
            if (!CanEdit()) return null;
            var school = GetSchool(schoolId);
            if (school == null) { Fail("상대 학교를 선택하세요."); return null; }
            if (friendly && !CanPrepare()) return null;
            if (!friendly && (State.slots != 0 || !HasScheduledMatch || schoolId != ScheduledSchoolId)) { Fail("준비 슬롯을 모두 사용한 뒤 예정된 정규 경기를 시작하세요."); return null; }
            if (!ValidateRoster(out string reason)) { Fail(reason); return null; }
            if (State.pendingTransferIds.Count > 0) { Fail("지난 경기의 전학 제안을 먼저 수락하거나 거절하세요."); return null; }
            var spec = new MatchSpec
            {
                id = "match-" + State.nextMatchId++, schoolId = school.id, schoolName = school.name,
                style = school.style, friendly = friendly, schoolLevel = school.level,
                title = friendly ? "친선 · " + school.name : CalendarTitle,
                maxZones = friendly || State.week <= 4 ? 1 : State.week == 5 ? 2 : 3,
                analysisBonus = school.analyzedYear == State.year && school.analyzedSemester == State.semester && school.analyzedWeek == State.week ? 1 : 0,
                cheerBonus = 0
            };
            for (int i = 0; i < 6; i++) if (!string.IsNullOrEmpty(State.fieldIds[i])) { spec.allies.Add(GetPlayer(State.fieldIds[i])); spec.allySlots.Add(i); }
            spec.allyBench.AddRange(State.benchIds.Select(GetPlayer));
            EnsureSchoolRoster(school);
            MatchFlow.PrepareGroups(spec, school.roster.Where(IsEligible));
            spec.visitorIds.AddRange(spec.allies.Concat(spec.allyBench).Where(p => p.visitorThisWeek && p.visitorInvited).Select(p => p.id));
            if (friendly) BeginActivity(); else State.supportsLocked = true;
            State.pendingMatch = spec;
            Note(spec.title + " 시작 · " + spec.maxZones + "구역 · 결과 정산은 전체 경기 종료 시 1회");
            return spec;
        }

        public bool CompleteMatch(string matchId, bool won, IEnumerable<string> appearedIds, IEnumerable<string> opponentAppearedIds = null, IEnumerable<BattleUnit> performance = null)
        {
            var match = State.pendingMatch;
            if (match == null || match.id != matchId || State.completedMatchIds.Contains(matchId)) return Fail("이미 정산했거나 진행 중이 아닌 경기입니다.");
            // Starters necessarily appeared. Only actually used substitutes consume condition.
            var registered = new HashSet<string>(match.allies.Concat(match.allyBench).Select(p => p.id));
            var appeared = new HashSet<string>(match.allies.Select(p => p.id));
            if (appearedIds != null) foreach (string id in appearedIds) if (registered.Contains(id)) appeared.Add(id);
            int cost = match.friendly ? 15 : 20;
            int xp = match.friendly ? 30 : 55;
            foreach (string id in registered)
            {
                var player = GetPlayer(id); if (player == null) continue;
                GainXp(player, appeared.Contains(id) ? xp : xp / 3);
                if (appeared.Contains(id)) { player.condition = Math.Max(0, player.condition - cost); player.appearances++; }
            }
            var school = GetSchool(match.schoolId);
            var enemyAppeared = new HashSet<string>(match.enemies.Select(p => p.id));
            if (opponentAppearedIds != null) foreach (string id in opponentAppearedIds) enemyAppeared.Add(id);
            foreach (var player in school.roster.Where(p => enemyAppeared.Contains(p.id))) { player.appearances++; player.condition = Math.Max(0, player.condition - cost); GainXp(player, xp / 2); }
            RecordPerformance(match, appeared, won, performance);
            int reward = match.friendly ? won ? 90 : 40 : won ? 220 * match.maxZones : 100;
            State.funds += reward; State.materials += won ? match.maxZones + 1 : 1;
            if (won) { State.totalWins++; school.wins++; } else { State.totalLosses++; school.losses++; }
            if (!match.friendly)
            {
                State.scheduledMatchCompleted = true;
                if (State.week <= 4) { if (won) State.leagueWins++; else State.leagueLosses++; }
                else if (State.week == 5) State.semifinalWon = won;
                else if (won) { State.championThisSemester = true; State.championships++; }
            }
            foreach (var relationship in State.relationships)
                if (appeared.Contains(relationship.a) && appeared.Contains(relationship.b)) relationship.sharedMatches++;
            if (!string.IsNullOrEmpty(State.promisedPlayerId))
            {
                var promised = GetPlayer(State.promisedPlayerId);
                if (appeared.Contains(State.promisedPlayerId)) { GainXp(promised, 40); Note("후배 출전 약속 달성 · " + promised.name + " 경험치 +40"); }
                else Note("후배 출전 약속 미달성 · 다음에는 실제 필드 투입을 확인하세요.");
                State.promisedPlayerId = null;
            }
            State.completedMatchIds.Add(match.id);
            State.pendingMatch = null;
            Note(match.title + " " + (won ? "승리" : "패배") + " · 운영비 +" + reward + " · 실제 출전자 컨디션 -" + cost);
            if (won) RollTransfer(school);
            return true;
        }

        public bool AcceptTransfer(string playerId)
        {
            if (!CanEdit()) return false;
            if (!State.pendingTransferIds.Contains(playerId)) return Fail("현재 제안된 선수가 아닙니다.");
            var school = GetSchool(State.pendingTransferSchoolId);
            var player = school == null ? null : school.roster.Find(p => p.id == playerId);
            if (!IsEligible(player) || State.roster.Any(p => p.id == playerId)) return Fail("전학 가능한 선수가 아닙니다.");
            school.roster.Remove(player); player.captain = false; State.roster.Add(player);
            State.pendingTransferIds.Clear(); State.pendingTransferSchoolId = null;
            EnsureSchoolRoster(school);
            if (!school.roster.Any(p => IsEligible(p) && p.captain)) school.roster.First(IsEligible).captain = true;
            return Note(player.name + " 전학 수락 · " + school.name + " 현역 명단에서 제외되었습니다.");
        }

        public bool DeclineTransfer()
        {
            if (!CanEdit()) return false;
            State.pendingTransferIds.Clear(); State.pendingTransferSchoolId = null;
            return Note("전학 제안을 거절했습니다.");
        }

        public bool AdvanceWeek()
        {
            if (!CanEdit()) return false;
            if (State.slots > 0) return Fail("남은 준비 슬롯을 먼저 사용하세요. 휴식도 준비 활동입니다.");
            if (HasScheduledMatch) return Fail("이번 주 정규 경기를 먼저 진행하세요.");
            if (State.pendingTransferIds.Count > 0) return Fail("전학 제안을 먼저 수락하거나 거절하세요.");
            // Opponents use their own preparation week to rotate and rest; persistent players are never regenerated here.
            foreach (var school in State.schools) foreach (var player in school.roster) player.condition = Math.Min(100, player.condition + 25);
            State.week++;
            if (State.week > 6) TransitionSemester();
            State.slots = 3; State.supportsLocked = false; State.scheduledMatchCompleted = false;
            RefreshScouts();
            ScheduleRelationships();
            return Note(State.year + "년 " + State.semester + "학기 " + State.week + "주 · " + CalendarTitle);
        }

        public bool SelectSupport(string alumniId, string slot)
        {
            return Fail("졸업 선수의 활동은 종료되었습니다. 성과로 해금된 학교 시설만 이용할 수 있습니다.");
        }

        public bool SetAlumniRole(string alumniId, AlumniRole role)
        {
            return Fail("졸업 선수는 더 이상 역할을 맡지 않습니다.");
        }

        public bool Teach(string alumniId, string playerId, SkillId skill)
        {
            return Fail("졸업 선수의 기술 전수는 없습니다. 현역 선수의 훈련과 성장을 이용하세요.");
        }

        public bool PromiseJunior(string playerId)
        {
            if (!CanEdit()) return false;
            var player = GetPlayer(playerId);
            if (State.mentorEventSeen || !IsEligible(player) || player.year >= 3 || !State.roster.Any(p => p.year == 3) || State.slots == 0 && !HasScheduledMatch) return Fail("현재 후배 육성 약속을 선택할 수 없습니다.");
            State.mentorEventSeen = true; State.promisedPlayerId = playerId;
            return Note("후배 출전 약속 · " + player.name + "을 다음 경기 필드에 실제 투입하면 경험치 +40. 벤치 등록만으로는 달성되지 않습니다.");
        }

        public RelationshipData GetRelationship(string first, string second, bool create = false)
        {
            var relation = State.relationships.Find(r => r.a == first && r.b == second || r.a == second && r.b == first);
            if (relation == null && create) { relation = new RelationshipData { a = first, b = second }; State.relationships.Add(relation); }
            return relation;
        }

        public void AutoLineup()
        {
            if (State.pendingMatch != null) return;
            State.fieldIds = new string[6]; State.benchIds.Clear();
            var eligible = EligibleRoster();
            var batters = eligible.Where(p => p.role == PlayerRole.Batter).Take(2).ToList();
            var pitchers = eligible.Where(p => p.role == PlayerRole.Pitcher).Take(2).ToList();
            for (int i = 0; i < batters.Count; i++) State.fieldIds[i] = batters[i].id;
            for (int i = 0; i < pitchers.Count; i++) State.fieldIds[i + 3] = pitchers[i].id;
            State.benchIds.AddRange(eligible.Where(p => !State.fieldIds.Contains(p.id)).Take(2).Select(p => p.id));
            if (!eligible.Any(p => p.captain) && eligible.Count > 0)
            {
                foreach (var p in State.roster) p.captain = false;
                eligible[0].captain = true;
                if (!State.captainHistoryIds.Contains(eligible[0].id)) State.captainHistoryIds.Add(eligible[0].id);
            }
        }

        public static string StatName(TrainingStat stat)
        {
            switch (stat) { case TrainingStat.HP: return "체력"; case TrainingStat.Contact: return "컨택"; case TrainingStat.Power: return "파워"; case TrainingStat.Defense: return "수비"; case TrainingStat.Velocity: return "구속"; default: return "변화구"; }
        }
        public static string AlumniRoleName(AlumniRole role)
        {
            switch (role) { case AlumniRole.Cheer: return "응원 리더"; case AlumniRole.Mentor: return "수비 멘토"; case AlumniRole.Sponsor: return "후원자"; case AlumniRole.Teacher: return "기술 전수자"; default: return "학교 홍보"; }
        }

        private void TransitionSemester()
        {
            State.week = 1;
            if (State.semester == 1)
            {
                State.semester = 2;
                AddFreshmen(State.roster, "한울고", SchoolStyle.Relay, 4);
                EnsureEligibleTeam(State.roster, "한울고", SchoolStyle.Relay);
                foreach (var school in State.schools) { AddFreshmen(school.roster, school.name, school.style, 4); EnsureSchoolRoster(school); }
                Note("1학기 종료 · 3학년은 모든 경기에서 은퇴합니다. 신입생 4명이 합류했고 명단을 재편했습니다.");
            }
            else
            {
                var seniors = State.roster.Where(p => p.year == 3).ToList();
                foreach (var p in seniors) Graduate(p);
                foreach (var p in State.roster) { p.year++; p.captain = false; }
                foreach (var school in State.schools)
                {
                    school.roster.RemoveAll(p => p.year == 3);
                    foreach (var p in school.roster) { p.year++; p.captain = false; GainXp(p, 40); }
                }
                State.year++; State.semester = 1;
                EnsureEligibleTeam(State.roster, "한울고", SchoolStyle.Relay);
                foreach (var school in State.schools) { EnsureSchoolRoster(school); var captain = school.roster.OrderByDescending(p => p.level).FirstOrDefault(); if (captain != null) captain.captain = true; }
                Note("연말 졸업 · " + string.Join(" · ", seniors.Select(p => p.name)) + " · 재학생과 상대 학교가 함께 진급했습니다.");
            }
            State.leagueWins = 0; State.leagueLosses = 0; State.semifinalWon = false; State.championThisSemester = false;
            State.mentorEventSeen = false; State.promisedPlayerId = null;
            foreach (var school in State.schools) school.level = Math.Min(3, school.level + 1);
            AutoLineup();
        }

        private void RollTransfer(SchoolData school)
        {
            var candidates = school.roster.Where(p => IsEligible(p) && !State.roster.Any(own => own.id == p.id)).ToList();
            if (candidates.Count == 0) { State.materials += 2; Note("적격 전학 후보 없음 · 재료 +2"); return; }
            school.transferFailures++;
            if (school.transferFailures >= 5 || Next(100) < 20)
            {
                school.transferFailures = 0;
                var candidate = candidates[Next(candidates.Count)];
                State.pendingTransferSchoolId = school.id; State.pendingTransferIds.Clear(); State.pendingTransferIds.Add(candidate.id);
                Note("전학 제안 · " + school.name + " " + candidate.name + " (" + candidate.year + "학년 " + candidate.RoleName + ") · 수락 또는 거절을 선택하세요.");
            }
        }

        private void GainXp(PlayerData player, int amount)
        {
            if (player == null) return;
            player.xp += amount;
            while (player.xp >= player.level * 100)
            {
                player.xp -= player.level * 100; player.level++;
                player.stats.hp += 8; player.stats.contact += 2; player.stats.defense += player.tag == "철벽" ? 4 : 2;
                player.stats.power += player.role == PlayerRole.Batter ? 5 : 1;
                player.stats.velocity += player.role == PlayerRole.Pitcher ? 4 : 1;
                player.stats.breaking += player.role == PlayerRole.Pitcher ? 4 : 1;
                if (player.role == PlayerRole.Batter && player.level >= 2) Learn(player, SkillId.Double);
                if (player.role == PlayerRole.Batter && player.level >= 3 && player.stats.power >= 60) Learn(player, SkillId.HomeRun);
                if (player.role == PlayerRole.Pitcher && player.level >= 2) Learn(player, SkillId.Strikeout);
                if (player.role == PlayerRole.Pitcher && player.level >= 2) Learn(player, SkillId.Pickoff);
                if (player.level >= 3) Learn(player, SkillId.Dispel);
            }
        }
        private static void Learn(PlayerData player, SkillId skill) { if (!player.learned.Contains(skill)) player.learned.Add(skill); }
        private static bool RoleAllows(PlayerData p, SkillId s)
        {
            if (s == SkillId.Single || s == SkillId.Double || s == SkillId.HomeRun || s == SkillId.Breakthrough) return p.role == PlayerRole.Batter;
            if (s == SkillId.Fastball || s == SkillId.Curveball || s == SkillId.Strikeout || s == SkillId.Pickoff) return p.role == PlayerRole.Pitcher;
            return true;
        }
        private static void AddStat(PlayerStats s, TrainingStat stat, int amount)
        {
            switch (stat) { case TrainingStat.HP: s.hp += amount; break; case TrainingStat.Contact: s.contact += amount; break; case TrainingStat.Power: s.power += amount; break; case TrainingStat.Defense: s.defense += amount; break; case TrainingStat.Velocity: s.velocity += amount; break; case TrainingStat.Breaking: s.breaking += amount; break; }
        }
        private void AddSchool(string id, string name, SchoolStyle style, string tactic)
        {
            var definition = SchoolCatalog.Current.Find(id);
            if (definition != null) { name = definition.schoolName; style = definition.style; tactic = definition.tactic; }
            var school = new SchoolData { id = id, name = name, style = style, tactic = tactic,
                level = definition == null ? State.schools.Count + 1 : Math.Max(1, Math.Min(3, definition.initialLevel)) };
            for (int i = 0; i < 24; i++) school.roster.Add(MakePlayer(RandomName(), i % 2 == 0 ? PlayerRole.Batter : PlayerRole.Pitcher, i < 2 ? 3 : i < 5 ? 2 : 1, name, style, i / 2));
            school.roster[0].captain = true; State.schools.Add(school);
        }
        private PlayerData MakePlayer(string name, PlayerRole role, int year, string origin, SchoolStyle style, int variant)
        {
            var p = new PlayerData { id = "player-" + State.nextPlayerId++, name = name, role = role, year = year, origin = origin, tag = style == SchoolStyle.Fortress || variant % 3 == 0 ? "철벽" : "배터리", trait = variant % 3 == 0 ? "철벽" : variant % 3 == 1 ? "해결사" : "제구왕" };
            PlayerDevelopment.Normalize(p, variant);
            int maturity = (year - 1) * 4;
            p.stats = new PlayerStats { hp = 108 + Next(23) + maturity * 2, contact = 64 + Next(20), power = (role == PlayerRole.Batter ? 48 : 24) + Next(15) + maturity, defense = 30 + Next(21) + maturity, velocity = (role == PlayerRole.Pitcher ? 49 : 25) + Next(15) + maturity, breaking = (role == PlayerRole.Pitcher ? 45 : 23) + Next(18) + maturity };
            if (style == SchoolStyle.Fortress) { p.stats.defense += 18; p.stats.hp += 12; }
            else if (style == SchoolStyle.Slugger) p.stats.power += 14;
            else p.stats.breaking += 9;
            if (role == PlayerRole.Batter)
            {
                p.learned.AddRange(new[] { SkillId.Single, SkillId.Double, SkillId.HomeRun, SkillId.Cover, SkillId.Dispel, SkillId.Breakthrough });
                p.equipped.AddRange(new[] { SkillId.Single, SkillId.Double, style == SchoolStyle.Slugger ? SkillId.HomeRun : SkillId.Cover, SkillId.Breakthrough });
            }
            else
            {
                p.learned.AddRange(new[] { SkillId.Fastball, SkillId.Curveball, SkillId.Strikeout, SkillId.Pickoff, SkillId.Dispel });
                p.equipped.AddRange(new[] { SkillId.Fastball, SkillId.Curveball, SkillId.Pickoff, SkillId.Dispel });
            }
            if (year == 1)
            {
                p.learned.RemoveAll(s => s == SkillId.Double || s == SkillId.HomeRun || s == SkillId.Strikeout);
                p.equipped.RemoveAll(s => !p.learned.Contains(s));
            }
            return p;
        }
        private void AddFreshmen(List<PlayerData> roster, string origin, SchoolStyle style, int count)
        {
            for (int i = 0; i < count; i++) roster.Add(MakePlayer(RandomName(), i % 2 == 0 ? PlayerRole.Batter : PlayerRole.Pitcher, 1, origin, style, i));
        }
        private void EnsureSchoolRoster(SchoolData school)
        {
            foreach (PlayerRole role in Enum.GetValues(typeof(PlayerRole)))
                while (school.roster.Count(p => IsEligible(p) && p.role == role) < 12)
                    school.roster.Add(MakePlayer(RandomName(), role, 1, school.name, school.style, Next(9)));
        }
        private void EnsureEligibleTeam(List<PlayerData> roster, string origin, SchoolStyle style)
        {
            while (roster.Count(p => IsEligible(p) && p.role == PlayerRole.Batter) < 3) roster.Add(MakePlayer(RandomName(), PlayerRole.Batter, 1, origin, style, Next(9)));
            while (roster.Count(p => IsEligible(p) && p.role == PlayerRole.Pitcher) < 3) roster.Add(MakePlayer(RandomName(), PlayerRole.Pitcher, 1, origin, style, Next(9)));
        }
        private void RefreshScouts()
        {
            State.scoutCandidates.Clear();
            for (int i = 0; i < 3; i++) State.scoutCandidates.Add(MakePlayer(RandomName(), i % 2 == 0 ? PlayerRole.Batter : PlayerRole.Pitcher, 1 + Next(State.semester == 2 ? 2 : 3), "지역 스카우트", (SchoolStyle)Next(3), i));
            State.scoutCandidates[0].position = FieldPosition.ThirdBase;
            if (HasFeature(SchoolFeature.RegionalScouting))
                for (int i = 0; i < 2; i++)
                {
                    var candidate = MakePlayer(RandomName(), (PlayerRole)i, 1, "광역 스카우트", (SchoolStyle)Next(3), Next(8));
                    candidate.stats.contact += 6; candidate.stats.power += 6; candidate.stats.defense += 6;
                    candidate.stats.velocity += 6; candidate.stats.breaking += 6; State.scoutCandidates.Add(candidate);
                }
        }
        private string RandomName()
        {
            string[] last = { "김", "이", "박", "최", "정", "강", "윤", "한", "서", "송", "유", "임" };
            string[] first = { "준서", "도윤", "시우", "하준", "서준", "민재", "지후", "우진", "현우", "태윤", "은호", "지한", "도하", "찬우", "선우", "준혁" };
            return last[Next(last.Length)] + first[Next(first.Length)];
        }
        private int Next(int maximum)
        {
            uint value = unchecked((uint)State.randomState); value ^= value << 13; value ^= value >> 17; value ^= value << 5;
            if (value == 0) value = 2026;
            State.randomState = unchecked((int)value); return (int)(value % (uint)maximum);
        }
        private bool CanEdit() => State.pendingMatch == null || Fail("경기 진행 중에는 준비 설정을 변경할 수 없습니다.");
        private bool CanPrepare() => CanEdit() && (State.slots > 0 || Fail("이번 주 준비 슬롯을 모두 사용했습니다."));
        private void BeginActivity() { State.slots--; State.supportsLocked = true; }
        private void RemoveFromLineup(string id)
        {
            for (int i = 0; i < 6; i++) if (State.fieldIds[i] == id) State.fieldIds[i] = null;
            for (int i = 0; i < State.benchIds.Count; i++) if (State.benchIds[i] == id) State.benchIds[i] = null;
        }
        private bool Fail(string message) { LastMessage = message; return false; }
        private bool Note(string message)
        {
            LastMessage = message; State.news.Insert(0, message);
            if (State.news.Count > 120) State.news.RemoveRange(120, State.news.Count - 120);
            return true;
        }
    }
}
