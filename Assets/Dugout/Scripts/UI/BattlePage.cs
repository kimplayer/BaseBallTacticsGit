using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dugout
{
    public partial class DugoutApp
    {
        public void StartMatch(string schoolId, bool friendly)
        {
            if (Battle != null) return;
            var spec = campaign.CreateMatchSpec(schoolId, friendly);
            if (spec == null) { Toast(campaign.LastMessage); return; }
            save.battle = BattleEngine.Create(spec.allies, spec.allyBench,
                spec.enemies.Concat(spec.enemyBench).ToList(), spec.style, spec.maxZones, State.randomState, spec.schoolLevel);
            save.inBattle = true;
            for (int i = 0; i < spec.allies.Count; i++) Battle.friendlies[i].slot = spec.allySlots[i];
            for (int i = 0; i < spec.enemies.Count; i++) Battle.enemies[i].slot = spec.enemySlots[i];
            foreach (var unit in Battle.friendlies) unit.visitorPresent = spec.visitorIds.Contains(unit.Id);
            Battle.cheerAvailable = false;
            BattleEngine.RefreshEnemyPlans(Battle);
            selectedPlayer = Battle.friendlies.First(u => u.IsField).Id;
            selectedSkill = null;
            currentPage = "battle";
            SaveStore.Save(save); CloseModal(); Render();
        }

        void BattlePage(VisualElement parent)
        {
            var page = Box(parent, "battle-page");
            var heading = Box(page, "row");
            var title = Box(heading);
            Text(title, "MATCH DAY  /  " + (State.pendingMatch?.friendly == true ? "FRIENDLY" : "TOURNAMENT"), "eyebrow");
            Text(title, "한울고  vs  " + (State.pendingMatch?.schoolName ?? "상대 학교"), "title").style.fontSize = 26;
            Box(heading, "spacer");
            var round = Box(heading); round.style.marginRight = 26;
            Text(round, "ROUND " + Battle.round.ToString("00"), "card-title");
            Text(round, $"구역 {Battle.zone} / {Battle.maxZones}  ·  {PhaseName(Battle.phase)}", "muted");
            var ap = Box(heading);
            Text(ap, $"AP {Battle.ap} / 6", "ap");
            Text(ap, "예약 " + BattleEngine.ReservedAp(Battle) + "  ·  매 라운드 +3", "muted small");

            var hint = Text(page, BattleHint(), "subtitle"); hint.style.marginBottom = 13;
            var stage = Box(page, "battle-stage");
            var field = new DiamondField { Tactical = true };
            field.AddToClassList("battle-board"); stage.Add(field);
            field.SetPlayers(Battle.friendlies.Where(u => u.IsField).Select(Token).ToList(), Battle.enemies.Where(u => u.IsField).Select(Token).ToList());
            field.SetSelected(selectedPlayer);
            if (selectedSkill.HasValue && selectedPlayer != null)
            {
                if (selectedSkill == SkillId.Move)
                    field.SetTargetSlots(Enumerable.Range(0, 6).Where(i => !Battle.friendlies.Any(u => u.IsField && u.slot == i)), null);
                else
                {
                    var targets = BattleEngine.PossibleTargets(Battle, selectedPlayer, selectedSkill.Value);
                    field.SetTargetSlots(targets.Where(u => u.friendly).Select(u => u.slot), targets.Where(u => !u.friendly).Select(u => u.slot));
                }
            }
            field.SlotClicked = OnSlotClick;

            var intel = Box(stage, "card intel");
            Text(intel, "상대 행동 예고", "card-title");
            Text(intel, $"{StyleName(Battle.style)} Lv.{Battle.enemyLevel} · AP {Battle.enemyAp}\n공격은 예고된 칸을 겨냥", "muted small").style.marginBottom = 12;
            // Five-player schools must not push their final intent underneath the command panel.
            var intelScroll = new ScrollView(ScrollViewMode.Vertical) { name = "battle-intel-scroll" };
            intelScroll.style.flexGrow = 1;
            intelScroll.style.minHeight = 0;
            intel.Add(intelScroll);
            foreach (var action in Battle.enemyPlans)
            {
                var actor = BattleEngine.Find(Battle, action.actorId);
                string target = action.skill == SkillId.Defend || action.skill == SkillId.Wait ? "자신" : action.skill == SkillId.Swap ? BattleEngine.Find(Battle, action.benchId)?.Name : SlotName(action.targetSlot);
                Text(intelScroll, $"{actor?.Name}  ·  {SkillBook.Name(action.skill)}\n→ {target}    AP {action.Cost}", "intent");
            }
            Text(intelScroll, "미투입 대기 " + Battle.enemies.Count(u => u.IsBench) + "명", "small gold-text");
            Divider(intelScroll);
            foreach (string entry in Battle.log.Skip(Math.Max(0, Battle.log.Count - 6))) Text(intelScroll, entry, "log");

            var lower = Box(page, "command-panel");
            var commands = Box(lower, "card commands");
            var selected = BattleEngine.Find(Battle, selectedPlayer);
            Text(commands, selected != null ? selected.Name + "의 명령" : "행동할 선수를 선택하세요", "card-title");
            if (selected != null)
            {
                var row = Box(commands, "row wrap");
                foreach (var skill in new[] { SkillId.Attack, SkillId.Move, SkillId.Defend, SkillId.Swap, SkillId.Wait }.Concat(selected.player.equipped))
                {
                    var chosen = skill;
                    var button = Button(row, SkillBook.Name(skill) + "  " + SkillBook.Cost(skill) + " AP", () => ChooseSkill(chosen), "command-button");
                    button.tooltip = SkillBook.Description(skill);
                    button.EnableInClassList("selected", selectedSkill == skill);
                    button.SetEnabled(Battle.phase == BattlePhase.Planning && selected.IsField && selected.readyRound <= Battle.round);
                }
                var effective = TeamChemistry.Effective(Battle, selected);
                Text(commands, selectedSkill.HasValue ? SkillBook.Description(selectedSkill.Value) : $"{selected.player.PositionName} · HP {selected.hp}/{selected.maxHp} · 수비 {effective.defense} · 표식 {selected.marks} · 약화 {selected.weak}% · 보호 {selected.shield}%" + (selected.visitorPresent ? " · 연인 관람" : ""), "muted small");
            }

            var orders = Box(lower, "card orders");
            Text(orders, "아군 실행 순서", "card-title");
            for (int i = 0; i < Battle.plans.Count; i++)
            {
                int index = i; var plan = Battle.plans[i];
                var row = Box(orders, "order");
                Text(row, $"{i + 1}. {BattleEngine.Find(Battle, plan.actorId)?.Name} · {SkillBook.Name(plan.skill)}", "order-text");
                var up = Button(row, "↑", () => { BattleEngine.Reorder(Battle, index, index - 1); SaveStore.Save(save); Render(); }, "tiny-button");
                up.SetEnabled(Battle.phase == BattlePhase.Planning && index > 0);
                var down = Button(row, "↓", () => { BattleEngine.Reorder(Battle, index, index + 1); SaveStore.Save(save); Render(); }, "tiny-button");
                down.SetEnabled(Battle.phase == BattlePhase.Planning && index < Battle.plans.Count - 1);
                var remove = Button(row, "×", () => { BattleEngine.RemovePlan(Battle, plan.actorId); SaveStore.Save(save); Render(); }, "tiny-button");
                remove.SetEnabled(Battle.phase == BattlePhase.Planning);
                row.tooltip = ActionDescription(plan);
            }
            if (Battle.plans.Count == 0) Text(orders, "선수 → 명령 → 대상 순서로 지정하세요.\n순서 변경: ↑↓ / 명령 취소: ×", "muted");

            var footer = Box(page, "battle-footer");
            Text(footer, "대기 " + Battle.friendlies.Count(u => u.IsBench) + "명  /  아웃 " + Battle.friendlies.Count(u => u.knockedOut) + "명  /  교체 퇴장 " + Battle.friendlies.Count(u => u.retired) + "명", "muted small");
            Box(footer, "spacer");
            Button(footer, "출전 현황", BattleRosterDialog);
            if (Battle.phase == BattlePhase.Planning)
            {
                Button(footer, "미지정 선수 대기", () => { BattleEngine.FillWait(Battle); SaveStore.Save(save); Render(); });
                Button(footer, "명령 일괄 실행  →", ExecuteTurn, "primary");
            }
            else if (Battle.phase == BattlePhase.Replacement) Button(footer, "대기선수 투입  →", ReplacementDialog, "gold");
            else if (Battle.phase == BattlePhase.ZoneWon) Button(footer, "다음 구역으로  →", NextBattleZone, "primary");
            else if (Battle.phase == BattlePhase.Won || Battle.phase == BattlePhase.Lost) Button(footer, "경기 결과 확인  →", ResultDialog, "primary");
            else Text(footer, "작전 실행 중…", "teal");
        }

        string BattleHint()
        {
            switch (Battle.phase)
            {
                case BattlePhase.Replacement: return "아웃 발생! 대기선수를 선택해 빈자리에 투입하세요. 새 선수는 다음 라운드부터 행동합니다.";
                case BattlePhase.ZoneWon: return "구역 승리! HP·교체·출전 성과를 유지한 채 다음 상대 조에 도전합니다.";
                case BattlePhase.Won: return "승리! 상대 학교를 제압했습니다. 경기 결과를 확인하고 구단으로 돌아가세요.";
                case BattlePhase.Lost: return "경기 종료. 선수는 영구적으로 잃지 않습니다. 훈련과 편성을 조정해 다시 도전하세요.";
                case BattlePhase.FriendlyResolution: return "아군이 지정된 순서대로 명령을 실행합니다.";
                case BattlePhase.EnemyResolution: return "상대가 예고된 행동을 실행합니다.";
                default: return selectedSkill.HasValue ? SkillBook.Name(selectedSkill.Value) + " · 강조된 대상을 클릭하세요. 같은 명령을 다시 누르면 대상 선택을 취소합니다." : "① 아군 선택   ② 명령 선택   ③ 대상 지정   ④ 순서 확인 후 실행  /  기본 명령 AP 0";
            }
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

        static string SlotName(int slot) => slot < 0 ? "대기" : (slot < 3 ? "전열 " : "후열 ") + (slot % 3 + 1);
        FieldToken Token(BattleUnit unit) => new FieldToken
        {
            id = unit.Id, name = unit.Name, role = unit.player.PositionName, hp = unit.hp, maxHp = unit.maxHp,
            slot = unit.slot, enemy = !unit.friendly, number = unit.slot + 1,
            badge = unit.readyRound > Battle.round ? "다음 턴" : unit.marks > 0 ? "표식 " + unit.marks : unit.shield > 0 ? "보호" : Battle.plans.Any(p => p.actorId == unit.Id || p.partnerId == unit.Id) ? "명령 ✓" : ""
        };

        void ChooseSkill(SkillId skill)
        {
            if (Battle.phase != BattlePhase.Planning || string.IsNullOrEmpty(selectedPlayer)) return;
            if (selectedSkill == skill) { selectedSkill = null; Render(); return; }
            if (skill == SkillId.Wait || skill == SkillId.Defend) { Assign(new BattleAction { actorId = selectedPlayer, skill = skill }); return; }
            if (skill == SkillId.Swap) { SwapDialog(); return; }
            selectedSkill = skill; Render();
        }

        void OnSlotClick(bool enemy, int slot)
        {
            if (Battle.phase != BattlePhase.Planning) return;
            var unit = (enemy ? Battle.enemies : Battle.friendlies).FirstOrDefault(u => u.IsField && u.slot == slot);
            if (selectedSkill.HasValue)
            {
                if (selectedSkill == SkillId.Move && !enemy && unit == null)
                { Assign(new BattleAction { actorId = selectedPlayer, skill = SkillId.Move, targetSlot = slot }); return; }
                if (unit != null && BattleEngine.PossibleTargets(Battle, selectedPlayer, selectedSkill.Value).Any(t => t.Id == unit.Id))
                {
                    if (selectedSkill == SkillId.Combo) { ComboDialog(unit.Id); return; }
                    Assign(new BattleAction { actorId = selectedPlayer, skill = selectedSkill.Value, targetId = unit.Id }); return;
                }
            }
            if (!enemy && unit != null) { selectedPlayer = unit.Id; selectedSkill = null; Render(); }
            else if (selectedSkill.HasValue) Toast("이 명령의 유효한 대상이 아닙니다. 사거리·표식·보호 조건을 확인하세요.");
        }

        void Assign(BattleAction action)
        {
            if (!BattleEngine.Plan(Battle, action, out string error)) { Toast(error); return; }
            selectedSkill = null;
            var next = Battle.friendlies.FirstOrDefault(u => u.IsField && u.readyRound <= Battle.round && !Battle.plans.Any(a => a.actorId == u.Id || a.partnerId == u.Id));
            if (next != null) selectedPlayer = next.Id;
            SaveStore.Save(save); CloseModal(); Render();
        }

        void ComboDialog(string targetId)
        {
            var actor = BattleEngine.Find(Battle, selectedPlayer);
            var body = Modal("연계 파트너 선택", "두 선수의 행동을 함께 사용합니다. 파트너에게 예약한 명령이 있다면 먼저 취소하세요.");
            foreach (var unit in Battle.friendlies.Where(u => u.IsField && u.Id != actor.Id && u.player.role != actor.player.role))
            {
                var action = new BattleAction { actorId = actor.Id, skill = SkillId.Combo, partnerId = unit.Id, targetId = targetId };
                if (BattleEngine.Validate(Battle, action, out _)) Button(body, unit.Name + "과 배터리 연계", () => Assign(action), "choice");
            }
        }

        void SwapDialog()
        {
            var body = Modal("전략적 교체", "AP 0 · 현재 선수 행동 1회 소모 · 내려온 선수는 경기 재출전 불가 · 새 선수는 다음 라운드 행동");
            foreach (var unit in Battle.friendlies.Where(u => u.IsBench))
                Button(body, unit.Name + " / " + unit.player.RoleName + " / HP " + unit.hp, () => Assign(new BattleAction { actorId = selectedPlayer, skill = SkillId.Swap, benchId = unit.Id }), "choice");
            if (!Battle.friendlies.Any(u => u.IsBench)) Text(body, "미투입 대기선수가 없습니다.", "muted");
        }

        public void ExecuteTurn()
        {
            if (resolving || Battle == null) return;
            if (!BattleEngine.BeginResolution(Battle, out string error)) { Toast(error); return; }
            selectedSkill = null; SaveStore.Save(save); StartCoroutine(ResolveActions());
        }

        IEnumerator ResolveActions()
        {
            if (resolving) yield break;
            resolving = true;
            Render();
            while (Battle != null && (Battle.phase == BattlePhase.FriendlyResolution || Battle.phase == BattlePhase.EnemyResolution))
            {
                yield return new WaitForSecondsRealtime(.48f);
                BattleEngine.Step(Battle);
                SaveStore.Save(save); Render();
            }
            resolving = false;
            if (Battle == null) yield break;
            if (Battle.phase == BattlePhase.Replacement) ReplacementDialog();
            else if (Battle.phase == BattlePhase.Won || Battle.phase == BattlePhase.Lost) ResultDialog();
        }

        void ReplacementDialog()
        {
            if (Battle.phase != BattlePhase.Replacement) return;
            int slot = Battle.pendingReplacementSlots[0];
            var body = Modal(SlotName(slot) + " · 긴급 투입", "강제 교체는 AP와 행동을 소모하지 않습니다. 새 선수는 다음 라운드부터 명령할 수 있습니다.");
            foreach (var unit in Battle.friendlies.Where(u => u.IsBench))
                Button(body, unit.Name + " / " + unit.player.RoleName + " / HP " + unit.hp, () =>
                {
                    if (!BattleEngine.Substitute(Battle, unit.Id, slot, out string error)) { Toast(error); return; }
                    SaveStore.Save(save); CloseModal(); Render();
                    if (Battle.phase == BattlePhase.Replacement) ReplacementDialog();
                    else if (Battle.phase == BattlePhase.FriendlyResolution || Battle.phase == BattlePhase.EnemyResolution) StartCoroutine(ResolveActions());
                }, "choice");
        }

        void BattleRosterDialog()
        {
            var body = Modal("경기 출전 현황 / 팀 케미", "아웃과 교체 퇴장은 경기 전체에 적용됩니다. 케미는 현재 필드의 포지션 조합으로 즉시 다시 계산됩니다.");
            foreach (bool friendly in new[] { true, false })
            {
                var combos = TeamChemistry.Describe((friendly ? Battle.friendlies : Battle.enemies).Where(u => u.IsField).Select(u => u.player));
                Text(body, (friendly ? "아군: " : "상대: ") + (combos.Count == 0 ? "활성 케미 없음" : string.Join(" / ", combos)), "teal");
            }
            foreach (var unit in Battle.friendlies)
            {
                string status = unit.knockedOut ? "아웃" : unit.retired ? "교체 퇴장" : unit.IsBench ? "미투입 대기" : SlotName(unit.slot);
                var effective = TeamChemistry.Effective(Battle, unit);
                Stat(body, unit.Name + " / " + unit.player.PositionName, status + " / HP " + unit.hp + "/" + unit.maxHp);
                Text(body, $"적용 능력치: 컨택 {effective.contact} · 파워 {effective.power} · 수비 {effective.defense} · 구속 {effective.velocity} · 변화구 {effective.breaking}" + (unit.visitorPresent && unit.IsField ? " / 관람 보너스 활성" : ""), "muted small");
            }
            Divider(body);
            Text(body, "상대 대기선수", "card-title");
            foreach (var unit in Battle.enemies.Where(u => u.IsBench))
            {
                Text(body, unit.Name + " · " + unit.player.RoleName, "muted");
                if (State.pendingMatch?.analysisBonus > 0) Text(body, string.Join(" · ", unit.player.equipped.Select(SkillBook.Name)), "small teal");
            }
        }

        void NextBattleZone()
        {
            var spec = State.pendingMatch;
            var enemies = MatchFlow.Opponents(spec, Battle.zone + 1);
            if (!BattleEngine.NextZone(Battle, enemies, out string error)) { Toast(error); return; }
            selectedPlayer = Battle.friendlies.FirstOrDefault(u => u.IsField)?.Id;
            selectedSkill = null; SaveStore.Save(save); Render();
        }

        void ResultDialog()
        {
            bool won = Battle.phase == BattlePhase.Won;
            var body = Modal(won ? "우리의 작전이 통했다!" : "다음 경기를 위한 경험", (State.pendingMatch?.schoolName ?? "상대 학교") + "전 " + (won ? "승리" : "패배"));
            Text(body, won ? "VICTORY" : "MATCH COMPLETE", "ap").style.fontSize = 46;
            Text(body, $"최종 구역 {Battle.zone} / {Battle.maxZones} · {Battle.round}라운드\n생존 {Battle.friendlies.Count(u => u.IsField)}명 · 실제 출전 {Battle.friendlies.Count(u => u.participated)}명", "muted").style.marginTop = 18;
            Text(body, "결과 확인 시 경험치·운영비·재료를 정산합니다. 출전한 선수만 컨디션을 소모하며, 다음 경기는 HP를 회복하고 시작합니다.", "muted").style.marginTop = 18;
            foreach (var unit in Battle.friendlies.Where(u => u.participated))
                Stat(body, unit.Name, $"피해 {unit.damageDealt} / 보호 {unit.preventedDamage} / 지원 {unit.supportActions} / 아웃 {unit.knockouts}");
            Button(body, "보상 정산 / 구단으로  →", FinishMatch, "primary").style.marginTop = 22;
        }

        public void FinishMatch()
        {
            if (Battle == null || (Battle.phase != BattlePhase.Won && Battle.phase != BattlePhase.Lost)) return;
            bool won = Battle.phase == BattlePhase.Won;
            var friends = Battle.friendlies.Where(u => u.participated).Select(u => u.Id).ToList();
            var enemies = Battle.enemyParticipants.Concat(Battle.enemies.Where(u => u.participated).Select(u => u.Id)).Distinct().ToList();
            if (!campaign.CompleteMatch(State.pendingMatch.id, won, friends, enemies, Battle.friendlies)) { Toast(campaign.LastMessage); return; }
            save.inBattle = false; save.battle = null; currentPage = "home"; selectedPlayer = null; selectedSkill = null;
            SaveStore.Save(save); CloseModal(); Render(); Toast(campaign.LastMessage);
            if (State.pendingTransferIds.Count > 0) TransferDialog();
        }

        string ActionDescription(BattleAction action)
        {
            string target = !string.IsNullOrEmpty(action.benchId) ? BattleEngine.Find(Battle, action.benchId)?.Name : !string.IsNullOrEmpty(action.targetId) ? BattleEngine.Find(Battle, action.targetId)?.Name : SlotName(action.targetSlot);
            return $"{SkillBook.Name(action.skill)} → {target} / AP {action.Cost}\n{SkillBook.Description(action.skill)}";
        }
    }
}
