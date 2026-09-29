using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Dugout
{
    public sealed partial class CanvasApp
    {
        bool IsResolving => Battle != null && (Battle.phase == BattlePhase.FriendlyResolution || Battle.phase == BattlePhase.EnemyResolution);
        public void StartMatch(string schoolId, bool friendly)
        {
            if (Battle != null) return;
            var spec = Campaign.CreateMatchSpec(schoolId, friendly);
            if (spec == null) { Notify(Campaign.LastMessage); return; }
            save.battle = BattleEngine.Create(spec.allies, spec.allyBench, spec.enemies.Concat(spec.enemyBench).ToList(), spec.style, spec.maxZones, State.randomState, spec.schoolLevel);
            save.inBattle = true;
            for (int i = 0; i < spec.allies.Count; i++) Battle.friendlies[i].slot = spec.allySlots[i];
            for (int i = 0; i < spec.enemies.Count; i++) Battle.enemies[i].slot = spec.enemySlots[i];
            foreach (var unit in Battle.friendlies) unit.visitorPresent = spec.visitorIds.Contains(unit.Id);
            BattleEngine.RefreshEnemyPlans(Battle);
            selectedPlayer = Battle.friendlies.First(u => u.IsField).Id; selectedSkill = null;
            CurrentPage = ClubPage.Battle; Persist(); CloseModal(); Render();
        }
        void RenderBattle()
        {
            var view = battleView; bool planning = Battle.phase == BattlePhase.Planning;
            var player = BattleEngine.Find(Battle, selectedPlayer);
            if (player == null || !player.IsField)
            { player = Battle.friendlies.FirstOrDefault(u => u.IsField); selectedPlayer = player?.Id; selectedSkill = null; }
            view.matchTitle.text = "한울고  vs  " + (State.pendingMatch?.schoolName ?? "상대 학교");
            view.phase.text = $"ROUND {Battle.round:00}   구역 {Battle.zone}/{Battle.maxZones}   {PhaseName(Battle.phase)}";
            view.ap.text = $"AP {Battle.ap}/6  · 예약 {BattleEngine.ReservedAp(Battle)}";
            view.selectedPlayer.text = player == null ? "행동할 선수가 없습니다" : player.Name + "의 명령 · " + player.player.PositionName;
            view.commandDescription.text = selectedSkill.HasValue ? SkillBook.Description(selectedSkill.Value) : "① 아군 칸 선택  ② 명령  ③ 대상 칸  ④ 순서 확인 후 실행";
            var chemistry = TeamChemistry.Describe(Battle.friendlies.Where(u => u.IsField).Select(u => u.player));
            view.chemistry.text = "아군 케미: " + (chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry));
            var targets = selectedSkill.HasValue && player != null && selectedSkill != SkillId.Move ? BattleEngine.PossibleTargets(Battle, player.Id, selectedSkill.Value) : null;
            foreach (var slot in view.slots)
            {
                var unit = (slot.enemy ? Battle.enemies : Battle.friendlies).FirstOrDefault(u => u.IsField && u.slot == slot.slot);
                bool target = selectedSkill == SkillId.Move ? !slot.enemy && unit == null : unit != null && targets != null && targets.Any(u => u.Id == unit.Id);
                slot.Bind(unit, unit != null && unit.Id == selectedPlayer, target, planning && (!slot.enemy || target));
                slot.status.text = unit == null ? "" : unit.readyRound > Battle.round ? "다음 라운드 행동" : "표식 " + unit.marks + " · 약화 " + unit.weak + "% · 보호 " + unit.shield + "%";
            }
            var skills = player == null ? new SkillId[0] : new[] { SkillId.Attack, SkillId.Move, SkillId.Defend, SkillId.Swap, SkillId.Wait }.Concat(player.player.equipped).ToArray();
            for (int i = 0; i < view.skills.Length; i++)
            {
                var button = view.skills[i]; button.onClick.RemoveAllListeners(); button.gameObject.SetActive(i < skills.Length);
                if (i >= skills.Length) continue;
                var skill = skills[i]; view.skillLabels[i].text = SkillBook.Name(skill) + "  " + SkillBook.Cost(skill) + " AP";
                view.skillSelected[i].SetActive(skill == selectedSkill);
                button.interactable = planning && player.readyRound <= Battle.round;
                button.onClick.AddListener(() => ChooseSkill(skill));
            }
            view.intents.Begin();
            foreach (var action in Battle.enemyPlans)
            {
                string target = action.skill == SkillId.Defend || action.skill == SkillId.Wait ? "자신" : action.skill == SkillId.Swap ? BattleEngine.Find(Battle, action.benchId)?.Name : SlotName(action.targetSlot);
                view.intents.Add(BattleEngine.Find(Battle, action.actorId)?.Name + " · " + SkillBook.Name(action.skill), "→ " + target + "   AP " + action.Cost);
            }
            view.intents.End(); view.orders.Begin();
            for (int i = 0; i < Battle.plans.Count; i++)
            {
                int index = i; var action = Battle.plans[i];
                var card = view.orders.Add((i + 1) + ". " + BattleEngine.Find(Battle, action.actorId)?.Name, SkillBook.Name(action.skill) + "  AP " + action.Cost, ActionDescription(action));
                card.Action(0, "↑", () => { BattleEngine.Reorder(Battle, index, index - 1); Persist(); Render(); }, planning && i > 0);
                card.Action(1, "↓", () => { BattleEngine.Reorder(Battle, index, index + 1); Persist(); Render(); }, planning && i < Battle.plans.Count - 1);
                card.Action(2, "취소", () => { BattleEngine.RemovePlan(Battle, action.actorId); Persist(); Render(); }, planning);
            }
            view.orders.End(); view.log.Begin();
            foreach (var entry in Battle.log.Skip(Math.Max(0, Battle.log.Count - 8))) view.log.Add("경기 기록", entry);
            view.log.End();
            view.execute.button.interactable = planning && !resolving;
            view.fillWait.button.interactable = planning && !resolving;
            view.continueButton.gameObject.SetActive(!planning && !IsResolving);
            view.continueLabel.text = Battle.phase == BattlePhase.Replacement ? "긴급 교체" : Battle.phase == BattlePhase.ZoneWon ? "다음 구역" : "경기 결과";
            GetComponent<CanvasFont>()?.Apply();
        }
        static string PhaseName(BattlePhase phase)
        {
            switch (phase)
            {
                case BattlePhase.Planning: return "작전 계획";
                case BattlePhase.FriendlyResolution: return "아군 행동";
                case BattlePhase.EnemyResolution: return "상대 행동";
                case BattlePhase.Replacement: return "긴급 교체";
                case BattlePhase.ZoneWon: return "구역 승리";
                case BattlePhase.Won: return "승리";
                default: return "패배";
            }
        }
        public void ChooseSkill(SkillId skill)
        {
            if (Battle?.phase != BattlePhase.Planning || selectedPlayer == null) return;
            if (selectedSkill == skill) { selectedSkill = null; Render(); return; }
            if (skill == SkillId.Wait || skill == SkillId.Defend) { Assign(new BattleAction { actorId = selectedPlayer, skill = skill }); return; }
            if (skill == SkillId.Swap) { SwapDialog(); return; }
            selectedSkill = skill; Render();
        }
        public void ClickSlot(bool enemy, int slot)
        {
            if (Battle?.phase != BattlePhase.Planning) return;
            var unit = (enemy ? Battle.enemies : Battle.friendlies).FirstOrDefault(u => u.IsField && u.slot == slot);
            if (selectedSkill.HasValue)
            {
                if (selectedSkill == SkillId.Move && !enemy && unit == null) { Assign(new BattleAction { actorId = selectedPlayer, skill = SkillId.Move, targetSlot = slot }); return; }
                if (unit != null && BattleEngine.PossibleTargets(Battle, selectedPlayer, selectedSkill.Value).Any(t => t.Id == unit.Id))
                {
                    if (selectedSkill == SkillId.Combo) { ComboDialog(unit.Id); return; }
                    Assign(new BattleAction { actorId = selectedPlayer, skill = selectedSkill.Value, targetId = unit.Id }); return;
                }
            }
            if (!enemy && unit != null) { selectedPlayer = unit.Id; selectedSkill = null; Render(); }
            else if (selectedSkill.HasValue) Notify("유효한 대상이 아닙니다. 사거리·표식·보호 조건을 확인하세요.");
        }
        void Assign(BattleAction action)
        {
            if (!BattleEngine.Plan(Battle, action, out string error)) { Notify(error); return; }
            selectedSkill = null;
            var next = Battle.friendlies.FirstOrDefault(u => u.IsField && u.readyRound <= Battle.round && !Battle.plans.Any(a => a.actorId == u.Id || a.partnerId == u.Id));
            if (next != null) selectedPlayer = next.Id;
            Persist(); CloseModal(); Render();
        }
        void SwapDialog()
        {
            modal.Open("전략적 교체", "AP 0 · 현재 선수 행동 사용 · 내려온 선수는 이번 경기 재출전 불가 · 새 선수는 다음 라운드 행동");
            foreach (var unit in Battle.friendlies.Where(u => u.IsBench))
            { var incoming = unit; modal.list.Add(unit.Name, unit.player.PositionName, "HP " + unit.hp).Action(0, "교체 예약", () => Assign(new BattleAction { actorId = selectedPlayer, skill = SkillId.Swap, benchId = incoming.Id })); }
            if (!Battle.friendlies.Any(u => u.IsBench)) modal.list.Add("교체 불가", "미투입 대기선수가 없습니다.");
            FinishModal();
        }
        void ComboDialog(string targetId)
        {
            modal.Open("연계 파트너", "합동 훈련으로 연계를 배운 두 선수의 행동을 함께 사용합니다.");
            foreach (var unit in Battle.friendlies.Where(u => u.IsField && u.Id != selectedPlayer))
            {
                var action = new BattleAction { actorId = selectedPlayer, skill = SkillId.Combo, partnerId = unit.Id, targetId = targetId };
                if (BattleEngine.Validate(Battle, action, out _)) modal.list.Add(unit.Name, unit.player.PositionName).Action(0, "연계 예약", () => Assign(action));
            }
            FinishModal();
        }
        public void ExecuteTurn()
        {
            if (Battle == null || resolving) return;
            if (!BattleEngine.BeginResolution(Battle, out string error)) { Notify(error); return; }
            selectedSkill = null; Persist(); StartCoroutine(ResolveActions());
        }
        IEnumerator ResolveActions()
        {
            if (resolving) yield break;
            resolving = true; Render();
            while (IsResolving)
            {
                yield return new WaitForSecondsRealtime(Math.Max(.05f, actionDelay));
                BattleEngine.Step(Battle); Persist(); Render();
            }
            resolving = false;
            if (Battle?.phase == BattlePhase.Replacement) ReplacementDialog();
            else if (Battle?.phase == BattlePhase.Won || Battle?.phase == BattlePhase.Lost) ResultDialog();
            Render();
        }
        void ReplacementDialog()
        {
            if (Battle?.phase != BattlePhase.Replacement) return;
            int slot = Battle.pendingReplacementSlots[0];
            modal.Open(SlotName(slot) + " 긴급 투입", "AP·행동 소모 없음. 새 선수는 다음 라운드부터 행동합니다.");
            foreach (var unit in Battle.friendlies.Where(u => u.IsBench))
            {
                var incoming = unit;
                modal.list.Add(unit.Name, unit.player.PositionName, "HP " + unit.hp).Action(0, "긴급 투입", () =>
                {
                    if (!BattleEngine.Substitute(Battle, incoming.Id, slot, out string error)) { Notify(error); return; }
                    Persist(); CloseModal(); Render();
                    if (Battle.phase == BattlePhase.Replacement) ReplacementDialog();
                    else if (IsResolving) StartCoroutine(ResolveActions());
                });
            }
            FinishModal();
        }
        void ContinueBattle()
        {
            if (Battle == null) return;
            if (Battle.phase == BattlePhase.Replacement) ReplacementDialog();
            else if (Battle.phase == BattlePhase.ZoneWon)
            {
                if (!BattleEngine.NextZone(Battle, MatchFlow.Opponents(State.pendingMatch, Battle.zone + 1), out string error)) { Notify(error); return; }
                selectedPlayer = Battle.friendlies.FirstOrDefault(u => u.IsField)?.Id; selectedSkill = null;
                Persist(); CloseModal(); Render();
            }
            else if (Battle.phase == BattlePhase.Won || Battle.phase == BattlePhase.Lost) ResultDialog();
        }
        void BattleRosterDialog()
        {
            if (Battle == null) return;
            modal.Open("출전 현황 / 팀 케미", "교체 퇴장·아웃은 경기 전체 적용. 케미는 현재 필드의 조합으로 계산됩니다.");
            foreach (bool friendly in new[] { true, false })
            {
                var units = friendly ? Battle.friendlies : Battle.enemies;
                var chemistry = TeamChemistry.Describe(units.Where(u => u.IsField).Select(u => u.player));
                modal.list.Add(friendly ? "아군 케미" : "상대 케미", chemistry.Count == 0 ? "없음" : string.Join(" / ", chemistry));
                foreach (var unit in units)
                {
                    var stats = TeamChemistry.Effective(Battle, unit);
                    string status = unit.knockedOut ? "아웃" : unit.retired ? "교체 퇴장" : unit.IsBench ? "미투입 대기" : SlotName(unit.slot);
                    string extra = $"컨택 {stats.contact} · 파워 {stats.power} · 수비 {stats.defense} · 구속 {stats.velocity} · 변화구 {stats.breaking}";
                    if (!friendly && unit.IsBench && State.pendingMatch.analysisBonus > 0) extra += "\n" + string.Join(" / ", unit.player.equipped.Select(SkillBook.Name));
                    modal.list.Add(unit.Name + " · " + unit.player.PositionName, status + " · HP " + unit.hp + "/" + unit.maxHp, extra + (unit.visitorPresent && unit.IsField ? " · 연인 관람" : ""));
                }
            }
            FinishModal();
        }
        void ResultDialog()
        {
            bool won = Battle.phase == BattlePhase.Won;
            modal.Open(won ? "승리! 우리의 작전이 통했다" : "경기 종료 · 다음 경기를 위한 경험", $"구역 {Battle.zone}/{Battle.maxZones} · {Battle.round}라운드 · 실제 출전 {Battle.friendlies.Count(u => u.participated)}명", "보상 정산 / 구단으로", FinishMatch);
            foreach (var unit in Battle.friendlies.Where(u => u.participated)) modal.list.Add(unit.Name, $"피해 {unit.damageDealt} · 보호 {unit.preventedDamage}\n지원 {unit.supportActions} · 아웃 {unit.knockouts}");
            FinishModal();
        }
        public void FinishMatch()
        {
            if (Battle == null || Battle.phase != BattlePhase.Won && Battle.phase != BattlePhase.Lost) return;
            bool won = Battle.phase == BattlePhase.Won;
            var appeared = Battle.friendlies.Where(u => u.participated).Select(u => u.Id).ToList();
            var opponents = Battle.enemyParticipants.Concat(Battle.enemies.Where(u => u.participated).Select(u => u.Id)).Distinct().ToList();
            if (!Campaign.CompleteMatch(State.pendingMatch.id, won, appeared, opponents, Battle.friendlies)) { Notify(Campaign.LastMessage); return; }
            save.inBattle = false; save.battle = null; selectedPlayer = null; selectedSkill = null; CurrentPage = ClubPage.Home;
            Persist(); CloseModal(); Render(); Notify(Campaign.LastMessage);
            if (State.pendingTransferIds.Count > 0) TransferDialog();
        }
        string ActionDescription(BattleAction action)
        {
            string target = !string.IsNullOrEmpty(action.benchId) ? BattleEngine.Find(Battle, action.benchId)?.Name : !string.IsNullOrEmpty(action.targetId) ? BattleEngine.Find(Battle, action.targetId)?.Name : SlotName(action.targetSlot);
            return "→ " + target;
        }
    }
}
