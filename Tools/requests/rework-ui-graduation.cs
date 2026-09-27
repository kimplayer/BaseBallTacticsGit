var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var train = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text.StartsWith("훈련 확정"));
int before = app.State.roster[0].stats.power;
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = train; train.SendEvent(e); }
if (app.State.roster[0].stats.power <= before || app.State.slots != 2) throw new System.InvalidOperationException("Training UI did not apply growth and cost.");
var game = (Dugout.CampaignEngine)typeof(Dugout.DugoutApp).GetField("campaign", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(app);
var graduate = app.State.roster[0]; graduate.appearances = 3; graduate.career.damage = 500; graduate.career.prevented = 180; graduate.career.support = 12; graduate.career.officialWins = 2;
app.State.semester = 2; app.State.week = 6; app.State.slots = 0; app.State.scheduledMatchCompleted = true;
if (!game.AdvanceWeek()) throw new System.InvalidOperationException(game.LastMessage);
if (game.GetPlayer(graduate.id) != null || app.State.unlocks.Count < 4) throw new System.InvalidOperationException("Graduation did not end player and unlock school.");
typeof(Dugout.DugoutApp).GetField("currentPage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, "alumni");
app.Render();
return new { graduate = graduate.name, available = app.State.unlocks.Count, alumni = app.State.alumni.Count, year = app.State.year };
