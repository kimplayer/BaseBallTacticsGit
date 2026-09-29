var app=UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var restored=UnityEngine.JsonUtility.FromJson<Dugout.GameSave>(System.IO.File.ReadAllText("Logs/before-canvas-verification-20260929.json"));
if (restored.campaign.pendingMatch!=null && string.IsNullOrEmpty(restored.campaign.pendingMatch.id)) restored.campaign.pendingMatch=null;
if (!restored.inBattle) restored.battle=null;
app.Initialize(restored);
if (!Dugout.SaveStore.Save(restored)) throw new System.InvalidOperationException(Dugout.SaveStore.LastError);
return new { restored=true, year=app.State.year, semester=app.State.semester, week=app.State.week, funds=app.State.funds, slots=app.State.slots, players=app.State.roster.Count, inBattle=app.save.inBattle };
