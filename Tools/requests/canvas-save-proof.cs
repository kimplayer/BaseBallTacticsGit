var baseline=UnityEngine.JsonUtility.FromJson<Dugout.GameSave>(System.IO.File.ReadAllText("Logs/before-canvas-verification-20260929.json"));
var current=Dugout.SaveStore.Load();
new Dugout.CampaignEngine(baseline.campaign);
if (!baseline.inBattle) baseline.battle=null;
bool same=UnityEngine.JsonUtility.ToJson(baseline)==UnityEngine.JsonUtility.ToJson(current);
return new { savedProgressUnchanged=same, year=current.campaign.year, semester=current.campaign.semester, week=current.campaign.week, funds=current.campaign.funds, slots=current.campaign.slots, players=current.campaign.roster.Count, inBattle=current.inBattle };
