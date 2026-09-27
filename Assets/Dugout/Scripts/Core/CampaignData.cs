using System;
using System.Collections.Generic;

namespace Dugout
{
    public enum TrainingStat { HP, Contact, Power, Defense, Velocity, Breaking }
    public enum AlumniRole { Cheer, Mentor, Sponsor, Teacher, Scout }

    [Serializable]
    public class SchoolData
    {
        public string id, name, tactic;
        public SchoolStyle style;
        public List<PlayerData> roster = new List<PlayerData>();
        public int wins, losses, transferFailures, analyzedYear, analyzedSemester, analyzedWeek;
        public int level = 1;
    }

    [Serializable]
    public class AlumniData
    {
        public PlayerData player;
        public int graduatedYear;
        public AlumniRole role;
        public List<SchoolFeature> unlocked = new List<SchoolFeature>();
    }

    [Serializable]
    public class RelationshipData
    {
        public string a, b;
        public int trainingCount, sharedMatches, level;
    }

    [Serializable]
    public class OpponentGroup
    {
        public string title;
        public List<PlayerData> players = new List<PlayerData>();
    }

    [Serializable]
    public class MatchSpec
    {
        public string id, schoolId, schoolName, title;
        public SchoolStyle style;
        public bool friendly;
        public int maxZones = 1, analysisBonus, cheerBonus;
        public int schoolLevel = 1;
        public List<string> visitorIds = new List<string>();
        public List<PlayerData> allies = new List<PlayerData>();
        public List<int> allySlots = new List<int>();
        public List<PlayerData> allyBench = new List<PlayerData>();
        public List<PlayerData> enemies = new List<PlayerData>();
        public List<int> enemySlots = new List<int>();
        public List<PlayerData> enemyBench = new List<PlayerData>();
        public List<OpponentGroup> groups = new List<OpponentGroup>();
    }

    [Serializable]
    public class CampaignState
    {
        public int version = 1, seed = 2026, randomState = 2026, nextPlayerId = 1, nextMatchId = 1;
        public int year = 1, semester = 1, week = 1, slots = 3, funds = 800, materials = 12;
        public int leagueWins, leagueLosses, championships, totalWins, totalLosses;
        public bool scheduledMatchCompleted, semifinalWon, championThisSemester, supportsLocked;
        public List<PlayerData> roster = new List<PlayerData>();
        public string[] fieldIds = new string[6];
        public List<string> benchIds = new List<string>();
        public List<SchoolData> schools = new List<SchoolData>();
        public List<AlumniData> alumni = new List<AlumniData>();
        public List<PlayerData> scoutCandidates = new List<PlayerData>();
        public List<RelationshipData> relationships = new List<RelationshipData>();
        public List<string> captainHistoryIds = new List<string>();
        public List<string> pendingTransferIds = new List<string>();
        public string pendingTransferSchoolId;
        public List<string> completedMatchIds = new List<string>();
        public List<string> news = new List<string>();
        public string cheerAlumniId;
        public string[] domesticAlumniIds = new string[2];
        public MatchSpec pendingMatch;
        public string promisedPlayerId;
        public bool mentorEventSeen;
        public List<SchoolUnlock> unlocks = new List<SchoolUnlock>();
        public string romanceEventPlayerId;
    }
}
