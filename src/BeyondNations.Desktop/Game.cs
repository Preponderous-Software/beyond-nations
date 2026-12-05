using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using beyondnations;
using beyondnations.desktop.input;
using beyondnations.desktop.playtest;
using beyondnations.desktop.render;
using beyondnations.desktop.text;
using beyondnations.desktop.ui;
using beyondnations.desktop.ui.feel;

namespace beyondnations.desktop {

    /**
    * The host: a window, a GL context and the loop that drives the simulation.
    *
    * Unity gave the project Update() and FixedUpdate() for free, and that split
    * is worth keeping: behaviour, metabolism and world generation are all
    * tick-driven and should not run faster on a faster machine. The loop below
    * accumulates real elapsed time and advances the simulation a whole number of
    * fixed steps, so the tick rate is stable and independent of frame rate.
    *
    * Drawing is delegated to an IWorldRenderer (#274): NativeWorldRenderer,
    * which hands the world snapshot to the Strata engine, viewed through the
    * camera and filtered by the culler that came with #219; the UI arrives
    * with #221. Strata is the only world renderer; Silk.NET still provides
    * the window, the GL context, input and the ImGui backend.
    */
    public class Game : IDisposable {
        private readonly GameOptions options;
        private readonly GameConfig gameConfig;
        private readonly ScreenState screens = new ScreenState();

        private IWindow window;
        private GL gl;
        private IInputContext input;
        private InputService inputService;
        private readonly PlayerInputController playerInputController = new PlayerInputController();

        private Simulation simulation;
        // sound, effects and the first-five-minutes tips (ui/feel); presentation only
        private FeelDirector feel;
        private readonly WorldSnapshot snapshot = new WorldSnapshot();

        // Saving (docs/SAVES.md): slots under AppDataPaths, an autosave every
        // couple of minutes of play, and a save whenever the player leaves the
        // world. automatedExit marks a close that --exit-after-frames asked
        // for, which is a test run and saves nothing on the way out.
        private SaveSession saves;
        // seeds, the run's replay and the history export (docs/SHARING.md)
        private ShareSession share;
        private bool automatedExit;

        // --playtest-out (docs/PLAYTESTING.md): null unless the flag was given
        private PlaytestRecorder playtest;
        private readonly PlaytestView playtestView = new PlaytestView();

        // --- #222 world-space text ---
        private WorldLabelRenderer labels;
        // --- end #222 ---

        // --- #221 imgui user interface ---
        private UiHost ui;
        // --- end #221 ---

        // --- #218 instanced renderer ---
        private IWorldRenderer renderer;
        private RenderStatsRecorder renderStats;
        // --- end #218 ---

        // --- #219 camera and culling ---
        private readonly PlayerCamera camera = new PlayerCamera();
        private readonly RenderCuller culler = new RenderCuller();
        private int lastLoggedRenderDistance;
        // --- end #219 ---

        // Fixed-step accumulator; in lockstep, a fixed number of steps a frame
        private readonly double fixedTimeStep;
        private readonly FixedStepClock stepClock;

        private int framesRendered;
        private bool smokeResizeDone;
        private int fixedStepsRun;
        private readonly Stopwatch clock = new Stopwatch();

        // Screenshot capture (#224). The capture path (glReadPixels -> PNG)
        // lives here so it can be exercised headlessly via
        // --screenshot-after-frames as well as from the F12 binding (#246).
        private bool screenshotAfterFramesDone;
        private string lastScreenshotPath;
        private bool screenshotRequested;

        // --flyover-out: the scripted camera, and how many frames it has written
        private FlyoverDirector flyover;
        private int flyoverFramesWritten;
        // about real time at the README GIF's 15 frames a second and 50 ticks a second
        private const int FlyoverTicksPerFrame = 3;

        public Game(GameOptions options) {
            this.options = options;
            this.gameConfig = new GameConfig();
            if (options.Seed != 0) {
                gameConfig.setWorldSeed(options.Seed);
            }
            gameConfig.setTicksPerSecond(options.TicksPerSecond);
            this.fixedTimeStep = 1.0 / options.TicksPerSecond;
            this.stepClock = new FixedStepClock(fixedTimeStep, options.MaxCatchUpSteps, options.lockstepStepsPerFrame());
        }

        public int getFramesRendered() {
            return framesRendered;
        }

        public int getFixedStepsRun() {
            return fixedStepsRun;
        }

        public ScreenState getScreens() {
            return screens;
        }

        public Simulation getSimulation() {
            return simulation;
        }

        public string getLastScreenshotPath() {
            return lastScreenshotPath;
        }

        /**
        * Reads the current framebuffer and writes it as a PNG under
        * AppDataPaths.getScreenshotsDirectory(). Public so it can be
        * invoked both from the F12 binding below and from
        * --screenshot-after-frames for headless verification.
        */
        public string takeScreenshot() {
            Vector2D<int> size = window.FramebufferSize;
            string path = ScreenshotCapture.capture(gl, size.X, size.Y, AppDataPaths.getScreenshotsDirectory());
            lastScreenshotPath = path;
            return path;
        }

        public void run() {
            WindowOptions windowOptions = WindowOptions.Default;
            windowOptions.Size = new Vector2D<int>(options.Width, options.Height);
            windowOptions.Title = "Beyond Nations";
            windowOptions.VSync = options.VSync;
            // --- #274 ---
            // Strata needs OpenGL 4.5 core.
            windowOptions.API = new GraphicsAPI(
                windowOptions.API.API, windowOptions.API.Profile, windowOptions.API.Flags, new APIVersion(4, 5));
            // --- end #274 ---

            window = Window.Create(windowOptions);
            window.Load += onLoad;
            window.Update += onUpdate;
            window.Render += onRender;
            window.FramebufferResize += onFramebufferResize;
            window.Closing += onClosing;

            window.Run();
        }

        private void onLoad() {
            gl = GL.GetApi(window);
            input = window.CreateInput();
            inputService = new InputService(new SilkInputSource(input));

            Log.info("GL vendor:   " + gl.GetStringS(StringName.Vendor));
            Log.info("GL renderer: " + gl.GetStringS(StringName.Renderer));
            Log.info("GL version:  " + gl.GetStringS(StringName.Version));
            if (stepClock.isLockstep()) {
                Log.info("lockstep: " + options.lockstepStepsPerFrame() + " tick(s) a frame, ignoring the clock (--lockstep 0 to follow it)");
            }

            gl.Enable(EnableCap.DepthTest);
            gl.Enable(EnableCap.CullFace);
            gl.CullFace(TriangleFace.Back);
            gl.ClearColor(0.45f, 0.65f, 0.90f, 1.0f);

            // --- #218 instanced renderer ---
            // --- #274 ---
            renderer = new NativeWorldRenderer(
                // TryGetProcAddress: Strata's loader asks for every GL 4.5
                // entry point and some drivers (Intel UHD 630 on Windows)
                // lack ones it never calls, such as glGetnTexImage.
                name => window.GLContext.TryGetProcAddress(name, out IntPtr address) ? address : IntPtr.Zero,
                window.FramebufferSize.X, window.FramebufferSize.Y);
            Log.info("world renderer: " + renderer.getName());
            // --- end #274 ---
            if (options.RenderStats) {
                renderStats = new RenderStatsRecorder();
            }
            // --- end #218 ---

            // --- #222 world-space text ---
            // Nametags are billboarded quads out of one glyph atlas,
            // packed once here rather than a Canvas per label.
            if (!options.NoLabels) {
                labels = new WorldLabelRenderer(gl);
                if (labels.isReady()) {
                    Log.info("label atlas: " + labels.getAtlasWidth() + "x" + labels.getAtlasHeight());
                }
            }
            // --- end #222 ---

            // --- #221 imgui user interface ---
            // --- high-DPI ---
            // The UI is drawn in framebuffer pixels, so on a monitor scaled
            // to 150 % or 200 % it has to be drawn that much larger, or every
            // label comes out tiny. --ui-scale overrides the detected value.
            UiScale.set(UiScale.resolve(options.UiScale, detectContentScale(),
                window.Size.X > 0 ? (float) window.FramebufferSize.X / window.Size.X : 1f));
            Log.info("ui scale: " + UiScale.get());
            // --- end high-DPI ---
            saves = new SaveSession(new FileSaveStorage(AppDataPaths.getSavesDirectory()), GameVersion.Version, !options.NoSaves);
            share = new ShareSession(new DesktopSharePlatform(input), GameVersion.Version, options.SeedText);
            ui = new UiHost(gl, window, input, screens, gameConfig, saves, share);
            feel = new FeelDirector(new NullSoundService(), new FileFeelSettingsStore(AppDataPaths.getBaseDirectory()), false);
            feel.setDemo(options.StageFeel);
            ui.setFeel(feel);
            playerInputController.setDebugMode(options.DebugMode);
            // --- end #221 ---

            playtest = PlaytestRecorder.create(options.PlaytestOut);
            if (playtest != null) {
                Log.info("playtest output: " + System.IO.Path.GetFullPath(playtest.getDirectory()));
            }

            // --- #173 ---
            // The view is a mode on the one camera, so opening in first person
            // is the same call V makes and nothing more.
            if (options.FirstPerson) {
                camera.setMode(CameraMode.FirstPerson);
            }
            // --- end #173 ---

            onFramebufferResize(window.FramebufferSize);

            // The Unity build opened on the title screen, and now that the
            // screens exist again so does this. The world is not built until a
            // screen asks for one, except when --start-screen names it directly --
            // or names the inventory or pause screen, each drawn over a world (#181).
            screens.goTo(options.StartScreen);
            if (options.Continue) {
                continueLatest();
            } else if (screens.isWorldVisible()) {
                createWorld();
            }

            clock.Start();
            Log.info("host ready: " + options.TicksPerSecond + " ticks per second");
        }

        /**
        * The content scale of the primary monitor as GLFW reports it: 1.5 on
        * a Windows display set to 150 %, the Xft.dpi ratio on X11. 1 when it
        * cannot be read, which leaves the UI at its design size.
        */
        private static unsafe float detectContentScale() {
            try {
                Silk.NET.GLFW.Glfw glfw = Silk.NET.GLFW.GlfwProvider.GLFW.Value;
                Silk.NET.GLFW.Monitor* monitor = glfw.GetPrimaryMonitor();
                if (monitor == null) {
                    return 1f;
                }
                glfw.GetMonitorContentScale(monitor, out float x, out float y);
                return System.MathF.Max(x, y);
            } catch (Exception exception) {
                Log.warning("could not read the monitor's content scale: " + exception.Message);
                return 1f;
            }
        }

        // --- #221 imgui user interface ---
        /**
        * Builds the world. Called either because --start-screen named the world
        * or because a screen asked for a new game. Creating a world is the
        * host's to do, which is why a screen returns an intent rather than
        * doing it.
        */
        private void createWorld() {
            // The New World screen's seed (docs/SHARING.md); empty is a fresh
            // world. --seed and --start-screen world arrive with it filled in.
            gameConfig.setWorldSeed(share.getChosenSeed());
            simulation = new Simulation(gameConfig);
            // The Next line (top of the HUD) carries the step-by-step guidance
            // now, so the opening line points at it rather than competing with it.
            simulation.getPlayer().getStatus().update("Welcome! The Next line at the top says what to do.");

            // --- #280 ---
            if (options.TimeOfDay >= 0f) {
                simulation.getTimeOfDay().setStartFraction(options.TimeOfDay);
            }
            // --- end #280 ---
            if (options.StartSeason.HasValue) {
                simulation.getSeasonCalendar().advanceClockTo(simulation.getTickCounter(), options.StartSeason.Value);
                // the days skipped are not the player's: their reign starts now (#490)
                simulation.startPlayerFresh();
            }

            if (options.StageSettlement) {
                SettlementShowcase.stage(simulation);
            }
            if (options.StageOutpost) {
                OutpostShowcase.stage(simulation);
            }
            if (options.StagePets) {
                PetsShowcase.stage(simulation);
            }
            if (options.StageHoldings) {
                HoldingsShowcase.stage(simulation);
            }
            if (options.StageTrader) {
                TraderShowcase.stage(simulation);
            }
            else if (options.StageDiplomacy) {
                DiplomacyShowcase.stage(simulation);
            }
            if (options.StageSuccession) {
                // starving: the first tick hands the rule to an heir
                simulation.getPlayer().setEnergy(0.001f);
            }
            if (options.StageEvent) {
                simulation.getWorldEvents().startPlayerEventNow(simulation, WanderersEvent.Id);
            }
            if (options.StageCamp) {
                TradeShowcase.stageCamp(simulation);
            }
            else if (options.StageCaravan) {
                // open Send Caravan on the staged neighbour, however many ticks run before the shot (#514)
                CaravanDispatchPanel.preferDestination(TradeShowcase.stageCaravan(simulation).traderSettlement);
            }
            else if (options.StageMarket) {
                TradeShowcase.stageMarket(simulation);
            }
            else if (options.StageTrade) {
                TradeShowcase.stage(simulation);
            }
            if (options.StageVictory || options.StageDefeat) {
                EndingShowcase.stage(simulation, options.StageVictory);
            }

            if (options.AdvanceTicks > 0) {
                advanceTicks(options.AdvanceTicks);
            }
            if (options.FlyoverOut != null) {
                beginFlyover();
            }

            // --- #219 camera and culling ---
            if (options.RenderDistance > 0) {
                applyStartingRenderDistance(simulation.getPlayer(), options.RenderDistance);
                Log.info("starting render distance: " + simulation.getPlayer().getRenderDistance());
            }
            culler.setEnabled(!options.NoCulling);
            // --- end #219 ---

            saves.beginNewWorld(simulation);
            feel.beginWorld(simulation, true);
            // only a new, unstaged game unlocks the HUD as it goes
            ui.beginWorld(simulation, true, options.startsAllUnlocked());
            share.beginWorld(simulation);
            playtest?.worldStarted(simulation, "created", saves.getCurrentSlot());
        }

        /**
        * --advance-ticks: the same fixed steps the window runs, without
        * waiting for the clock, so the world opens mid-game. A world event
        * waiting on the player does not stop it: the player is not playing,
        * so they are kept fed meanwhile and start fresh at the end (#490).
        */
        private void advanceTicks(int ticks) {
            Log.info("advancing the world " + ticks + " ticks");
            float step = (float) fixedTimeStep;
            for (int i = 0; i < ticks; i++) {
                simulation.fixedUpdateWithPlayerAway(step);
            }
            // the player comes in fed and young, not having lived the skipped ticks (#490)
            simulation.startPlayerFresh();
            if (options.StageSuccession) {
                simulation.getPlayer().setEnergy(0.001f);
            }
            Log.info("advanced to tick " + simulation.getTickCounter().getTotalTicks()
                + ": " + simulation.getNationRepository().getNations().Count + " nations");
        }

        /** --flyover-out: picks the two settlements to glide between. */
        private void beginFlyover() {
            List<Vector3> settlements = new List<Vector3>();
            List<int> nations = new List<int>();
            int nationIndex = 0;
            foreach (Nation nation in simulation.getNationRepository().getNations()) {
                foreach (EntityId settlementId in nation.getSettlements()) {
                    Entity settlement = simulation.getEntityRepository().getEntity(settlementId);
                    // lived-in places only: an empty outpost makes a dull flyover (seed 12 picked two after #492)
                    if (settlement is Settlement place && place.getResidentCount() > 0) {
                        settlements.Add(settlement.getPosition());
                        nations.Add(nationIndex);
                    }
                }
                nationIndex++;
            }
            if (options.FlyoverOrbit) {
                List<Vector3> trees = new List<Vector3>();
                EntityRepository entities = simulation.getEntityRepository();
                for (int e = 0; e < entities.getEntityCount(); e++) {
                    Entity entity = entities.getEntityAt(e);
                    // near the player, where the land is generated all round
                    if (entity.getType() == EntityType.TREE && !entity.isMarkedForDeletion()
                        && Vector3.Distance(entity.getPosition(), simulation.getPlayer().getPosition()) < 40f) {
                        trees.Add(entity.getPosition());
                    }
                }
                Vector3 stand = FlyoverDirector.thickestStand(trees, 15f, simulation.getPlayer().getPosition());
                flyover = FlyoverDirector.orbit(stand, options.FlyoverFrames);
                Log.info("flyover: circling the thickest stand of the " + trees.Count + " trees near the player, at " + stand);
            } else {
                flyover = FlyoverDirector.between(settlements, nations, simulation.getPlayer().getPosition(), options.FlyoverFrames);
            }
            Directory.CreateDirectory(options.FlyoverOut);
            Log.info("flyover: " + settlements.Count + " settlements; gliding " + flyover.getStart() + " to " + flyover.getEnd()
                + ", " + options.FlyoverFrames + " frames to " + options.FlyoverOut);
        }

        /**
        * Replaces the world with a saved one, or stays where it is with the
        * reason on screen when the save cannot be loaded. Nothing is written.
        */
        private void loadWorld(string slot) {
            Simulation loaded = saves.load(slot);
            if (loaded == null) {
                return;
            }
            simulation = loaded;
            share.beginWorld(simulation);
            stepClock.reset();
            feel.beginWorld(simulation, false);
            ui.beginWorld(simulation, false, options.startsAllUnlocked());
            culler.setEnabled(!options.NoCulling);
            screens.goTo(ScreenType.WORLD);
            playtest?.worldStarted(simulation, "loaded", slot);
        }

        /** --continue: the latest save, or the main menu when there is none. */
        private void continueLatest() {
            SaveSlotInfo latest = saves.latest();
            if (latest == null) {
                Log.warning("--continue: there is no saved world to continue");
                screens.goTo(ScreenType.MAIN_MENU);
                return;
            }
            loadWorld(latest.Slot);
            if (simulation == null) {
                screens.goTo(ScreenType.MAIN_MENU);
            }
            else if (options.StartScreen != ScreenType.TITLE && options.StartScreen != ScreenType.WORLD) {
                // --continue --start-screen laws: the loaded world, with that screen over it,
                // so a saved run (tools/BeyondNations.Pacing --save-at) can be screenshotted there
                screens.goTo(options.StartScreen);
            }
        }

        /** Saves the world in play, saying so on the status line; the pause screen shows the detail. */
        private void saveWorld() {
            if (simulation == null) {
                return;
            }
            bool saved = saves.save(simulation, false);
            simulation.getPlayer().getStatus().update(saved ? "Game saved." : saves.getFeedback());
        }
        // --- end #221 ---

        /**
        * Variable rate. Runs once per frame, then advances the simulation by as
        * many whole fixed steps as the elapsed time allows.
        */
        private void onUpdate(double deltaTime) {
            readInput();

            // Housekeeping runs on every screen, not just the world. Before
            // #221 the host always started in the world, so leaving these below
            // the guard below was harmless; now that it can open on the title
            // screen, a run started there would never take its screenshot and
            // never exit.
            runHousekeeping();

            if (!screens.shouldAdvanceSimulation() || simulation == null) {
                return;
            }
            // a flyover runs a fixed number of ticks a frame, however slow the
            // frame, so the same seed films the same way; world events do not
            // stop it, since nobody is there to choose
            if (flyover != null) {
                for (int i = 0; i < FlyoverTicksPerFrame; i++) {
                    simulation.fixedUpdate((float) fixedTimeStep);
                    fixedStepsRun++;
                }
                return;
            }
            // the world waits while a world event's choice sheet is up
            if (simulation.getWorldEvents().isAwaitingPlayer()) {
                stepClock.reset();
                return;
            }

            // The clock clamps the backlog so that a long stall -- a
            // breakpoint, a resize, a paused window -- cannot make the next
            // frame run thousands of steps trying to catch up; in lockstep
            // (staged screenshots) it ignores the wall clock altogether.
            stepClock.beginFrame(deltaTime);

            while (stepClock.tryTakeStep()) {
                // fixedUpdate increments the tick counter itself; one fixed
                // step is exactly one tick.
                simulation.fixedUpdate((float) fixedTimeStep);
                fixedStepsRun++;
                saves.onFixedStep(simulation);
                share.onFixedStep(simulation);
                // the player died in a nation: the heir's screen, or the end of the line
                if (RealmScreens.afterStep(simulation, screens)) {
                    break;
                }
            }
            // a victory or a defeat stops the world for the end-of-run screen
            if (simulation.getEraTracker().shouldShowOutcome()) {
                screens.runEnded();
            }
        }

        /**
        * Resize, screenshot and exit, none of which depend on a world existing.
        */
        private void runHousekeeping() {
            if (options.SmokeResize && !smokeResizeDone && framesRendered > 10) {
                smokeResizeDone = true;
                Vector2D<int> resized = new Vector2D<int>(options.Width / 2, options.Height / 2);
                Log.info("smoke: resizing window to " + resized.X + "x" + resized.Y);
                window.Size = resized;
            }

            if (options.ScreenshotAfterFrames > 0 && !screenshotAfterFramesDone && framesRendered >= options.ScreenshotAfterFrames) {
                screenshotAfterFramesDone = true;
                takeScreenshot();
            }

            if (options.ExitAfterFrames > 0 && framesRendered >= options.ExitAfterFrames) {
                automatedExit = true;
                window.Close();
            }
        }

        /**
        * The binding table lives in KeyBindings and is applied by
        * PlayerInputController (src/BeyondNations.Desktop/input); see #217.
        * Four bindings stay here because none of them acts on the simulation:
        * Escape, since toggling screens can close the window; I, since it
        * changes screen too (#181); F12, since capture reads the framebuffer;
        * and V, since the view is a mode on the host's camera. All four are
        * things only the host owns. Escape, I and F12 sit above the world
        * check because each means something off the world screen; V sits below
        * it, because the view only matters in the world.
        */
        private void readInput() {
            if (inputService == null) {
                return;
            }

            inputService.update();

            if (inputService.wasPressedThisFrame(KeyBindings.Pause)) {
                // Escape over the market panel closes the panel, not the world
                bool closedPanel = screens.getCurrent() == ScreenType.WORLD && MarketTradePanel.escapePressed();
                if (!closedPanel && !screens.escapePressed()) {
                    window.Close();
                }
            }

            // ? opens and closes the controls screen. Read before the any-key
            // check, so the press that leaves the title does not also open the
            // controls over the main menu it lands on.
            if (inputService.wasPressedThisFrame(KeyBindings.ShowControls)) {
                screens.controlsPressed();
            }

            // Any key leaves the title screen. ScreenState.anyKeyPressed()
            // had no caller after the move off Unity, so the game stayed on
            // the title for good. Escape is read first and still quits from
            // the title, as it did.
            if (inputService.wasAnyKeyPressedThisFrame()) {
                screens.anyKeyPressed();
            }

            // --- #246 ---
            // Capture reads the framebuffer, so the screenshot key stays with
            // the host rather than moving into PlayerInputController along with
            // the rest of the bindings. It is read from the binding table and
            // edge-detected by InputService like every other key, and it sits
            // above the world check so a screenshot can be taken on any screen.
            // The press only asks for a capture; onRender takes it once the
            // frame is drawn and before the buffers are swapped. Reading here,
            // at the start of the next frame, read the back buffer after a
            // swap, whose contents OpenGL leaves undefined -- Mesa happens to
            // keep them, but Windows drivers may hand back black or stale
            // pixels.
            if (inputService.wasPressedThisFrame(KeyBindings.TakeScreenshot)) {
                screenshotRequested = true;
            }
            // --- end #246 ---

            // --- #181 ---
            // I opens the inventory screen from the world and closes it again,
            // so it is read above the world check, which the inventory screen
            // does not pass. Leaving the world this way also stops the player
            // input controller running, so nothing moves while it is open.
            if (simulation != null && inputService.wasPressedThisFrame(KeyBindings.ToggleInventory)) {
                screens.inventoryPressed();
            }
            if (simulation != null && inputService.wasPressedThisFrame(KeyBindings.ToggleNations)) {
                screens.nationsPressed();
            }
            // J opens and closes the Journal the same way; while it is open the
            // arrows and Tab turn its pages
            if (simulation != null && inputService.wasPressedThisFrame(KeyBindings.ToggleJournal)) {
                screens.journalPressed();
            }
            else if (screens.getCurrent() == ScreenType.JOURNAL) {
                beyondnations.desktop.ui.screens.JournalScreen.readKeys(inputService);
            }
            // --- end #181 ---

            // the nations list scrolls with the arrow and page keys
            if (screens.getCurrent() == ScreenType.NATIONS) {
                beyondnations.desktop.ui.screens.NationScreen.readScrollKeys(inputService);
            }
            // the build-stall key works on the settlement screen, as the objective's hint says (playtest 0.8.0 s01)
            if (screens.getCurrent() == ScreenType.SETTLEMENT) {
                beyondnations.desktop.ui.screens.SettlementScreen.readKeys(simulation, inputService);
            }

            // C opens and closes the crafting screen (#47) the same way.
            if (simulation != null && inputService.wasPressedThisFrame(KeyBindings.ToggleCrafting)) {
                screens.craftingPressed();
            }

            if (simulation == null || !screens.isWorldActive()) {
                return;
            }

            // --- #173 ---
            // The camera belongs to the host, not to the simulation, so the
            // view key is read here rather than in PlayerInputController along
            // with the keys that issue commands. Below the world check, since
            // there is nothing to look at from the menus.
            if (inputService.wasPressedThisFrame(KeyBindings.ToggleCameraView)) {
                camera.toggleMode();
                simulation.getPlayer().getStatus().update(
                    camera.getMode() == CameraMode.FirstPerson
                        ? "First-person view."
                        : "Third-person view.");
            }
            // --- end #173 ---

            playerInputController.update(simulation, inputService);
        }

        /**
        * Takes a screenshot and reports the outcome on the player's status
        * line, which is the game's only in-world feedback channel. A capture
        * that succeeds silently reads exactly like a dead key, and one that
        * throws would otherwise take the window down with it.
        */
        private void captureScreenshotAndReport() {
            string message;
            try {
                message = "Screenshot saved to " + takeScreenshot() + ".";
            }
            catch (Exception exception) {
                Log.error("Screenshot capture failed: " + exception.Message);
                message = "Screenshot capture failed: " + exception.Message;
            }
            if (simulation != null) {
                simulation.getPlayer().getStatus().update(message);
            }
        }

        /**
        * Variable rate. Draws whatever the simulation currently is; it never
        * changes it.
        */
        private void onRender(double deltaTime) {
            renderStats?.beginFrame();

            gl.Clear((uint) (ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));
            feel?.frame(simulation, screens.getCurrent(), deltaTime);

            // The inventory screen (#181) is drawn over the world, so the world
            // is drawn whenever it is visible, not only while it is active.
            if (simulation != null && screens.isWorldVisible()) {
                Player player = simulation.getPlayer();

                // The snapshot is rebuilt into the same buffers every frame and
                // is what the renderer draws from. Capturing it here keeps the
                // seam honest: the host reads the simulation, the renderer reads
                // the snapshot, and neither reaches past the other.
                //
                // --- #173 ---
                // In first person the eye sits just above the player's own
                // capsule, close enough that any downward pitch looks straight
                // at it, so the player is left out of the snapshot rather than
                // drawn and then looked through. Nothing on the entity changes:
                // the host names what its camera is attached to and the
                // simulation omits it for this frame only.
                // --- end #173 ---
                // seasons and regions recolour the ground and the leaves (WorldPalette)
                snapshot.setPalette(simulation.getWorldPalette());
                snapshot.capture(
                    simulation.getEntityRepository(),
                    simulation.getEnvironment(),
                    camera.getMode() == CameraMode.FirstPerson ? player.getId() : null);
                feel.decorate(snapshot);

                // --- #219 camera and culling ---
                // The camera trails the player exactly as the parented Unity
                // one did, its far plane is the render distance Page Up and
                // Page Down move, and the culler drops everything out of the
                // view volume or past that distance before an instance buffer
                // is touched.
                MouseLook mouseLook = playerInputController.getMouseLook();
                if (flyover != null) {
                    camera.setRenderDistance(flyover.getViewDistance());
                    camera.lookAt(flyover.getEye(flyoverFramesWritten), flyover.getTarget(flyoverFramesWritten));
                } else {
                    camera.setRenderDistance(player.getRenderDistance());
                    camera.follow(player.getPosition() + feel.getCameraShake(), player.getYaw(), mouseLook.getYawDegrees(), mouseLook.getPitchDegrees());
                }
                feel.setView(camera.getViewMatrix(), camera.getProjectionMatrix());
                culler.beginFrame(camera);
                // --- #280 ---
                if (renderer is NativeWorldRenderer native) {
                    native.setTimeOfDay(simulation.getTimeOfDay().getFraction());
                    native.setPlayerPosition(flyover != null ? flyover.getGroundPoint(flyoverFramesWritten) : player.getPosition());
                }
                // --- end #280 ---
                renderer.render(snapshot, camera.getViewMatrix(), camera.getProjectionMatrix(), culler);
                reportRenderDistance(player.getRenderDistance());
                // --- end #219 ---

                // --- #222 world-space text ---
                labels?.render(snapshot.getLabels(), camera.getViewMatrix(), camera.getProjectionMatrix());
                // --- end #222 ---
            }

            // --- #221 imgui user interface ---
            // Drawn last, so it sits over the world rather than under it.
            // a flyover shows the world alone
            if (flyover == null) {
                ui?.render(deltaTime, window.FramebufferSize.X, window.FramebufferSize.Y, simulation,
                          playerInputController.isDebugMode(), playerInputController.getChronicleView());
            }
            if (ui != null) {
                if (ui.consumeStartRequest()) {
                    createWorld();
                }
                if (ui.consumeNewWorldRequest()) {
                    // the ended world keeps its save; Begin on the New World screen builds the next
                    saveWorld();
                }
                string slotToLoad = ui.consumeLoadRequest();
                if (slotToLoad != null) {
                    loadWorld(slotToLoad);
                }
                if (ui.consumeSaveRequest()) {
                    saveWorld();
                }
                if (ui.consumeLeaveRequest()) {
                    saveWorld();
                    saves.refresh();
                }
                if (ui.isQuitRequested()) {
                    window.Close();
                }
            }
            // --- end #221 ---

            // F12 (#246): the frame is complete, world and UI, and not yet
            // swapped, so the back buffer holds exactly what is on screen.
            if (screenshotRequested) {
                screenshotRequested = false;
                captureScreenshotAndReport();
            }

            if (flyover != null && simulation != null) {
                writeFlyoverFrame();
            }

            framesRendered++;
            if (playtest != null) {
                recordPlaytest();
            }
            // --- #219 camera and culling ---
            renderStats?.recordCamera(
                simulation != null ? simulation.getPlayer().getRenderDistance() : 0,
                renderer != null ? renderer.getInstancesCulled() : 0);
            // --- end #219 ---
            renderStats?.endFrame(
                renderer != null ? renderer.getDrawCallCount() : 0,
                renderer != null ? renderer.getInstancesDrawn() : 0);
        }

        /** One numbered PNG per frame; the last one closes the window. */
        private void writeFlyoverFrame() {
            Vector2D<int> size = window.FramebufferSize;
            string path = Path.Combine(options.FlyoverOut, "frame-" + flyoverFramesWritten.ToString("D4") + ".png");
            ScreenshotCapture.captureTo(gl, size.X, size.Y, path);
            flyoverFramesWritten++;
            if (flyoverFramesWritten >= options.FlyoverFrames) {
                Log.info("flyover: wrote " + flyoverFramesWritten + " frames");
                automatedExit = true;
                window.Close();
            }
        }

        /**
        * Hands the playtest recorder what is on screen this frame: the
        * simulation itself, plus the host-only parts of the picture -- the
        * screen, the frame rate, the open panels and the tip card.
        */
        private void recordPlaytest() {
            playtestView.Screen = screens.getCurrent();
            playtestView.FramesPerSecond = ui != null ? ui.getFramesPerSecond() : 0;
            playtestView.OpenPanels.Clear();
            playtestView.Tip = null;
            bool onWorld = simulation != null && screens.getCurrent() == ScreenType.WORLD;
            if (onWorld) {
                ChronicleMode chronicle = playerInputController.getChronicleView().getMode();
                if (chronicle != ChronicleMode.Hidden) {
                    playtestView.OpenPanels.Add(chronicle == ChronicleMode.Full ? "chronicle-full" : "chronicle-recent");
                }
                if (ui != null && ui.isEraDetailOpen()) {
                    playtestView.OpenPanels.Add("era-detail");
                }
                if (CaravanDispatchPanel.isOpen()) {
                    playtestView.OpenPanels.Add("caravan-dispatch");
                }
                if (MarketTradePanel.isOpen()) {
                    playtestView.OpenPanels.Add("market-trade");
                }
                if (CommandSheet.isOpen()) {
                    playtestView.OpenPanels.Add("command-sheet");
                }
                if (simulation.getWorldEvents().isAwaitingPlayer()) {
                    playtestView.OpenPanels.Add("world-event");
                }
                if (playerInputController.isDebugMode()) {
                    playtestView.OpenPanels.Add("debug");
                }
                OnboardingHints.Step? tip = feel != null ? feel.getHints().getVisible() : null;
                if (tip != null) {
                    playtestView.OpenPanels.Add("tip");
                    playtestView.Tip = OnboardingHints.title(tip.Value) + ": " + OnboardingHints.text(tip.Value, feel.isTouch());
                }
            }
            playtest.update(simulation, playtestView, saves != null ? saves.getSavesWritten() : 0);
        }

        // --- #219 camera and culling ---
        /**
        * The debug overlay is #221's; until it exists, this is where the render
        * distance can be seen changing under Page Up and Page Down. Only
        * changes are logged, so a run is not drowned in one line per frame.
        */
        private void reportRenderDistance(int renderDistance) {
            if (!options.RenderStats || renderDistance == lastLoggedRenderDistance) {
                return;
            }
            lastLoggedRenderDistance = renderDistance;
            Log.info("render distance: " + renderDistance);
        }

        public PlayerCamera getCamera() {
            return camera;
        }

        public RenderCuller getCuller() {
            return culler;
        }

        /**
        * Steps the render distance towards a target using the same increase and
        * decrease the Page Up and Page Down bindings call, so a value this flag
        * cannot be reached by a player is not reachable here either. Stops as
        * soon as stepping stops changing anything, which is what the clamp on
        * Player does at either bound.
        */
        private static void applyStartingRenderDistance(Player player, int target) {
            int previous = -1;
            while (player.getRenderDistance() != previous) {
                previous = player.getRenderDistance();
                if (previous + 10 <= target) {
                    player.increaseRenderDistance();
                } else if (previous - 10 >= target) {
                    player.decreaseRenderDistance();
                } else {
                    return;
                }
            }
        }
        // --- end #219 ---

        private void onFramebufferResize(Vector2D<int> size) {
            if (gl == null) {
                return;
            }
            // A minimised window reports zero, which is not a valid viewport.
            int width = Math.Max(1, size.X);
            int height = Math.Max(1, size.Y);
            gl.Viewport(0, 0, (uint) width, (uint) height);
            camera.setAspectRatio(width, height);
            renderer?.setViewportSize(width, height); // #274
            Log.info("framebuffer resized to " + size.X + "x" + size.Y + ", viewport set to " + width + "x" + height);
        }

        private void onClosing() {
            clock.Stop();

            // Quit, Escape on the menu or the window's close button: the
            // world in play is saved on the way out.
            if (simulation != null && saves != null && !automatedExit) {
                saves.save(simulation, false);
            }
            double seconds = clock.Elapsed.TotalSeconds;
            Log.info(string.Format(
                "shutting down after {0} frames and {1} fixed steps in {2:F2}s ({3:F1} fps, {4:F1} tps)",
                framesRendered, fixedStepsRun, seconds,
                seconds > 0 ? framesRendered / seconds : 0,
                seconds > 0 ? fixedStepsRun / seconds : 0));

            // --- #218 instanced renderer ---
            if (renderStats != null && renderStats.hasData()) {
                Log.info(renderStats.summarize());
            }
            // Buffers and programs have to be deleted while the context that
            // owns them still exists, which by Dispose() time it does not.
            renderer?.Dispose();
            renderer = null;
            // --- end #218 ---

            // --- #222 world-space text ---
            // Same reason: the atlas texture, buffers and program belong to the
            // context, so they go here rather than in Dispose().
            if (labels != null) {
                Log.info(string.Format(
                    "labels: {0} drawn, {1} culled, {2} quads in {3} draw call(s), atlas {4}x{5} with {6} glyphs",
                    labels.getLabelsDrawn(), labels.getLabelsCulled(), labels.getQuadsDrawn(),
                    labels.getDrawCallCount(), labels.getAtlasWidth(), labels.getAtlasHeight(),
                    labels.getPackedGlyphCount()));
                labels.Dispose();
                labels = null;
            }
            // --- end #222 ---

            // --- #221 imgui user interface ---
            ui?.Dispose();
            ui = null;
            // --- end #221 ---
        }

        public WorldSnapshot getSnapshot() {
            return snapshot;
        }

        public IWorldRenderer getRenderer() {
            return renderer;
        }

        public void Dispose() {
            renderer?.Dispose();
            input?.Dispose();
            gl?.Dispose();
            window?.Dispose();
        }
    }
}
