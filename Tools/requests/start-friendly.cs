var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app == null) return "No active app";
UnityEditor.SessionState.SetString("Dugout.ValidationSnapshot", UnityEngine.JsonUtility.ToJson(app.save));
app.StartMatch("fortress", true);
return new { page = app.CurrentPage, phase = app.Battle.phase.ToString(), allies = app.Battle.friendlies.Count, enemies = app.Battle.enemies.Count };
