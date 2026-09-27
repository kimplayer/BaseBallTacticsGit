using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Dugout
{
    [Serializable]
    public class GameSave
    {
        public int version = 1;
        public bool inBattle;
        public CampaignState campaign;
        public BattleState battle;
    }

    public static class SaveStore
    {
        public static string PathName => Path.Combine(Application.persistentDataPath, "dugout-campaign-v1.json");
        public static string LastError { get; private set; }
        public static bool Save(GameSave data)
        {
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                string temporary = PathName + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
                if (File.Exists(PathName)) File.Copy(PathName, PathName + ".bak", true);
                File.Copy(temporary, PathName, true);
                LastError = null;
                return true;
            }
            catch (Exception ex) { LastError = ex.Message; Debug.LogWarning("Save failed: " + ex.Message); return false; }
        }
        public static GameSave Load()
        {
            LastError = null;
            foreach (string path in new[] { PathName, PathName + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var save = JsonUtility.FromJson<GameSave>(File.ReadAllText(path));
                    if (save != null && save.version == 1 && save.campaign != null && save.campaign.roster != null && save.campaign.roster.Count > 0)
                    {
                        // JsonUtility may instantiate inline serializable classes for null fields.
                        if (save.campaign.pendingMatch != null && string.IsNullOrEmpty(save.campaign.pendingMatch.id)) save.campaign.pendingMatch = null;
                        save.inBattle = save.campaign.pendingMatch != null && save.battle != null && save.battle.friendlies != null && save.battle.friendlies.Count > 0;
                        if (!save.inBattle) save.battle = null;
                        new CampaignEngine(save.campaign);
                        if (save.inBattle)
                        {
                            save.battle.cheerAvailable = save.battle.cheerPlanned = false;
                            if (save.battle.enemyLevel < 1) save.battle.enemyLevel = save.campaign.pendingMatch.schoolLevel;
                            foreach (var unit in save.battle.friendlies.Concat(save.battle.enemies))
                            {
                                var source = save.campaign.roster.Concat(save.campaign.schools.SelectMany(s => s.roster)).FirstOrDefault(p => p.id == unit.Id);
                                if (unit.player.position == FieldPosition.Unknown && source != null) unit.player.position = source.position;
                                PlayerDevelopment.Normalize(unit.player);
                            }
                        }
                        return save;
                    }
                    LastError = "지원하지 않거나 손상된 저장 파일입니다.";
                }
                catch (Exception ex) { LastError = ex.Message; }
            }
            return null;
        }
    }
}
