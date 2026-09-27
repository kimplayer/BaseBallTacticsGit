var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
app.StartMatch("relay", true);
if (app.Battle == null) throw new System.InvalidOperationException("Battle did not start.");
return new { level = app.Battle.enemyLevel, allies = app.Battle.friendlies.Count, enemies = app.Battle.enemies.Count, phase = app.Battle.phase.ToString() };
