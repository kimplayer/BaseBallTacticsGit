using System;
using System.Collections.Generic;

namespace Dugout
{
    public enum BattlePhase { Planning, FriendlyResolution, EnemyResolution, Replacement, ZoneWon, Won, Lost }

    [Serializable]
    public class BattleUnit
    {
        public PlayerData player;
        public int hp, maxHp, slot = -1, readyRound = 1;
        public int marks, markExpires, weak, weakExpires, shield, shieldExpires;
        public bool retired, knockedOut, friendly, participated;
        public int damageDealt, preventedDamage, supportActions, knockouts;
        public string shieldSourceId;
        public bool visitorPresent;
        public string Id => player.id;
        public string Name => player.name;
        public bool Alive => hp > 0 && !knockedOut && !retired;
        public bool IsField => Alive && slot >= 0;
        public bool IsBench => Alive && slot < 0;
        public float ConditionMultiplier => player.condition < 40 ? .9f : 1f;
    }

    [Serializable]
    public class BattleAction
    {
        public string actorId, targetId, benchId, partnerId;
        public SkillId skill;
        public int targetSlot = -1;
        public bool targetFriendly;
        public int Cost => SkillBook.Cost(skill);
    }

    [Serializable]
    public class BattleState
    {
        public List<BattleUnit> friendlies = new List<BattleUnit>();
        public List<BattleUnit> enemies = new List<BattleUnit>();
        public List<BattleAction> plans = new List<BattleAction>();
        public List<BattleAction> enemyPlans = new List<BattleAction>();
        public List<int> pendingReplacementSlots = new List<int>();
        public List<string> log = new List<string>();
        public int round = 1, ap = 3, enemyAp = 3, zone = 1, maxZones = 2;
        public BattlePhase phase = BattlePhase.Planning, resumePhase;
        public SchoolStyle style;
        public int enemyLevel = 1;
        public bool cheerAvailable, cheerPlanned, cheerUsed;
        public string winner = "";
        public int friendlyCursor, enemyCursor, randomState = 7;
        public List<string> acted = new List<string>();
        public List<string> enemyParticipants = new List<string>();
        public List<int> initialFriendlySlots = new List<int>();
        public bool cheerfulStartResolved;
    }
}
