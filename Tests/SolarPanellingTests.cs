using System.Collections.Generic;
using System.Linq;
using DevTools.Testing;
using RimWorld;
using Verse;

namespace VGESolarPanelImproved.Tests
{
    /// <summary>
    /// The patches in 1.6/Patches/VGE.xml (also loaded on 1.7) reached VGE's defs, and everything they must not touch is
    /// still VGE's value. Unpatched VGE: 10 gravlite panels, 50 HP, subscaffold behind StandardGravtech.
    /// </summary>
    [TestFixture(TestType.Playing)]
    public class SolarPanellingTests
    {
        private const string ModId = "adherry.gravship.solar";
        private const string VgeId = "vanillaexpanded.gravship";

        private readonly List<Thing> spawned = new List<Thing>();

        private static ThingDef Panelling => DefDatabase<ThingDef>.GetNamedSilentFail("VGE_SolarPanelling");
        private static TerrainDef Subscaffold => DefDatabase<TerrainDef>.GetNamedSilentFail("VGE_GravshipSubscaffold");
        private static ThingDef GravlitePanel => DefDatabase<ThingDef>.GetNamedSilentFail("GravlitePanel");

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (!spawned[i].Destroyed)
                {
                    spawned[i].Destroy(DestroyMode.Vanish);
                }
            }
            spawned.Clear();
        }

        // ---- preconditions -------------------------------------------------------------------------------------

        [Test]
        public void ModAndVgeAreActive()
        {
            Expect.IsTrue(ModsConfig.IsActive(ModId), $"{ModId} should be active");
            Expect.IsTrue(ModsConfig.IsActive(VgeId), $"{VgeId} (required dependency) should be active");
        }

        [Test]
        public void PatchedDefsExist()
        {
            Expect.IsNotNull(Panelling, "VGE should define ThingDef VGE_SolarPanelling");
            Expect.IsNotNull(Subscaffold, "VGE should define TerrainDef VGE_GravshipSubscaffold");
            Expect.IsNotNull(GravlitePanel, "Odyssey should define ThingDef GravlitePanel");
            Expect.IsNotNull(DefDatabase<ResearchProjectDef>.GetNamedSilentFail("BasicGravtech"),
                "Odyssey should define ResearchProjectDef BasicGravtech");
        }

        // ---- solar panelling cost ------------------------------------------------------------------------------

        [Test]
        public void PanellingCostsTwoGravlitePanels()
        {
            Expect.AreEqual(2, CostOf(Panelling.costList, GravlitePanel),
                "VGE_SolarPanelling should cost 2 gravlite panels (VGE: 10)");
        }

        [Test]
        public void PanellingStillCostsOneComponent()
        {
            Expect.AreEqual(1, CostOf(Panelling.costList, ThingDefOf.ComponentIndustrial),
                "VGE_SolarPanelling should still cost 1 industrial component");
            Expect.AreEqual(2, Panelling.costList.Count,
                "VGE_SolarPanelling should cost exactly gravlite panels + components, got: "
                + string.Join(", ", Panelling.costList.Select(c => $"{c.thingDef.defName} x{c.count}")));
        }

        [Test]
        public void PanellingIsNotMadeFromStuff()
        {
            Expect.IsFalse(Panelling.MadeFromStuff, "VGE_SolarPanelling should not need stuff");
        }

        // ---- solar panelling hit points ------------------------------------------------------------------------

        [Test]
        public void PanellingDefHas150MaxHitPoints()
        {
            Expect.AreApproximatelyEqual(150f, Panelling.GetStatValueAbstract(StatDefOf.MaxHitPoints),
                "VGE_SolarPanelling should have 150 max hit points (VGE: 50)");
        }

        [Test]
        public void SpawnedPanellingHas150HitPoints()
        {
            Map map = Find.CurrentMap;
            IntVec3 cell = FreeCell(map);
            Thing panel = ThingMaker.MakeThing(Panelling);
            panel.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(panel, cell, map);
            spawned.Add(panel);

            Expect.AreEqual(150, panel.MaxHitPoints, "a spawned solar panelling should have 150 max hit points");
            Expect.AreEqual(150, panel.HitPoints, "a new solar panelling should spawn at full 150 hit points");
        }

        [Test]
        public void PanellingKeepsVgeStatsAndPower()
        {
            Expect.AreApproximatelyEqual(1000f, Panelling.GetStatValueAbstract(StatDefOf.WorkToBuild),
                "VGE_SolarPanelling work to build should stay 1000");
            Expect.AreApproximatelyEqual(0.7f, Panelling.GetStatValueAbstract(StatDefOf.Flammability),
                "VGE_SolarPanelling flammability should stay 0.7");
            CompProperties_Power power = Panelling.GetCompProperties<CompProperties_Power>();
            Expect.IsNotNull(power, "VGE_SolarPanelling should keep its power comp");
            Expect.AreApproximatelyEqual(-200f, power.PowerConsumption,
                "VGE_SolarPanelling should still produce 200 W (basePowerConsumption -200)");
            Expect.IsTrue(Panelling.researchPrerequisites != null
                    && Panelling.researchPrerequisites.Any(r => r.defName == "VGE_GravshipPower"),
                "VGE_SolarPanelling should still need research VGE_GravshipPower");
        }

        // ---- subscaffold research ------------------------------------------------------------------------------

        [Test]
        public void SubscaffoldNeedsBasicGravtech()
        {
            Expect.IsTrue(HasResearch(Subscaffold, "BasicGravtech"),
                "VGE_GravshipSubscaffold should need BasicGravtech, got: " + Research(Subscaffold));
        }

        [Test]
        public void SubscaffoldNoLongerNeedsStandardGravtech()
        {
            Expect.IsFalse(HasResearch(Subscaffold, "StandardGravtech"),
                "VGE_GravshipSubscaffold should not need StandardGravtech any more, got: " + Research(Subscaffold));
        }

        [Test]
        public void SubscaffoldHasOneResearchPrerequisite()
        {
            Expect.AreEqual(1, Subscaffold.researchPrerequisites?.Count ?? 0,
                "VGE_GravshipSubscaffold should have exactly one research prerequisite, got: " + Research(Subscaffold));
        }

        [Test]
        public void SubscaffoldStillCostsOneGravlitePanel()
        {
            Expect.AreEqual(1, CostOf(Subscaffold.costList, GravlitePanel),
                "VGE_GravshipSubscaffold should still cost 1 gravlite panel");
        }

        // ---- helpers -------------------------------------------------------------------------------------------

        private static int CostOf(List<ThingDefCountClass> costList, ThingDef thing)
        {
            return costList?.Where(c => c.thingDef == thing).Sum(c => c.count) ?? 0;
        }

        private static bool HasResearch(BuildableDef def, string research)
        {
            return def.researchPrerequisites != null && def.researchPrerequisites.Any(r => r.defName == research);
        }

        private static string Research(BuildableDef def)
        {
            return def.researchPrerequisites == null
                ? "(none)"
                : "[" + string.Join(", ", def.researchPrerequisites.Select(r => r.defName)) + "]";
        }

        private static IntVec3 FreeCell(Map map)
        {
            return map.AllCells.First(c => c.InBounds(map) && !c.InNoBuildEdgeArea(map) && c.Standable(map)
                && !c.Fogged(map) && c.GetFirstBuilding(map) == null && c.GetFirstItem(map) == null
                && c.GetFirstPawn(map) == null);
        }
    }
}
