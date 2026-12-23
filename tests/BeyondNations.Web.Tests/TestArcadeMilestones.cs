using System.Collections.Generic;
using Xunit;

using beyondnations;
using beyondnations.web;

namespace beyondnationstests.web {

    public class TestArcadeMilestones {
        private readonly List<string> announced = new List<string>();

        private static void gatherWood(Simulation simulation) {
            simulation.getPlayer().getInventory().addItem(ItemType.WOOD, ObjectiveCatalog.firstWoodTarget());
            Assert.True(simulation.getObjectiveTracker().evaluate(simulation));
        }

        [Fact]
        public void testAnObjectiveIsAnnouncedOnceWhenItIsDoneAndNotBefore() {
            Simulation simulation = new Simulation(new GameConfig());
            ArcadeMilestones milestones = new ArcadeMilestones(announced.Add);
            milestones.watch(simulation);
            milestones.watch(simulation);
            Assert.Empty(announced);

            gatherWood(simulation);
            milestones.watch(simulation);
            milestones.watch(simulation);
            Assert.Equal(new[] { "gathered-wood" }, announced);
        }

        [Fact]
        public void testWhatAWorldHadAlreadyDoneIsNotAnnounced() {
            Simulation loaded = new Simulation(new GameConfig());
            gatherWood(loaded);
            ArcadeMilestones milestones = new ArcadeMilestones(announced.Add);
            milestones.watch(loaded);
            milestones.watch(loaded);
            Assert.Empty(announced);
        }

        [Fact]
        public void testWhatWasDoneWhileThePlayerWasAwayIsNotAnnounced() {
            Simulation simulation = new Simulation(new GameConfig());
            ArcadeMilestones milestones = new ArcadeMilestones(announced.Add);
            milestones.watch(simulation);
            gatherWood(simulation);
            milestones.takeAsRead(simulation);
            milestones.watch(simulation);
            Assert.Empty(announced);
        }

        [Fact]
        public void testNoWorldIsNothingToAnnounce() {
            new ArcadeMilestones(announced.Add).watch(null);
            Assert.Empty(announced);
        }

        [Fact]
        public void testTheCountedObjectivesAreOnesTheArcHas() {
            List<string> counted = new List<string>();
            foreach (Objective objective in ObjectiveCatalog.firstArc()) {
                string milestone = ArcadeMilestones.milestoneFor(objective.getId());
                if (milestone != null) {
                    counted.Add(milestone);
                }
            }
            Assert.Equal(new[] { "gathered-wood", "joined-nation", "founded-settlement", "built-stall", "village-era" }, counted);
        }
    }
}
