using System;
using System.Collections.Generic;
using System.Linq;

namespace Dugout
{
    public static class MatchFlow
    {
        public static List<PlayerData> Opponents(MatchSpec match, int zone)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            if (zone < 1 || zone > match.maxZones) throw new ArgumentOutOfRangeException(nameof(zone));
            if (match.groups != null && match.groups.Count >= zone) return match.groups[zone - 1].players;
            return match.enemies.Concat(match.enemyBench).ToList();
        }

        public static string LevelDescription(int level) => level <= 1 ? "Lv.1 · 기본 4인 편성 / 개별 전술"
            : level == 2 ? "Lv.2 · 전문 포지션 구성 / 보호·집중 공격" : "Lv.3 · 5인 케미 편성 / 상황 판단·전략 교체";

        // Every wave selects distinct permanent players; high-level teams bring five field players.
        public static void PrepareGroups(MatchSpec match, IEnumerable<PlayerData> eligible)
        {
            match.groups.Clear();
            var available = eligible.ToList();
            for (int zone = 1; zone <= match.maxZones; zone++)
            {
                var field = SelectField(available, match.style, match.schoolLevel);
                var bench = new List<PlayerData>();
                foreach (var role in new[] { PlayerRole.Batter, PlayerRole.Pitcher })
                {
                    var p = available.Where(p => p.role == role && !field.Contains(p) && !bench.Contains(p)).OrderByDescending(p => Score(p, match.style)).FirstOrDefault();
                    if (p == null) throw new InvalidOperationException("서로 다른 상대 대기 명단이 부족합니다.");
                    bench.Add(p);
                }
                float factor = match.maxZones == 1 ? 1 : zone == match.maxZones ? .78f : zone == 1 ? .42f : .56f;
                var group = new OpponentGroup { title = match.maxZones == 1 ? "학교 대표팀" : zone == match.maxZones ? "에이스 조" : zone == 1 ? "일반 조" : "정예 조" };
                foreach (var p in field.Concat(bench))
                {
                    var copy = CopyPlayer(p); Scale(copy, factor); EquipOpponent(copy, match.style, match.schoolLevel);
                    var tuning = SchoolCatalog.Current.Find(match.schoolId);
                    if (tuning != null)
                    {
                        copy.stats.hp = Math.Max(1, (int)(copy.stats.hp * tuning.matchHpMultiplier));
                        copy.stats.defense = Math.Max(0, (int)(copy.stats.defense * tuning.matchDefenseMultiplier));
                        copy.stats.power = Math.Max(0, (int)(copy.stats.power * tuning.matchAttackMultiplier));
                        copy.stats.velocity = Math.Max(0, (int)(copy.stats.velocity * tuning.matchAttackMultiplier));
                        copy.stats.breaking = Math.Max(0, (int)(copy.stats.breaking * tuning.matchAttackMultiplier));
                    }
                    group.players.Add(copy); available.Remove(p);
                }
                match.groups.Add(group);
                if (zone == 1)
                {
                    match.enemies = group.players.Take(field.Count).ToList(); match.enemyBench = group.players.Skip(field.Count).ToList();
                    match.enemySlots.Clear(); int bat = 0, pitch = 3;
                    foreach (var p in field) match.enemySlots.Add(p.role == PlayerRole.Batter ? bat++ : pitch++);
                }
            }
        }

        static List<PlayerData> SelectField(List<PlayerData> available, SchoolStyle style, int level)
        {
            int batters = level <= 1 ? 2 : 3, pitchers = level >= 3 || level <= 1 ? 2 : 1;
            var selected = new List<PlayerData>();
            FieldPosition[] priority = level <= 1 ? new FieldPosition[0] : style == SchoolStyle.Fortress
                ? new[] { FieldPosition.Shortstop, FieldPosition.SecondBase, FieldPosition.CenterField }
                : style == SchoolStyle.Slugger ? new[] { FieldPosition.FirstBase, FieldPosition.ThirdBase, FieldPosition.Catcher }
                : new[] { FieldPosition.Catcher, FieldPosition.LeftField, FieldPosition.RightField };
            foreach (var pos in priority)
            {
                var p = available.Where(p => p.role == PlayerRole.Batter && p.position == pos && !selected.Contains(p)).OrderByDescending(p => Score(p, style)).FirstOrDefault();
                if (p != null && selected.Count < batters) selected.Add(p);
            }
            selected.AddRange(available.Where(p => p.role == PlayerRole.Batter && !selected.Contains(p)).OrderByDescending(p => Score(p, style)).Take(batters - selected.Count));
            selected.AddRange(available.Where(p => p.role == PlayerRole.Pitcher).OrderByDescending(p => Score(p, style)).Take(pitchers));
            if (selected.Count != batters + pitchers) throw new InvalidOperationException("상대 출전 명단이 부족합니다.");
            return selected;
        }

        static int Score(PlayerData p, SchoolStyle style) => p.level * 10 + (style == SchoolStyle.Fortress ? p.stats.defense * 2 + p.stats.hp / 3
            : style == SchoolStyle.Slugger ? p.stats.power * 2 + p.stats.velocity : p.stats.contact + p.stats.breaking + p.stats.defense);

        static void EquipOpponent(PlayerData p, SchoolStyle style, int level)
        {
            var skills = p.role == PlayerRole.Batter
                ? new[] { SkillId.Single, SkillId.Cover, level >= 2 ? SkillId.Breakthrough : SkillId.Dispel, style == SchoolStyle.Slugger ? SkillId.HomeRun : SkillId.Double }
                : new[] { SkillId.Fastball, SkillId.Pickoff, SkillId.Curveball, level >= 2 ? SkillId.Strikeout : SkillId.Dispel };
            p.equipped = skills.ToList();
            foreach (var skill in skills) if (!p.learned.Contains(skill)) p.learned.Add(skill);
        }

        public static PlayerData CopyPlayer(PlayerData p)
        {
            var s = p.stats;
            return new PlayerData
            {
                id = p.id, name = p.name, origin = p.origin, role = p.role, position = p.position,
                aptitude = p.aptitude, developmentVersion = p.developmentVersion, year = p.year, level = p.level,
                xp = p.xp, appearances = p.appearances, condition = p.condition, tag = p.tag, trait = p.trait, captain = p.captain,
                graduated = p.graduated, romanceResolved = p.romanceResolved, partnerName = p.partnerName,
                visitorInvited = p.visitorInvited, visitorThisWeek = p.visitorThisWeek,
                learned = new List<SkillId>(p.learned), equipped = new List<SkillId>(p.equipped),
                comboPartners = new List<string>(p.comboPartners ?? new List<string>()),
                trainingCounts = p.trainingCounts == null ? new int[6] : (int[])p.trainingCounts.Clone(),
                trainingTraits = new List<TrainingTrait>(p.trainingTraits ?? new List<TrainingTrait>()),
                career = new CareerRecord { damage = p.career?.damage ?? 0, prevented = p.career?.prevented ?? 0,
                    support = p.career?.support ?? 0, knockouts = p.career?.knockouts ?? 0, wins = p.career?.wins ?? 0,
                    officialWins = p.career?.officialWins ?? 0, championships = p.career?.championships ?? 0 },
                stats = new PlayerStats { hp = s.hp, contact = s.contact, power = s.power, defense = s.defense, velocity = s.velocity, breaking = s.breaking }
            };
        }

        static void Scale(PlayerData p, float factor)
        {
            if (factor >= 1) return;
            p.stats.hp = Math.Max(35, (int)(p.stats.hp * factor)); p.stats.defense = (int)(p.stats.defense * factor);
            p.stats.power = (int)(p.stats.power * (.4f + .6f * factor)); p.stats.velocity = (int)(p.stats.velocity * (.4f + .6f * factor));
            p.stats.breaking = (int)(p.stats.breaking * (.4f + .6f * factor));
        }
    }
}
