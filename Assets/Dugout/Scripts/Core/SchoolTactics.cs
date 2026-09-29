using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    public static partial class BattleEngine
    {
        private static void AnnounceEnemies(BattleState s)
        {
            if (s.enemyLevel <= 1 && s.style != SchoolStyle.Relay) { AnnounceBasicEnemies(s); return; }
            s.enemyPlans.Clear();
            int budget = s.enemyAp;
            var targets = s.friendlies.Where(u => u.IsField).ToList();
            if (targets.Count == 0) return;
            var units = s.enemies.Where(u => Ready(s, u)).ToList();
            // Balanced schools let pitchers set up marks; defense acts before its protected ace.
            if (s.style == SchoolStyle.Relay) units = units.OrderByDescending(u => u.player.role).ToList();
            var marked = targets.ToDictionary(u => u.Id, u => u.marks);
            var protectedIds = new HashSet<string>();
            var reservedBench = new HashSet<string>();
            var reservedMoves = new HashSet<int>();
            foreach (var unit in units)
            {
                var a = new BattleAction { actorId = unit.Id, skill = SkillId.Attack, targetFriendly = true };
                var legal = targets.Where(t => unit.player.role == PlayerRole.Pitcher || InMeleeRange(s, unit, t)).ToList();
                var target = s.enemyLevel >= 2 ? legal.OrderBy(t => t.hp).FirstOrDefault() : legal.FirstOrDefault();
                var bench = s.enemies.FirstOrDefault(u => u.IsBench && !reservedBench.Contains(u.Id));
                if (s.enemyLevel >= 3 && unit.hp * 4 < unit.maxHp && bench != null)
                {
                    a.skill = SkillId.Swap; a.benchId = bench.Id; reservedBench.Add(bench.Id);
                }
                else if (unit.player.role == PlayerRole.Batter && unit.slot >= 3)
                {
                    int empty = Enumerable.Range(0, 3).Where(i => At(s, false, i) == null && !reservedMoves.Contains(i)).DefaultIfEmpty(-1).First();
                    if (empty >= 0) { a.skill = SkillId.Move; a.targetSlot = empty; a.targetFriendly = false; reservedMoves.Add(empty); }
                    else a.skill = SkillId.Defend;
                }
                else if (target == null) a.skill = SkillId.Defend;
                else
                {
                    a.targetSlot = target.slot;
                    var ally = s.enemies.Where(u => u.IsField && !protectedIds.Contains(u.Id) && u.Id != unit.Id)
                        .OrderBy(u => (float)u.hp / u.maxHp).FirstOrDefault();
                    bool guard = s.style == SchoolStyle.Fortress || s.style == SchoolStyle.Relay && ally != null && ally.hp * 2 < ally.maxHp;
                    if (guard && ally != null && budget >= SkillBook.Cost(SkillId.Cover) && HasSkill(unit, SkillId.Cover))
                    {
                        if (s.style == SchoolStyle.Fortress) ally = s.enemies.Where(u => u.IsField && u.player.role == PlayerRole.Pitcher && !protectedIds.Contains(u.Id)).OrderByDescending(u => u.player.stats.velocity).FirstOrDefault() ?? ally;
                        a.skill = SkillId.Cover; a.targetSlot = ally.slot; a.targetFriendly = false; protectedIds.Add(ally.Id);
                    }
                    else if (unit.player.role == PlayerRole.Pitcher)
                    {
                        var markedTarget = targets.Where(t => marked[t.Id] >= 2).OrderBy(t => t.hp).FirstOrDefault();
                        if (markedTarget != null && HasSkill(unit, SkillId.Strikeout) && budget >= SkillBook.Cost(SkillId.Strikeout))
                        { a.skill = SkillId.Strikeout; a.targetSlot = markedTarget.slot; marked[markedTarget.Id] -= 2; }
                        else if (s.style == SchoolStyle.Fortress && HasSkill(unit, SkillId.Pickoff) && budget >= SkillBook.Cost(SkillId.Pickoff))
                        { a.skill = SkillId.Pickoff; a.targetSlot = targets.OrderByDescending(t => t.player.stats.power + t.player.stats.velocity).First().slot; }
                        else if (HasSkill(unit, SkillId.Fastball) && budget >= SkillBook.Cost(SkillId.Fastball))
                        { a.skill = SkillId.Fastball; marked[target.Id] = System.Math.Min(2, marked[target.Id] + 1); }
                    }
                    else if (target.shield > 0 && HasSkill(unit, SkillId.Breakthrough) && budget >= SkillBook.Cost(SkillId.Breakthrough)) a.skill = SkillId.Breakthrough;
                    else if (s.style == SchoolStyle.Slugger && HasSkill(unit, SkillId.HomeRun))
                    {
                        if (budget >= SkillBook.Cost(SkillId.HomeRun)) a.skill = SkillId.HomeRun;
                        else if (s.round % 2 == 1) a.skill = SkillId.Defend; // Save AP for the announced burst.
                        else if (HasSkill(unit, SkillId.Single) && budget >= SkillBook.Cost(SkillId.Single)) a.skill = SkillId.Single;
                    }
                    else if (HasSkill(unit, SkillId.Double) && budget >= SkillBook.Cost(SkillId.Double) && s.enemyLevel >= 2) a.skill = SkillId.Double;
                    else if (HasSkill(unit, SkillId.Single) && budget >= SkillBook.Cost(SkillId.Single)) a.skill = SkillId.Single;
                }
                if (a.Cost > budget) a.skill = SkillId.Defend;
                budget -= a.Cost; s.enemyPlans.Add(a);
            }
        }
    }
}
