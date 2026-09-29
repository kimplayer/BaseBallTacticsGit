using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Dugout.Tests
{
    public class CanvasMigrationTests
    {
        const string PrefabPath = "Assets/Dugout/Prefabs/Canvas/DugoutCanvas.prefab";
        DugoutBalance balance, previousBalance;
        SchoolCatalog catalog, previousCatalog;
        GameObject instance;

        [SetUp] public void SetUp()
        {
            previousBalance = DugoutBalance.Override; previousCatalog = SchoolCatalog.Override;
            balance = ScriptableObject.CreateInstance<DugoutBalance>(); catalog = ScriptableObject.CreateInstance<SchoolCatalog>();
            DugoutBalance.Override = balance; SchoolCatalog.Override = catalog;
        }
        [TearDown] public void TearDown()
        {
            if (instance != null) Object.DestroyImmediate(instance);
            DugoutBalance.Override = previousBalance; SchoolCatalog.Override = previousCatalog;
            Object.DestroyImmediate(balance); Object.DestroyImmediate(catalog);
        }
        CanvasApp App()
        {
            instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            var app = instance.GetComponent<CanvasApp>();
            app.Initialize(new GameSave { campaign = CampaignEngine.NewGame() });
            return app;
        }

        [Test] public void PrefabContainsSixEditablePagesAndAllBattleReferences()
        {
            var app = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<CanvasApp>();
            Assert.That(app.pages.Length, Is.EqualTo(6));
            Assert.That(app.pages.Select(p => p.page).Distinct().Count(), Is.EqualTo(6));
            Assert.That(app.battleView.slots.Length, Is.EqualTo(12));
            Assert.That(app.battleView.skills.Length, Is.EqualTo(9));
            Assert.That(app.pages.First(p => p.page == ClubPage.Roster).formation.Length, Is.EqualTo(8));
            foreach (var command in app.GetComponentsInChildren<CanvasCommand>(true))
            {
                Assert.That(command.owner, Is.EqualTo(app));
                Assert.That(command.button.onClick.GetPersistentEventCount(), Is.EqualTo(1));
            }
            Assert.That(app.balance, Is.Not.Null); Assert.That(app.schools, Is.Not.Null);
        }

        [Test] public void RenderPreservesDesignerLayoutColorsAndStaticHeadings()
        {
            var app = App(); var home = app.pages.First(p => p.page == ClubPage.Home);
            var button = app.GetComponentsInChildren<CanvasCommand>(true).First(c => c.command == ClubCommand.Train).button;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(77, -99); button.GetComponent<Image>().color = Color.magenta;
            home.heading.text = "Designer heading"; home.heading.fontSize = 47;
            int id = button.GetInstanceID();
            app.Navigate(ClubPage.Roster); app.Navigate(ClubPage.Home); app.Render();
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(77, -99)));
            Assert.That(button.GetComponent<Image>().color, Is.EqualTo(Color.magenta));
            Assert.That(button.GetInstanceID(), Is.EqualTo(id));
            Assert.That(home.heading.text, Is.EqualTo("Designer heading")); Assert.That(home.heading.fontSize, Is.EqualTo(47));
        }

        [Test] public void RepeatedRenderingReusesCardsAndPreservesAddedDecoration()
        {
            var app = App(); var list = app.pages.First(p => p.page == ClubPage.Home).list;
            var card = list.items[0];
            var decoration = new GameObject("Designer decoration", typeof(RectTransform)); decoration.transform.SetParent(list.transform, false);
            app.Render(); app.Render();
            Assert.That(list.items[0], Is.SameAs(card)); Assert.That(decoration != null, Is.True);
            Assert.That(decoration.transform.parent, Is.EqualTo(list.transform));
        }

        [Test] public void EverySerializedTextUsesBundledKoreanFont()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            foreach (var text in root.GetComponentsInChildren<Text>(true))
                Assert.That(AssetDatabase.GetAssetPath(text.font), Is.EqualTo("Assets/Dugout/Fonts/NanumGothic-Regular.ttf"), text.name);
        }

        [Test] public void EditableTrainingValuesControlCostGrowthAndRecovery()
        {
            balance.trainingCost = 17; balance.trainingMaterials = 2; balance.statGrowth = 9;
            balance.trainingXp = 0; balance.trainingConditionCost = 7; balance.restRecovery = 11;
            var game = new CampaignEngine(CampaignEngine.NewGame()); var p = game.State.roster[0];
            p.aptitude = TrainingStat.HP; int stat = p.stats.defense, funds = game.State.funds, materials = game.State.materials;
            Assert.That(game.Train(p.id, TrainingStat.Defense), Is.True);
            Assert.That(p.stats.defense, Is.EqualTo(stat + 9)); Assert.That(game.State.funds, Is.EqualTo(funds - 17));
            Assert.That(game.State.materials, Is.EqualTo(materials - 2));
            p.condition = 30; Assert.That(game.Rest(new[] { p.id }), Is.True); Assert.That(p.condition, Is.EqualTo(41));
        }

        [Test] public void EditableSkillCostControlsReservationAndEnemyBudget()
        {
            foreach (var skill in balance.skills) skill.ap = 6;
            var game = new CampaignEngine(CampaignEngine.NewGame());
            var match = game.CreateMatchSpec("relay", true);
            var battle = BattleEngine.Create(match.allies, match.allyBench, MatchFlow.Opponents(match, 1), match.style, 1, 2026, 3);
            Assert.That(SkillBook.Cost(SkillId.Single), Is.EqualTo(6));
            var actor = battle.friendlies.First(u => u.IsField && u.player.role == PlayerRole.Batter);
            Assert.That(BattleEngine.Plan(battle, new BattleAction { actorId=actor.Id, skill=SkillId.Single, targetId=battle.enemies[0].Id }, out _), Is.False);
            for (int ap=0; ap<=6; ap++)
            {
                battle.enemyAp=ap; BattleEngine.RefreshEnemyPlans(battle);
                Assert.That(battle.enemyPlans.Sum(p => p.Cost), Is.LessThanOrEqualTo(ap));
            }
        }

        [Test] public void SchoolSettingsAffectNewCampaignAndMatchCopiesOnly()
        {
            var definition = catalog.Find("fortress"); definition.schoolName = "Inspector School"; definition.initialLevel = 3; definition.matchHpMultiplier = 2;
            var game = new CampaignEngine(CampaignEngine.NewGame()); var school=game.GetSchool("fortress");
            Assert.That(school.name, Is.EqualTo("Inspector School")); Assert.That(school.level, Is.EqualTo(3));
            string original = JsonUtility.ToJson(school);
            var match = game.CreateMatchSpec("fortress", true);
            var enemy = match.enemies[0]; var source=school.roster.First(p => p.id==enemy.id);
            Assert.That(enemy.stats.hp, Is.EqualTo(source.stats.hp * 2)); Assert.That(enemy, Is.Not.SameAs(source));
            Assert.That(JsonUtility.ToJson(school), Is.EqualTo(original));
        }

        [Test] public void MissingSkillOverrideFallsBackToDefault()
        {
            balance.skills.Clear(); Assert.That(SkillBook.Cost(SkillId.HomeRun), Is.EqualTo(4));
            Assert.That(SkillBook.Cost(SkillId.Attack), Is.Zero);
        }

        [Test] public void SchoolStyleAlsoControlsItsGeneratedPlayers()
        {
            var original = CampaignEngine.NewGame().schools.First(s => s.id == "fortress").roster[0];
            catalog.Find("fortress").style = SchoolStyle.Slugger;
            var changed = CampaignEngine.NewGame().schools.First(s => s.id == "fortress").roster[0];
            Assert.That(changed.stats.power, Is.EqualTo(original.stats.power + 14));
            Assert.That(changed.stats.defense, Is.EqualTo(original.stats.defense - 18));
        }

        [Test] public void EnemyUsesAnInspectorPricedFreeSkillWithZeroAp()
        {
            balance.Skill(SkillId.Fastball).ap=0;
            var game=new CampaignEngine(CampaignEngine.NewGame()); var match=game.CreateMatchSpec("relay",true);
            var battle=BattleEngine.Create(match.allies,match.allyBench,MatchFlow.Opponents(match,1),match.style,1,2026,3);
            battle.enemyAp=0; BattleEngine.RefreshEnemyPlans(battle);
            Assert.That(battle.enemyPlans.Any(a=>a.skill==SkillId.Fastball),Is.True);
            Assert.That(battle.enemyPlans.Sum(a=>a.Cost),Is.Zero);
        }
    }
}
