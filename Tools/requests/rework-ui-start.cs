var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app == null || app.save == null) throw new System.InvalidOperationException("Playable app was not found.");
UnityEditor.SessionState.SetString("Dugout.SchoolReworkSnapshot", UnityEngine.JsonUtility.ToJson(app.save));
app.save = new Dugout.GameSave { campaign = Dugout.CampaignEngine.NewGame(2026) };
var campaign = new Dugout.CampaignEngine(app.State);
typeof(Dugout.DugoutApp).GetField("campaign", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, campaign);
typeof(Dugout.DugoutApp).GetField("currentPage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, "home");
app.Render();
return new { version = app.State.version, players = app.State.roster.Count, eventPlayer = app.State.romanceEventPlayerId, schoolLevels = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(app.State.schools, s => s.name + " Lv." + s.level)) };
