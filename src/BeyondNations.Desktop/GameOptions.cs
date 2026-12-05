using System;
using System.Globalization;

namespace beyondnations.desktop {

    /**
    * How the host should run. Everything here has a working default, so
    * `dotnet run --project src/BeyondNations.Desktop` needs no arguments.
    */
    public class GameOptions {
        public int Width = 1280;
        public int Height = 720;
        public bool VSync = true;

        /**
        * Simulation rate, independent of frame rate. Unity's default fixed step
        * was 0.02 seconds, which is 50 a second; that cadence is preserved so
        * tick-driven behaviour keeps its current timing.
        */
        public int TicksPerSecond = 50;

        /**
        * Upper bound on how many fixed steps one frame may run to catch up after
        * a stall, so a long pause cannot spiral.
        */
        public int MaxCatchUpSteps = 5;

        /**
        * Run this many frames and exit. Zero means run until closed. This is what
        * makes the host checkable without a person watching a window.
        */
        public int ExitAfterFrames = 0;

        /**
        * World seed. Zero means pick one, matching GameConfig. --seed takes a
        * number or any text, which WorldSeed hashes to one (docs/SHARING.md).
        */
        public int Seed = 0;

        /**
        * The seed as it was given, "Ironvale" or "42", which the New World
        * screen opens with. Null when no --seed was passed.
        */
        public string SeedText = null;

        /**
        * Resize the window part-way through the run. This exists so that resize
        * handling can be exercised without a person dragging a window corner.
        */
        public bool SmokeResize = false;

        /**
        * Take a screenshot once this many frames have rendered, then continue
        * running. Zero disables it. This is what makes the screenshot path
        * (glReadPixels -> PNG) checkable headlessly, without a person pressing
        * the screenshot key against a visible window. See #224.
        */
        public int ScreenshotAfterFrames = 0;

        /**
        * Fixed steps every frame runs, ignoring the wall clock (FixedStepClock),
        * so a staged screenshot shows the same scene for the same seed and frame
        * count however loaded the machine is. -1, the default, means 1 when
        * --screenshot-after-frames is given and 0 (follow the wall clock, as
        * normal play and staged play do) otherwise; --lockstep N sets it.
        */
        public int LockstepSteps = -1;

        /**
        * Record draw calls, frame times and render-loop allocation, and print
        * them on shutdown. The instanced renderer makes claims about scale and
        * about allocating nothing per object; this is how a run proves them.
        */
        public bool RenderStats = false;

        /**
        * Start at this render distance instead of the configured one, stepped
        * through the same increase and decrease Page Up and Page Down use and
        * so subject to the same bounds. Zero keeps the configured value. This
        * is what lets a run at fifty and a run at a thousand be compared
        * without anybody holding a key down. See #219.
        */
        public int RenderDistance = 0;

        /**
        * Submit everything, culling nothing. The counterfactual for the
        * culling claim: the same world drawn with the culler off says how much
        * work it was actually saving.
        */
        public bool NoCulling = false;

        /**
        * Skip world-space nametags. Exists so that a run with labels can be
        * compared against one without, which is how the label rendering is
        * shown to put pixels on screen at all. See #222.
        */
        public bool NoLabels = false;

        /**
        * Which screen the game opens on. The Unity build always opened on the
        * title screen; naming another is how each screen is rendered and
        * checked without a person clicking through to it. See #221.
        */
        public ScreenType StartScreen = ScreenType.TITLE;

        /**
        * Start with the debug overlay already on, which F1 otherwise toggles.
        */
        public bool DebugMode = false;

        /**
        * Open in first person rather than the trailing third-person view the
        * Unity build had. V toggles the same camera mid-run; this exists so a
        * screenshot of the first-person framing can be taken without a person
        * pressing it. See #173.
        */
        public bool FirstPerson = false;

        /**
        * Send nothing to trace this run, whatever settings.json says. The
        * one-run counterpart of "usageReporting": { "enabled": false }; see
        * UsageReporting and the README's "Usage reporting" section.
        */
        public bool NoUsageReporting = false;

        // --- #280 ---
        /**
        * The time of day a new world starts at, in [0, 1): 0.25 sunrise, 0.5
        * noon, 0.75 sunset. Negative keeps TimeOfDay's default.
        */
        public float TimeOfDay = -1f;
        // --- end #280 ---

        /**
        * Open on the first day of this season rather than of spring, by
        * moving the clock on before the world is generated
        * (SeasonCalendar.advanceClockTo). Null starts in spring.
        */
        public Season? StartSeason = null;

        /**
        * Open with a lived-in settlement already standing ahead of the player:
        * a nation, a full market, merchants and residents. Exists so that what
        * a town looks like can be screenshotted without an hour of play; see
        * SettlementShowcase.
        */
        public bool StageSettlement = false;
        public bool StageOutpost = false;
        /** As StageOutpost, with the second settlement given to a member and the player outside it (#176). */
        public bool StageHoldings = false;
        /** Open in the wilds with a dog following, a cat staying and a wild dog ahead (docs/PETS.md, PetsShowcase). */
        public bool StagePets = false;

        /**
        * Replays the feedback effects every couple of seconds -- chips,
        * floating "+5 wood", buildings rising, the objective flash -- without
        * touching the world, so they can be screenshotted headless. See
        * FeelDirector.stageDemo.
        */
        public bool StageFeel = false;

        /**
        * How much larger than its design size to draw the UI. 0, the default,
        * uses the monitor's content scale (150 % in Windows display settings
        * is 1.5); anything from 1 to 4 overrides it.
        */
        public float UiScale = 0f;

        /**
        * Opens the game with the player leading a nation that has two
        * neighbours, one friendly and one hostile and besieging it, and the
        * player standing at the border. See DiplomacyShowcase.
        */
        public bool StageDiplomacy = false;
        // open with a world event's choice sheet up (worldevents/)
        public bool StageEvent = false;

        /**
        * As StageDiplomacy, with the player on the point of starving, so the
        * first tick passes the rule to an heir and opens the succession
        * screen (realm/Succession).
        */
        public bool StageSuccession = false;

        /**
        * Opens the game with the player leading a nation whose village can
        * send caravans, a trading neighbour, and one of its caravans on the
        * road just ahead of the player. See TradeShowcase.
        */
        public bool StageTrade = false;

        /**
        * As StageTrade, with the player already standing in the trading
        * neighbour's market, whose merchant has coins and wood: the market
        * panel (Trade at Market) is one press away. See TradeShowcase.stageMarket.
        */
        public bool StageMarket = false;

        /**
        * As StageTrade, with the player standing in their own village with
        * a load to send that the neighbour cannot pay for in full (#485,
        * #486). See TradeShowcase.stageCaravan.
        */
        public bool StageCaravan = false;

        /**
        * The player's nation's first camp, in the Camp era, with residents
        * about: Send Caravan locked (#479). See TradeShowcase.stageCamp.
        */
        public bool StageCamp = false;

        /**
        * As StageDiplomacy, with the nation's one trader at work and another
        * serf beside the player, so Appoint Trader shows greyed with its
        * reason, and a neighbour twice the player's strength at +35 (#487,
        * #478). See TraderShowcase.
        */
        public bool StageTrader = false;

        /**
        * Opens a world whose run has just ended -- a Prosperity victory in
        * the Kingdom era, or a collapse -- on the end-of-run screen. See
        * EndingShowcase.
        */
        public bool StageVictory = false;
        public bool StageDefeat = false;

        /**
        * Neither save nor offer to load this run: no autosave, no save on
        * quit, no Continue or Load. For automated runs that should leave a
        * player's saves alone. See docs/SAVES.md.
        */
        public bool NoSaves = false;
        /**
        * --all-unlocked: the whole HUD from the first second, with no unlock
        * cards (HudUnlocks.allUnlocked), for captures and for players who
        * know the game.
        */
        public bool AllUnlocked = false;

        /**
        * Open straight into the most recently saved world, as Continue on the
        * main menu does. Falls back to the main menu, saying why, when there
        * is no save to continue.
        */
        public bool Continue = false;

        /** --stage-journal [tab]: the Journal opens over the world on this tab. */
        public beyondnations.desktop.ui.journal.JournalTab StageJournalTab = beyondnations.desktop.ui.journal.JournalTab.Goals;
        /** --stage-journal tab:N: the N-th tile's card is open (from 1); 0 for none. */
        public int StageJournalCard = 0;

        /**
        * Where a playtesting agent reads the game (docs/PLAYTESTING.md):
        * state.json, rewritten about twice a second, and events.jsonl,
        * appended as things happen. Null, the default, writes nothing.
        */
        public string PlaytestOut = null;

        /**
        * Run the simulation this many ticks before the first frame, as fast as
        * it will go, so a world can be shown mid-game: nations founded,
        * settlements built, borders drawn. The same fixed steps the window
        * runs (and HistoryExport runs headless), just not waiting for the
        * clock. Zero, the default, starts the world as it is generated.
        */
        public int AdvanceTicks = 0;

        /**
        * Where to write a flyover: the camera leaves the player and glides
        * over the two closest settlements of different nations, the UI is
        * hidden, the world runs a fixed number of ticks a frame, every frame
        * is written there as a PNG, and the run exits after FlyoverFrames. Null,
        * the default, plays normally. The flyover shot in tools/capture/media.json
        * turns the frames into the README's GIF.
        */
        public string FlyoverOut = null;
        public int FlyoverFrames = 120;
        /** With FlyoverOut: circle the thickest stand of trees instead of gliding between settlements (#140). */
        public bool FlyoverOrbit = false;

        /** True when any --stage-* flag was given. */
        public bool isStaged() {
            return StageSettlement || StageOutpost || StageHoldings || StageFeel || StageDiplomacy || StageEvent
                || StageSuccession || StageTrade || StageMarket || StageCaravan || StageCamp || StageTrader
                || StageVictory || StageDefeat || StagePets;
        }

        /**
        * Whether the HUD starts with everything unlocked: --all-unlocked,
        * any --stage-* flag, or a world started part-way through
        * (--advance-ticks, --season), whose nations, settlements and season
        * a new game's first-steps HUD would hide (no Create or Join Nation,
        * no Talk).
        */
        public bool startsAllUnlocked() {
            return AllUnlocked || isStaged() || AdvanceTicks > 0 || StartSeason != null;
        }

        /**
        * The fixed steps each frame runs in lockstep, or 0 to follow the wall
        * clock: LockstepSteps when it was given, else 1 for a screenshot or
        * staged run and 0 for normal play.
        */
        public int lockstepStepsPerFrame() {
            if (LockstepSteps >= 0) {
                return LockstepSteps;
            }
            return ScreenshotAfterFrames > 0 ? 1 : 0;
        }

        public static GameOptions parse(string[] args) {
            GameOptions options = new GameOptions();
            for (int i = 0; i < args.Length; i++) {
                string arg = args[i];
                switch (arg) {
                    case "--width":            options.Width = intAfter(args, ref i, options.Width); break;
                    case "--height":           options.Height = intAfter(args, ref i, options.Height); break;
                    case "--ticks-per-second": options.TicksPerSecond = intAfter(args, ref i, options.TicksPerSecond); break;
                    case "--exit-after-frames":options.ExitAfterFrames = intAfter(args, ref i, options.ExitAfterFrames); break;
                    case "--screenshot-after-frames": options.ScreenshotAfterFrames = intAfter(args, ref i, options.ScreenshotAfterFrames); break;
                    case "--lockstep":         options.LockstepSteps = intAfter(args, ref i, options.LockstepSteps); break;
                    case "--seed":
                        options.SeedText = textAfter(args, ref i);
                        options.Seed = WorldSeed.fromText(options.SeedText);
                        break;
                    case "--no-vsync":         options.VSync = false; break;
                    case "--smoke-resize":     options.SmokeResize = true; break;
                    case "--render-stats":     options.RenderStats = true; break;
                    case "--render-distance":  options.RenderDistance = intAfter(args, ref i, options.RenderDistance); break;
                    case "--no-culling":       options.NoCulling = true; break;
                    case "--no-labels":        options.NoLabels = true; break;
                    case "--debug-mode":       options.DebugMode = true; break;
                    case "--stage-settlement": options.StageSettlement = true; break;
                    case "--stage-outpost":    options.StageOutpost = true; break;
                    case "--stage-pets":       options.StagePets = true; break;
                    case "--stage-holdings":   options.StageHoldings = true; break;
                    case "--stage-diplomacy":  options.StageDiplomacy = true; break;
                    case "--stage-feel":       options.StageFeel = true; break;
                    case "--stage-succession": options.StageDiplomacy = true; options.StageSuccession = true; break;
                    case "--stage-event":      options.StageEvent = true; break;
                    case "--stage-trade":      options.StageTrade = true; break;
                    case "--stage-market":     options.StageMarket = true; break;
                    case "--stage-caravan":    options.StageCaravan = true; break;
                    case "--stage-camp":       options.StageCamp = true; break;
                    case "--stage-trader":     options.StageTrader = true; break;
                    case "--stage-victory":    options.StageVictory = true; break;
                    case "--stage-defeat":     options.StageDefeat = true; break;
                    case "--stage-journal":
                        // the Journal over the world, on a tab when one follows
                        options.StartScreen = ScreenType.JOURNAL;
                        options.StageJournalTab = journalTabAfter(args, ref i, out options.StageJournalCard);
                        beyondnations.desktop.ui.screens.JournalScreen.requestTab(options.StageJournalTab, options.StageJournalCard);
                        break;
                    case "--first-person":     options.FirstPerson = true; break;
                    case "--no-usage-reporting": options.NoUsageReporting = true; break;
                    case "--no-saves":         options.NoSaves = true; break;
                    case "--all-unlocked":     options.AllUnlocked = true; break;
                    case "--continue":         options.Continue = true; break;
                    case "--start-screen":     options.StartScreen = screenAfter(args, ref i); break;
                    case "--time-of-day":      options.TimeOfDay = timeOfDayAfter(args, ref i); break;
                    case "--season":           options.StartSeason = seasonAfter(args, ref i); break;
                    case "--ui-scale":         options.UiScale = uiScaleAfter(args, ref i); break;
                    case "--playtest-out":     options.PlaytestOut = textAfter(args, ref i); break;
                    case "--advance-ticks":    options.AdvanceTicks = intAfter(args, ref i, options.AdvanceTicks); break;
                    case "--flyover-out":      options.FlyoverOut = textAfter(args, ref i); break;
                    case "--flyover-orbit":    options.FlyoverOrbit = true; break;
                    case "--flyover-frames":   options.FlyoverFrames = intAfter(args, ref i, options.FlyoverFrames); break;
                    case "--help":
                    case "-h":
                        printUsage();
                        System.Environment.Exit(0);
                        break;
                    default:
                        Console.Error.WriteLine("unknown argument: " + arg);
                        printUsage();
                        System.Environment.Exit(2);
                        break;
                }
            }
            return options;
        }

        /**
        * The tab after --stage-journal, when the next argument names one
        * (goals, chronicle, era, inventory or nation, optionally with :N for
        * the N-th tile's card open); Goals otherwise, and the next argument
        * is left for the parser.
        */
        private static beyondnations.desktop.ui.journal.JournalTab journalTabAfter(string[] args, ref int i, out int card) {
            card = 0;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) {
                if (!beyondnations.desktop.ui.journal.JournalTabs.tryParseStage(args[i + 1], out beyondnations.desktop.ui.journal.JournalTab tab, out card)) {
                    Console.Error.WriteLine("unknown journal tab: " + args[i + 1] + " (expected " + string.Join(", ", beyondnations.desktop.ui.journal.JournalTabs.Names) + ", optionally with :N)");
                    System.Environment.Exit(2);
                }
                i++;
                return tab;
            }
            return beyondnations.desktop.ui.journal.JournalTab.Goals;
        }

        private static Season seasonAfter(string[] args, ref int i) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            switch (args[i].ToLowerInvariant()) {
                case "spring": return Season.SPRING;
                case "summer": return Season.SUMMER;
                case "autumn": return Season.AUTUMN;
                case "winter": return Season.WINTER;
            }
            Console.Error.WriteLine("unknown season: " + args[i] + " (expected spring, summer, autumn or winter)");
            System.Environment.Exit(2);
            return Season.SPRING;
        }

        private static ScreenType screenAfter(string[] args, ref int i) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            switch (args[i].ToLowerInvariant()) {
                case "title":     return ScreenType.TITLE;
                case "main-menu": return ScreenType.MAIN_MENU;
                case "config":    return ScreenType.CONFIG;
                case "world":     return ScreenType.WORLD;
                case "pause":     return ScreenType.PAUSE;
                case "inventory": return ScreenType.INVENTORY;
                case "controls":  return ScreenType.CONTROLS;
                case "nations":   return ScreenType.NATIONS;
                case "crafting":  return ScreenType.CRAFTING;
                case "load":      return ScreenType.LOAD;
                case "laws":
                    // the nations screen, opened on its Laws tab
                    beyondnations.desktop.ui.screens.NationScreen.startOnLaws = true;
                    return ScreenType.NATIONS;
                case "members":
                    // the nations screen, opened on its Members tab
                    beyondnations.desktop.ui.screens.NationScreen.startOnMembers = true;
                    return ScreenType.NATIONS;
                case "manage":
                    // the nations screen, opened on its Manage tab
                    beyondnations.desktop.ui.screens.NationScreen.startOnManage = true;
                    return ScreenType.NATIONS;
                case "settlement":
                    // the settlement screen (#178), on the settlement the player is in or nearest to
                    return ScreenType.SETTLEMENT;
                case "journal":   return ScreenType.JOURNAL;
                case "new-world": return ScreenType.NEW_WORLD;
                case "share":     return ScreenType.SHARE;
            }
            Console.Error.WriteLine("unknown screen: " + args[i] + " (expected title, main-menu, config, world, pause, inventory, controls, nations, laws, members, manage, settlement, crafting, journal, load, new-world or share)");
            System.Environment.Exit(2);
            return ScreenType.TITLE;
        }

        // --- #280 ---
        private static float timeOfDayAfter(string[] args, ref int i) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            float parsed;
            if (!float.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                || float.IsNaN(parsed) || parsed < 0f || parsed >= 1f) {
                Console.Error.WriteLine("time of day must be a number in [0, 1): " + args[i]);
                System.Environment.Exit(2);
            }
            return parsed;
        }
        // --- end #280 ---

        private static float uiScaleAfter(string[] args, ref int i) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            float parsed;
            if (!float.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                    || float.IsNaN(parsed) || parsed < 1f || parsed > 4f) {
                Console.Error.WriteLine("ui scale must be a number from 1 to 4: " + args[i]);
                System.Environment.Exit(2);
            }
            return parsed;
        }

        private static string textAfter(string[] args, ref int i) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            return args[i];
        }

        private static int intAfter(string[] args, ref int i, int fallback) {
            if (i + 1 >= args.Length) {
                Console.Error.WriteLine("missing value after " + args[i]);
                System.Environment.Exit(2);
            }
            i++;
            int parsed;
            if (!int.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) {
                Console.Error.WriteLine("not a number: " + args[i]);
                System.Environment.Exit(2);
            }
            return parsed;
        }

        /**
        * The text --help prints, returned rather than written so that it can be
        * read back and checked against the switch block above. It used to be a
        * run of Console.WriteLine calls with no way to assert on it, and four
        * options had gone missing from it unnoticed (#249).
        */
        public static string getUsageText() {
            return string.Join(System.Environment.NewLine, new string[] {
                "Beyond Nations",
                "",
                "  --width N               window width          (default 1280)",
                "  --height N              window height         (default 720)",
                "  --ticks-per-second N    simulation rate       (default 50)",
                "  --exit-after-frames N   render N frames then exit; 0 runs until closed",
                "  --screenshot-after-frames N  take a screenshot once N frames have rendered; 0 disables",
                "  --lockstep N            run exactly N ticks a frame, ignoring the clock (default 1 with",
                "                          --screenshot-after-frames or --stage-*, so staged shots repeat; 0 = real time)",
                "  --seed S                world seed: a number, or any text (hashed to one); 0 picks one",
                "  --no-vsync              do not wait for vertical sync",
                "  --smoke-resize          resize part-way through, to exercise resize handling",
                "  --render-stats          report draw calls, frame times and allocation on exit",
                "  --render-distance N     start at this render distance; 0 keeps the configured one",
                "  --no-culling            submit every primitive, culling nothing",
                "  --no-labels             draw no world-space nametags",
                "  --first-person          open in first person; V toggles the view mid-run",
                "  --no-usage-reporting    send nothing to trace this run (see README, Usage reporting)",
                "  --no-saves              do not autosave, save on quit or offer saved worlds this run",
                "  --all-unlocked          show the whole HUD from the start, with no unlock cards",
                "  --continue              open in the most recently saved world (Continue on the main menu)",
                "  --debug-mode            open with the F1 debug overlay already on",
                "  --stage-settlement      open with a lived-in settlement standing ahead of the player",
                "  --stage-outpost         open leading a Village-era nation with two settlements",
                "  --stage-holdings        as --stage-outpost, the second settlement held by a member",
                "  --stage-pets            open in the wilds with a dog following, a cat staying and a wild dog ahead",
                "  --stage-diplomacy       open leading a nation between a friendly and a hostile neighbour",
                "  --stage-feel            replay the feedback effects (chips, +5 wood, rising buildings) for screenshots",
                "  --stage-event           open with a world event waiting on a choice (with --stage-diplomacy, one for your nation)",
                "  --stage-victory         open on the end-of-run screen of a won run (--stage-defeat: a lost one)",
                "  --stage-journal [tab]   open on the Journal over the world (goals, chronicle, era, inventory or nation)",
                "  --stage-succession      as --stage-diplomacy, with the player about to die and an heir to take over",
                "  --start-screen NAME     open on title, main-menu, config, world, pause, inventory, controls, nations, laws, members, manage, settlement, crafting, load, new-world or share",
                "  --stage-trade           open beside a trade caravan, leading a nation that can send its own",
                "  --stage-market          as --stage-trade, standing in the trading neighbour's market",
                "  --stage-caravan         as --stage-trade, standing in your own village with a load to send",
                "  --stage-camp            open in your nation's first camp, in the Camp era, residents about",
                "  --stage-trader          as --stage-diplomacy, with the nation's trader at work and its slot taken",
                "  --time-of-day F         start the world at this time of day, 0..1 (0.25 sunrise, 0.5 noon; default 0.3)",
                "  --season NAME           start on the first day of spring, summer, autumn or winter (default spring)",
                "  --ui-scale F            draw the UI F times its design size, 1..4 (default: the monitor's scale)",
                "  --playtest-out DIR      write state.json and events.jsonl to DIR for playtesting agents (docs/PLAYTESTING.md)",
                "  --advance-ticks N       run the world N ticks before the first frame, to start mid-game",
                "  --flyover-out DIR       glide over two nations' settlements with the UI hidden, write each frame to DIR, then exit",
                "  --flyover-frames N      how many frames the flyover writes (default 120)",
                "  --flyover-orbit         with --flyover-out, circle the thickest stand of trees instead (give --advance-ticks so the land is generated)",
                "  --help, -h              print this and exit"
            });
        }

        private static void printUsage() {
            Console.WriteLine(getUsageText());
        }
    }
}
