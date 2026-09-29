using System;
using System.Collections.Generic;

namespace Dugout
{
    /// <summary>Deterministic, serializable battle rules. All commands are validated again at execution.</summary>
    public static partial class BattleEngine
    {
        public static BattleState Create(IList<PlayerData> field, IList<PlayerData> bench,
            IList<PlayerData> opponents, SchoolStyle style, int maxZones = 2, int seed = 7, int enemyLevel = 1)
        {
            string error;
            if (!ValidateRoster(field, bench, out error)) throw new ArgumentException(error);
            if (opponents == null || opponents.Count < 5 || opponents.Count > 7)
                throw new ArgumentException("상대는 출전 3~5명과 벤치 2명으로 구성해야 합니다.");
            var s = new BattleState { style = style, enemyLevel = Math.Max(1, enemyLevel), maxZones = Math.Max(1, maxZones), randomState = seed == 0 ? 7 : seed };
            var ids = new HashSet<string>();
            foreach (var p in field) { AddUnique(ids, p); s.friendlies.Add(Snapshot(p, true)); }
            Deploy(s.friendlies);
            foreach (var p in bench) { AddUnique(ids, p); s.friendlies.Add(Snapshot(p, true)); }
            foreach (var u in s.friendlies) s.initialFriendlySlots.Add(u.slot);
            SetEnemies(s, opponents);
            foreach (var u in s.enemies) AddUnique(ids, u.player);
            AddLog(s, "경기 시작 · AP 3 · 각 출전 선수에게 명령을 지정하세요.");
            AnnounceEnemies(s);
            return s;
        }

        public static bool ValidateRoster(IList<PlayerData> field, IList<PlayerData> bench, out string error)
        {
            error = "";
            if (field == null || field.Count < 3 || field.Count > 5) return Fail("출전 선수는 3~5명이어야 합니다.", out error);
            if (bench == null || bench.Count != 2) return Fail("벤치 선수는 정확히 2명이어야 합니다.", out error);
            bool batter = false, pitcher = false;
            var ids = new HashSet<string>();
            foreach (var p in field)
            {
                if (p == null || string.IsNullOrEmpty(p.id) || !ids.Add(p.id)) return Fail("중복되거나 유효하지 않은 선수가 있습니다.", out error);
                batter |= p.role == PlayerRole.Batter; pitcher |= p.role == PlayerRole.Pitcher;
            }
            foreach (var p in bench)
                if (p == null || string.IsNullOrEmpty(p.id) || !ids.Add(p.id)) return Fail("벤치 선수가 중복됩니다.", out error);
            if (!batter || !pitcher) return Fail("최초 출전에는 타자와 투수가 각각 1명 이상 필요합니다.", out error);
            return true;
        }

        public static BattleUnit Find(BattleState s, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var u in s.friendlies) if (u.Id == id) return u;
            foreach (var u in s.enemies) if (u.Id == id) return u;
            return null;
        }

        public static int ReservedAp(BattleState s)
        {
            int total = 0;
            foreach (var a in s.plans) total += a.Cost;
            return total;
        }
        public static int AvailableAp(BattleState s) => s.ap - ReservedAp(s);

        public static bool Plan(BattleState s, BattleAction action, out string error)
        {
            if (s.phase != BattlePhase.Planning) return Fail("명령은 계획 단계에서만 변경할 수 있습니다.", out error);
            if (action == null) return Fail("명령이 없습니다.", out error);
            var actor = Find(s, action.actorId);
            if (actor == null || !actor.friendly) return Fail("아군 출전 선수를 선택하세요.", out error);
            int replacing = s.plans.FindIndex(a => a.actorId == action.actorId);
            int reserved = ReservedAp(s) - (replacing >= 0 ? s.plans[replacing].Cost : 0);
            if (reserved + action.Cost > s.ap) return Fail("예약 가능한 AP가 부족합니다.", out error);
            foreach (var existing in s.plans)
            {
                if (existing.actorId == action.actorId) continue;
                if (existing.partnerId == action.actorId || (!string.IsNullOrEmpty(action.partnerId) &&
                    (existing.actorId == action.partnerId || existing.partnerId == action.partnerId)))
                    return Fail("연계 참여 선수도 자신의 행동 1회를 사용합니다. 기존 명령을 먼저 해제하세요.", out error);
            }
            if (!Validate(s, action, out error)) return false;
            var copy = CopyAction(action);
            if (replacing >= 0) s.plans[replacing] = copy; else s.plans.Add(copy);
            return true;
        }

        public static bool RemovePlan(BattleState s, string actorId)
        {
            if (s.phase != BattlePhase.Planning) return false;
            return s.plans.RemoveAll(a => a.actorId == actorId || a.partnerId == actorId) > 0;
        }

        public static bool Reorder(BattleState s, int from, int to)
        {
            if (s.phase != BattlePhase.Planning || from < 0 || to < 0 || from >= s.plans.Count || to >= s.plans.Count) return false;
            var a = s.plans[from]; s.plans.RemoveAt(from); s.plans.Insert(to, a); return true;
        }

        public static void FillWait(BattleState s)
        {
            if (s.phase != BattlePhase.Planning) return;
            foreach (var u in s.friendlies)
                if (Ready(s, u) && !s.plans.Exists(a => a.actorId == u.Id || a.partnerId == u.Id))
                { string error; Plan(s, new BattleAction { actorId = u.Id, skill = SkillId.Wait }, out error); }
        }

        public static bool Cheer(BattleState s, out string error)
        {
            s.cheerAvailable = s.cheerPlanned = false;
            return Fail("졸업생의 경기 지원은 종료되었습니다.", out error);
        }

        public static bool BeginResolution(BattleState s, out string error)
        {
            error = "";
            if (s.phase != BattlePhase.Planning) return Fail("현재 계획 단계가 아닙니다.", out error);
            if (ReservedAp(s) > s.ap) return Fail("예약 AP가 현재 AP를 초과합니다.", out error);
            foreach (var u in s.friendlies)
                if (Ready(s, u) && !s.plans.Exists(a => a.actorId == u.Id || a.partnerId == u.Id))
                    return Fail(u.Name + "의 명령을 지정하세요. 대기도 행동입니다.", out error);
            s.friendlyCursor = s.enemyCursor = 0; s.cheerfulStartResolved = false;
            s.phase = BattlePhase.FriendlyResolution; return true;
        }

        public static bool Validate(BattleState s, BattleAction a, out string error)
        {
            error = "";
            if (a == null) return Fail("명령이 없습니다.", out error);
            var actor = Find(s, a.actorId);
            if (!Ready(s, actor) || s.acted.Contains(a.actorId)) return Fail("이 선수는 현재 행동할 수 없습니다.", out error);
            if (!Enum.IsDefined(typeof(SkillId), a.skill)) return Fail("알 수 없는 기술입니다.", out error);
            if ((int)a.skill > (int)SkillId.Wait && (actor.player.equipped == null || !actor.player.equipped.Contains(a.skill)))
                return Fail("장착하지 않은 기술입니다.", out error);
            if (a.skill != SkillId.Combo && !string.IsNullOrEmpty(a.partnerId)) return Fail("연계 기술에만 참여 선수를 지정할 수 있습니다.", out error);
            if (a.skill == SkillId.Wait || a.skill == SkillId.Defend) return true;
            if (a.skill == SkillId.Move)
            {
                if (a.targetSlot < 0 || a.targetSlot > 5 || At(s, actor.friendly, a.targetSlot) != null)
                    return Fail("이동할 아군 빈칸을 선택하세요.", out error);
                return true;
            }
            if (a.skill == SkillId.Swap)
            {
                var bench = Find(s, a.benchId);
                if (bench == null || bench.friendly != actor.friendly || !bench.IsBench)
                    return Fail("아직 투입하지 않은 벤치 선수를 선택하세요.", out error);
                foreach (var plan in s.plans)
                    if (actor.friendly && plan.actorId != actor.Id && plan.skill == SkillId.Swap && plan.benchId == a.benchId)
                        return Fail("그 벤치 선수는 다른 교체에 예약되어 있습니다.", out error);
                return true;
            }
            var target = ResolveTarget(s, actor, a);
            if (target == null || !target.IsField) return Fail("대상이 사라져 명령이 취소됩니다. AP는 소비하지 않습니다.", out error);
            if (a.skill == SkillId.Cover)
                return target.friendly == actor.friendly || Fail("엄호는 아군을 대상으로 합니다.", out error);
            if (a.skill == SkillId.Dispel)
            {
                if (target.friendly == actor.friendly) return target.marks > 0 || target.weak > 0 || Fail("해제할 아군 표식·약화가 없습니다.", out error);
                return target.shield > 0 || Fail("해제할 적 보호 효과가 없습니다.", out error);
            }
            if (target.friendly == actor.friendly) return Fail("공격 대상은 상대 선수여야 합니다.", out error);
            if (a.skill == SkillId.Combo)
            {
                var partner = Find(s, a.partnerId);
                if (!Ready(s, partner) || partner.friendly != actor.friendly || partner.Id == actor.Id ||
                    partner.player.role == actor.player.role || s.acted.Contains(partner.Id))
                    return Fail("아직 행동하지 않은 타자·투수 한 쌍이 필요합니다.", out error);
                if (actor.player.comboPartners == null || !actor.player.comboPartners.Contains(partner.Id))
                    return Fail("함께 합동 훈련으로 연계를 습득한 파트너가 필요합니다.", out error);
                var batter = actor.player.role == PlayerRole.Batter ? actor : partner;
                if (!InMeleeRange(s, batter, target)) return Fail("연계 타자가 전열에 있고 적 전열(없으면 후열)에 닿아야 합니다.", out error);
                return true;
            }
            if (a.skill == SkillId.Strikeout && target.marks < 2) return Fail("삼진에는 대상의 표식 2개가 필요합니다.", out error);
            bool melee = actor.player.role == PlayerRole.Batter || a.skill == SkillId.Single || a.skill == SkillId.Double || a.skill == SkillId.HomeRun;
            if (melee && !InMeleeRange(s, actor, target)) return Fail("타자는 전열에서 적 전열을 공격합니다. 적 전열이 비면 후열에 닿습니다.", out error);
            return true;
        }

        public static List<BattleUnit> PossibleTargets(BattleState s, string actorId, SkillId skill)
        {
            var result = new List<BattleUnit>(); var actor = Find(s, actorId);
            if (actor == null) return result;
            foreach (var list in new[] { s.friendlies, s.enemies })
                foreach (var u in list)
                {
                    if (!u.IsField) continue;
                    var a = new BattleAction { actorId = actorId, skill = skill, targetId = u.Id };
                    if (skill == SkillId.Combo)
                    {
                        foreach (var partner in actor.friendly ? s.friendlies : s.enemies)
                        {
                            a.partnerId = partner.Id; string comboError;
                            if (Validate(s, a, out comboError)) { result.Add(u); break; }
                        }
                    }
                    else { string error; if (Validate(s, a, out error)) result.Add(u); }
                }
            return result;
        }

        /// <summary>Resolves at most one command. Replacement and victory phases deliberately pause execution.</summary>
        public static bool Step(BattleState s)
        {
            if (s.phase == BattlePhase.FriendlyResolution)
            {
                if (!s.cheerfulStartResolved)
                {
                    s.cheerfulStartResolved = true;
                    s.cheerPlanned = s.cheerAvailable = false;
                }
                if (s.friendlyCursor < s.plans.Count)
                {
                    Execute(s, s.plans[s.friendlyCursor++]); AfterAction(s); return true;
                }
                EndPhase(s, true);
                s.phase = BattlePhase.EnemyResolution;
                StartPhase(s, false);
                return true;
            }
            if (s.phase == BattlePhase.EnemyResolution)
            {
                if (s.enemyCursor < s.enemyPlans.Count)
                {
                    Execute(s, s.enemyPlans[s.enemyCursor++]); AfterAction(s); return true;
                }
                EndPhase(s, false);
                s.round++; s.ap = Math.Min(6, s.ap + 3); s.enemyAp = Math.Min(6, s.enemyAp + 3);
                s.plans.Clear(); s.acted.Clear(); s.friendlyCursor = s.enemyCursor = 0;
                s.phase = BattlePhase.Planning; StartPhase(s, true); AnnounceEnemies(s);
                AddLog(s, "라운드 " + s.round + " · AP " + s.ap + " · 상대 AP " + s.enemyAp);
                return true;
            }
            return false;
        }

        public static bool Substitute(BattleState s, string benchId, int slot, out string error)
        {
            error = "";
            if (s.phase != BattlePhase.Replacement || !s.pendingReplacementSlots.Contains(slot)) return Fail("현재 교체가 필요한 칸이 아닙니다.", out error);
            var u = Find(s, benchId);
            if (u == null || !u.friendly || !u.IsBench) return Fail("투입 가능한 아군 벤치 선수를 선택하세요.", out error);
            if (At(s, true, slot) != null) return Fail("이미 선수가 있는 칸입니다.", out error);
            Enter(s, u, slot); s.pendingReplacementSlots.Remove(slot);
            AddLog(s, u.Name + " 긴급 투입 · 다음 라운드부터 행동.");
            if (!HasBench(s.friendlies)) s.pendingReplacementSlots.Clear();
            if (s.pendingReplacementSlots.Count == 0) { s.phase = s.resumePhase; CheckOutcome(s); }
            return true;
        }

        public static bool NextZone(BattleState s, IList<PlayerData> opponents, out string error)
        {
            error = "";
            if (s.phase != BattlePhase.ZoneWon) return Fail("아직 다음 구역으로 이동할 수 없습니다.", out error);
            if (opponents == null || opponents.Count < 5 || opponents.Count > 7) return Fail("다음 구역 상대 편성이 올바르지 않습니다.", out error);
            foreach (var u in s.enemies) if (u.participated && !s.enemyParticipants.Contains(u.Id)) s.enemyParticipants.Add(u.Id);
            s.zone++; s.round = 1; s.ap = s.enemyAp = 3;
            s.plans.Clear(); s.enemyPlans.Clear(); s.acted.Clear(); s.pendingReplacementSlots.Clear();
            s.cheerPlanned = false; s.friendlyCursor = s.enemyCursor = 0;
            var deployed = new List<BattleUnit>();
            foreach (var u in s.friendlies) { ClearStatus(u); u.readyRound = 1; if (u.IsField) deployed.Add(u); }
            Deploy(deployed); SetEnemies(s, opponents);
            s.phase = BattlePhase.Planning; s.winner = ""; AnnounceEnemies(s);
            AddLog(s, "구역 " + s.zone + " 진입 · HP·아웃·교체 현황 유지, AP 3으로 초기화.");
            return true;
        }

        private static void Execute(BattleState s, BattleAction a)
        {
            var actor = Find(s, a.actorId); string error;
            if (!Validate(s, a, out error))
            {
                if (actor != null && actor.IsField) s.acted.Add(actor.Id);
                if (a.skill == SkillId.Combo && Find(s, a.partnerId) != null) s.acted.Add(a.partnerId);
                AddLog(s, (actor == null ? "선수" : actor.Name) + " · " + error); return;
            }
            int ap = actor.friendly ? s.ap : s.enemyAp;
            if (ap < a.Cost) { s.acted.Add(actor.Id); AddLog(s, actor.Name + " · AP 부족으로 취소."); return; }
            if (actor.friendly) s.ap -= a.Cost; else s.enemyAp -= a.Cost;
            s.acted.Add(actor.Id);
            AddLog(s, actor.Name + " → " + SkillBook.Name(a.skill) + (a.Cost > 0 ? " (AP " + a.Cost + ")" : ""));
            if (a.skill == SkillId.Wait) return;
            if (a.skill == SkillId.Move) { actor.slot = a.targetSlot; return; }
            int defense = TeamChemistry.Effective(s, actor).defense;
            int protectionBonus = (actor.player.trait == "철벽" ? 5 : 0) + (PlayerDevelopment.Has(actor.player, TrainingTrait.Guardian) ? 5 : 0);
            var tuning = DugoutBalance.Current;
            if (a.skill == SkillId.Defend) { Protect(s, actor, (int)Math.Round(Math.Min(tuning.defendCap, tuning.defendBase + defense / Math.Max(1, tuning.defendDefenseDivisor) + protectionBonus) * actor.ConditionMultiplier), actor.Id); return; }
            if (a.skill == SkillId.Swap)
            {
                var incoming = Find(s, a.benchId); int slot = actor.slot;
                actor.retired = true; actor.slot = -1; ClearStatus(actor); Enter(s, incoming, slot);
                AddLog(s, actor.Name + " 퇴장 · " + incoming.Name + " 투입, 다음 라운드 행동."); return;
            }
            var target = ResolveTarget(s, actor, a);
            if (a.skill == SkillId.Cover) { Protect(s, target, (int)Math.Round(Math.Min(tuning.coverCap, tuning.coverBase + defense / Math.Max(1, tuning.coverDefenseDivisor) + protectionBonus) * actor.ConditionMultiplier), actor.Id); return; }
            if (a.skill == SkillId.Dispel)
            {
                if (target.friendly == actor.friendly) { target.marks = 0; target.weak = 0; }
                else { target.shield = 0; target.shieldSourceId = null; }
                actor.supportActions++;
                return;
            }
            int attackPenalty = actor.weak;
            if (a.skill == SkillId.Combo)
            {
                var partner = Find(s, a.partnerId); s.acted.Add(partner.Id);
                var bat = actor.player.role == PlayerRole.Batter ? actor : partner;
                var pitch = actor.player.role == PlayerRole.Pitcher ? actor : partner;
                float raw = tuning.Skill(SkillId.Combo).Damage(TeamChemistry.Effective(s, bat).power, TeamChemistry.Effective(s, pitch).velocity, TeamChemistry.Effective(s, pitch).breaking) * Math.Min(bat.ConditionMultiplier, pitch.ConditionMultiplier);
                partner.supportActions++;
                Hit(s, bat, target, raw, 95, Math.Max(attackPenalty, partner.weak));
                actor.weak = partner.weak = 0; return;
            }
            var stats = TeamChemistry.Effective(s, actor);
            float power = stats.power, velocity = stats.velocity, breaking = stats.breaking;
            int accuracy = actor.player.role == PlayerRole.Batter ? Clamp((int)(55 + stats.contact * .5f), 60, 98) : 98;
            if (PlayerDevelopment.Has(actor.player, TrainingTrait.Precision)) accuracy = Math.Min(99, accuracy + 5);
            float damage = actor.player.role == PlayerRole.Batter ? tuning.batterBase + power * tuning.batterPower : tuning.pitcherBase + velocity * tuning.pitcherVelocity;
            var skillTuning = tuning.Skill(a.skill);
            if (skillTuning != null) { damage = skillTuning.Damage(power, velocity, breaking); accuracy = Clamp(accuracy + skillTuning.accuracyBonus, 60, 99); }
            switch (a.skill)
            {
                case SkillId.Strikeout: target.marks -= 2; break;
                case SkillId.Breakthrough:
                    if (target.shield > 0) { target.shield = 0; target.shieldSourceId = null; actor.supportActions++; AddLog(s, target.Name + " 보호 돌파!"); }
                    break;
            }
            damage *= actor.ConditionMultiplier;
            if (actor.player.role == PlayerRole.Pitcher && PlayerDevelopment.Has(actor.player, TrainingTrait.PowerPitch) || actor.player.role == PlayerRole.Batter && PlayerDevelopment.Has(actor.player, TrainingTrait.Slugger)) damage *= 1.08f;
            if (actor.player.trait == "해결사" && (actor.friendly ? s.enemies : s.friendlies).FindAll(u => u.IsField).Count <= 2) damage *= 1.1f;
            if (a.skill == SkillId.HomeRun)
            {
                var targets = new List<BattleUnit>(); bool front = HasFront(s, !actor.friendly);
                foreach (var u in actor.friendly ? s.enemies : s.friendlies)
                    if (u.IsField && (front ? u.slot < 3 : u.slot >= 3)) targets.Add(u);
                foreach (var u in targets) Hit(s, actor, u, damage, accuracy, attackPenalty);
            }
            else
            {
                bool hit = Hit(s, actor, target, damage, accuracy, attackPenalty);
                if (a.skill == SkillId.Double && target.Alive) Hit(s, actor, target, damage, accuracy, attackPenalty);
                if (hit && target.Alive)
                {
                    int control = PlayerDevelopment.Has(actor.player, TrainingTrait.Control) ? 1 : 0;
                    if (a.skill == SkillId.Fastball || a.skill == SkillId.Curveball) { target.marks = Math.Min(2, target.marks + 1); target.markExpires = s.round + (actor.player.trait == "제구왕" ? 2 : 1) + control; actor.supportActions++; }
                    if (a.skill == SkillId.Curveball || a.skill == SkillId.Pickoff) { target.weak = a.skill == SkillId.Curveball ? 25 : 35; target.weak += control * 5; target.weakExpires = s.round + 1; if (a.skill == SkillId.Pickoff) actor.supportActions++; }
                }
            }
            actor.weak = 0;
        }

        private static bool Hit(BattleState s, BattleUnit actor, BattleUnit target, float raw, int accuracy, int penalty)
        {
            if (Roll(s, 100) >= accuracy) { AddLog(s, target.Name + " 회피!"); return false; }
            float armor = TeamChemistry.Effective(s, target).defense;
            float unshielded = raw * (100 - penalty) / 100f * 100f / (100f + armor);
            int damage = Math.Max(1, (int)Math.Round(unshielded * (100 - target.shield) / 100f));
            var protector = Find(s, target.shieldSourceId);
            if (target.shield > 0 && protector != null)
            {
                int prevented = Math.Max(0, Math.Min(target.hp, (int)Math.Round(unshielded)) - Math.Min(target.hp, damage));
                protector.preventedDamage += prevented;
                if (prevented > 0) { protector.supportActions++; AddLog(s, protector.Name + " 보호로 피해 " + prevented + " 경감"); }
            }
            actor.damageDealt += Math.Min(target.hp, damage);
            target.shield = 0; target.shieldSourceId = null; target.hp = Math.Max(0, target.hp - damage);
            if (target.hp == 0) actor.knockouts++;
            AddLog(s, target.Name + " −" + damage + " HP" + (target.hp == 0 ? " · 아웃!" : ""));
            return true;
        }

        private static void AfterAction(BattleState s)
        {
            foreach (var list in new[] { s.friendlies, s.enemies })
                foreach (var u in list)
                {
                    if (u.hp > 0 || u.knockedOut || u.retired) continue;
                    int slot = u.slot; u.knockedOut = true; u.slot = -1; ClearStatus(u);
                    if (slot < 0) continue;
                    if (u.friendly)
                    {
                        if (HasBench(s.friendlies) && !s.pendingReplacementSlots.Contains(slot)) s.pendingReplacementSlots.Add(slot);
                    }
                    else
                    {
                        var bench = s.enemies.Find(x => x.IsBench);
                        if (bench != null) { Enter(s, bench, slot); AddLog(s, "상대 " + bench.Name + " 교체 투입 · 다음 라운드 행동."); }
                    }
                }
            if (s.pendingReplacementSlots.Count > 0)
            { s.resumePhase = s.phase; s.phase = BattlePhase.Replacement; return; }
            CheckOutcome(s);
        }

        private static void CheckOutcome(BattleState s)
        {
            bool friendly = s.friendlies.Exists(u => u.IsField), enemy = s.enemies.Exists(u => u.IsField);
            if (!friendly && !HasBench(s.friendlies)) { s.phase = BattlePhase.Lost; s.winner = "enemy"; AddLog(s, "경기 종료 · 패배"); }
            else if (!enemy && !HasBench(s.enemies))
            {
                s.phase = s.zone >= s.maxZones ? BattlePhase.Won : BattlePhase.ZoneWon;
                s.winner = s.phase == BattlePhase.Won ? "friendly" : "";
                AddLog(s, s.phase == BattlePhase.Won ? "경기 종료 · 승리!" : "구역 승리 · 다음 구역으로 이동하세요.");
            }
        }

        private static void AnnounceBasicEnemies(BattleState s)
        {
            s.enemyPlans.Clear(); int budget = s.enemyAp;
            var targets = s.friendlies.FindAll(u => u.IsField);
            if (targets.Count == 0) return;
            var ordered = new List<BattleUnit>(s.enemies);
            if (s.style == SchoolStyle.Relay) ordered.Sort((a, b) => b.player.role.CompareTo(a.player.role));
            foreach (var u in ordered)
            {
                if (!Ready(s, u)) continue;
                var target = targets[(s.round + u.slot) % targets.Count];
                if (u.player.role == PlayerRole.Batter && HasFront(s, true)) target = targets.Find(t => t.slot < 3) ?? target;
                var a = new BattleAction { actorId = u.Id, skill = SkillId.Attack, targetSlot = target.slot, targetFriendly = true };
                if (u.player.role == PlayerRole.Batter && u.slot >= 3)
                {
                    int empty = EmptyFront(s, false);
                    if (empty >= 0) { a.skill = SkillId.Move; a.targetSlot = empty; a.targetFriendly = false; }
                    else a.skill = SkillId.Defend;
                }
                else if (s.style == SchoolStyle.Fortress)
                {
                    if (u.player.role == PlayerRole.Batter && (s.round + u.slot) % 2 != 0 && HasSkill(u, SkillId.Cover) && budget >= SkillBook.Cost(SkillId.Cover))
                    {
                        var protectedPitcher = s.enemies.Find(e => e.IsField && e.player.role == PlayerRole.Pitcher);
                        if (protectedPitcher != null) { a.skill = SkillId.Cover; a.targetSlot = protectedPitcher.slot; a.targetFriendly = false; }
                        else a.skill = SkillId.Defend;
                    }
                    else if ((s.round + u.slot) % 2 == 0) a.skill = SkillId.Defend;
                    else if (u.player.role == PlayerRole.Pitcher) a.skill = HasSkill(u, SkillId.Curveball) && budget >= SkillBook.Cost(SkillId.Curveball) ? SkillId.Curveball : SkillId.Attack;
                    else a.skill = HasSkill(u, SkillId.Single) && budget >= SkillBook.Cost(SkillId.Single) ? SkillId.Single : SkillId.Attack;
                }
                else if (s.style == SchoolStyle.Slugger)
                {
                    if (u.player.role == PlayerRole.Batter)
                    {
                        if (HasSkill(u, SkillId.HomeRun) && budget >= SkillBook.Cost(SkillId.HomeRun)) a.skill = SkillId.HomeRun;
                        else if (s.round % 2 == 1 && HasSkill(u, SkillId.HomeRun)) a.skill = SkillId.Defend;
                        else if (HasSkill(u, SkillId.Double) && budget >= SkillBook.Cost(SkillId.Double)) a.skill = SkillId.Double;
                    }
                    else if (s.round % 2 == 0 && HasSkill(u, SkillId.Fastball) && budget >= SkillBook.Cost(SkillId.Fastball)) a.skill = SkillId.Fastball;
                }
                else
                {
                    target = targets.Find(t => t.marks >= 2) ?? targets.Find(t => t.marks > 0) ?? targets[(s.round - 1) % targets.Count];
                    if (u.player.role == PlayerRole.Batter && HasFront(s, true)) target = targets.Find(t => t.slot < 3) ?? target;
                    a.targetSlot = target.slot;
                    if (u.player.role == PlayerRole.Pitcher)
                    {
                        if (target.marks >= 2 && HasSkill(u, SkillId.Strikeout) && budget >= SkillBook.Cost(SkillId.Strikeout)) a.skill = SkillId.Strikeout;
                        else if (HasSkill(u, SkillId.Fastball) && budget >= SkillBook.Cost(SkillId.Fastball)) a.skill = SkillId.Fastball;
                    }
                    else if (HasSkill(u, SkillId.Single) && budget >= SkillBook.Cost(SkillId.Single)) a.skill = SkillId.Single;
                }
                if (a.Cost > budget) a.skill = SkillId.Defend;
                budget -= a.Cost; s.enemyPlans.Add(a);
            }
        }

        public static void RefreshEnemyPlans(BattleState s)
        {
            if (s.phase == BattlePhase.Planning) AnnounceEnemies(s);
        }

        private static bool HasSkill(BattleUnit u, SkillId skill) => u.player.equipped != null && u.player.equipped.Contains(skill);
        private static bool HasBattery(BattleState s, bool friendly)
        {
            var units = friendly ? s.friendlies : s.enemies;
            return units.Exists(u => u.IsField && u.player.tag == "배터리" && u.player.role == PlayerRole.Batter) &&
                units.Exists(u => u.IsField && u.player.tag == "배터리" && u.player.role == PlayerRole.Pitcher);
        }
        private static bool Ready(BattleState s, BattleUnit u) => u != null && u.IsField && u.readyRound <= s.round;
        private static bool HasBench(List<BattleUnit> units) => units.Exists(u => u.IsBench);
        private static bool HasFront(BattleState s, bool friendly) => (friendly ? s.friendlies : s.enemies).Exists(u => u.IsField && u.slot < 3);
        private static int EmptyFront(BattleState s, bool friendly) { for (int i = 0; i < 3; i++) if (At(s, friendly, i) == null) return i; return -1; }
        private static BattleUnit At(BattleState s, bool friendly, int slot) => (friendly ? s.friendlies : s.enemies).Find(u => u.IsField && u.slot == slot);
        private static BattleUnit ResolveTarget(BattleState s, BattleUnit actor, BattleAction a)
        { return !string.IsNullOrEmpty(a.targetId) ? Find(s, a.targetId) : a.targetSlot >= 0 ? At(s, a.targetFriendly, a.targetSlot) : null; }
        // Three files across each row are in horizontal reach. A batter must stand in front and can reach
        // either the opposing front row, or the opposing back row only after the entire front is empty.
        private static bool InMeleeRange(BattleState s, BattleUnit actor, BattleUnit target)
        { return actor.slot >= 0 && actor.slot < 3 && target.friendly != actor.friendly && (target.slot < 3 || !HasFront(s, target.friendly)); }
        private static void Protect(BattleState s, BattleUnit u, int amount, string source) { if (amount >= u.shield) { u.shield = amount; u.shieldSourceId = source; } u.shieldExpires = s.round + 1; }
        private static void Enter(BattleState s, BattleUnit u, int slot) { ClearStatus(u); u.slot = slot; u.readyRound = s.round + 1; u.participated = true; }
        private static void ClearStatus(BattleUnit u) { u.marks = u.markExpires = u.weak = u.weakExpires = u.shield = u.shieldExpires = 0; u.shieldSourceId = null; }
        private static void StartPhase(BattleState s, bool friendly)
        { foreach (var u in friendly ? s.friendlies : s.enemies) if (u.shieldExpires <= s.round) u.shield = 0; }
        private static void EndPhase(BattleState s, bool friendly)
        {
            foreach (var u in friendly ? s.enemies : s.friendlies)
            {
                if (u.markExpires <= s.round) u.marks = 0;
                if (u.weakExpires <= s.round) u.weak = 0;
            }
        }
        private static void SetEnemies(BattleState s, IList<PlayerData> opponents)
        {
            s.enemies.Clear(); int fields = opponents.Count - 2;
            for (int i = 0; i < fields; i++) s.enemies.Add(Snapshot(opponents[i], false));
            Deploy(s.enemies);
            for (int i = fields; i < opponents.Count; i++) s.enemies.Add(Snapshot(opponents[i], false));
        }
        private static void Deploy(List<BattleUnit> units)
        {
            var taken = new bool[6];
            foreach (var u in units)
            {
                int desired = u.player.role == PlayerRole.Batter ? 0 : 3;
                int slot = -1;
                for (int i = desired; i < desired + 3; i++) if (!taken[i]) { slot = i; break; }
                if (slot < 0) for (int i = 0; i < 6; i++) if (!taken[i]) { slot = i; break; }
                u.slot = slot; if (slot >= 0) { taken[slot] = true; u.participated = true; }
            }
        }
        private static BattleUnit Snapshot(PlayerData p, bool friendly)
        {
            var copy = MatchFlow.CopyPlayer(p);
            int hp = Math.Max(1, p.stats.hp + (PlayerDevelopment.Has(p, TrainingTrait.Durable) ? 15 : 0));
            return new BattleUnit { player = copy, hp = hp, maxHp = hp, friendly = friendly, visitorPresent = friendly && p.visitorInvited && p.visitorThisWeek };
        }
        private static BattleAction CopyAction(BattleAction a) => new BattleAction { actorId = a.actorId, targetId = a.targetId, benchId = a.benchId, partnerId = a.partnerId, skill = a.skill, targetSlot = a.targetSlot, targetFriendly = a.targetFriendly };
        private static void AddUnique(HashSet<string> ids, PlayerData p) { if (p == null || string.IsNullOrEmpty(p.id) || !ids.Add(p.id)) throw new ArgumentException("선수 ID가 중복되거나 비어 있습니다."); }
        private static bool Fail(string message, out string error) { error = message; return false; }
        private static int Clamp(int n, int min, int max) => Math.Max(min, Math.Min(max, n));
        private static int Roll(BattleState s, int max)
        { unchecked { s.randomState = s.randomState * 1664525 + 1013904223; } return (int)((uint)s.randomState % (uint)max); }
        private static void AddLog(BattleState s, string line) { s.log.Add(line); if (s.log.Count > 150) s.log.RemoveAt(0); }
    }
}
