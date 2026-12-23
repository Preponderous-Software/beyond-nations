using System;

namespace beyondnations.web {

    /**
    * Play milestones for arcade: watches a world and says when this sitting
    * gets one of the opening objectives done, or wins. It only reads the
    * simulation. What a loaded save had already done is taken as read, and is
    * not announced again.
    */
    public class ArcadeMilestones {
        private readonly Action<string> announce;
        private Simulation watched;
        private int seen;
        private bool won;

        public ArcadeMilestones(Action<string> announce) {
            this.announce = announce;
        }

        /** The milestone an objective counts as, or null for one that is not counted. */
        public static string milestoneFor(string objectiveId) {
            switch (objectiveId) {
                case "gather-wood": return "gathered-wood";
                case "join-nation": return "joined-nation";
                case "found-settlement": return "founded-settlement";
                case "build-stall": return "built-stall";
                case "grow-nation": return "village-era";
                default: return null;
            }
        }

        /** Takes everything this world has done so far as read, announcing none of it. */
        public void takeAsRead(Simulation simulation) {
            watched = null;
            watch(simulation);
        }

        /** Call once a world is made or loaded, and again after it advances. */
        public void watch(Simulation simulation) {
            if (simulation == null) {
                return;
            }
            ObjectiveTracker tracker = simulation.getObjectiveTracker();
            bool isWon = VictoryRules.isVictory(simulation.getEraTracker().getOutcome());
            if (simulation != watched) {
                watched = simulation;
                seen = tracker.getCompletedCount();
                won = isWon;
                return;
            }
            while (seen < tracker.getCompletedCount()) {
                string milestone = milestoneFor(tracker.getObjectives()[seen++].getId());
                if (milestone != null) {
                    announce(milestone);
                }
            }
            if (isWon && !won) {
                won = true;
                announce("won-game");
            }
        }
    }
}
