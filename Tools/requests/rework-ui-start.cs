var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app == null || app.save == null) throw new System.InvalidOperationException("Playable app was not found.");
// This rework's pre-change backup survives editor restarts and interrupted validation turns.
string originalPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Logs/before-school-rework-20260927-192916.json");
UnityEditor.SessionState.SetString("Dugout.SchoolReworkSnapshot", System.IO.File.ReadAllText(originalPath));
app.save = new Dugout.GameSave { campaign = Dugout.CampaignEngine.NewGame(2026) };
var campaign = new Dugout.CampaignEngine(app.State);
typeof(Dugout.DugoutApp).GetField("campaign", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, campaign);
typeof(Dugout.DugoutApp).GetField("currentPage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, "home");
app.Render();
return new { version = app.State.version, players = app.State.roster.Count, eventPlayer = app.State.romanceEventPlayerId, schoolLevels = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(app.State.schools, s => s.name + " Lv." + s.level)) };
