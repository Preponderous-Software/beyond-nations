using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using PC = PetCore;

namespace beyondnations {

    /**
    * A dog or a cat. A wild one roams the wilds and keeps its distance;
    * fed a few times, it becomes the player's companion: it follows, stays
    * or wanders where it is told, and its mood rises with a pat and a meal
    * (docs/PETS.md).
    *
    * The rules are pet-core's (vendor/pet-core): befriending by feeding
    * (Bond), mood and treats (Mood), the follow controller and the modes.
    * This class only adapts them to the world: units, the player, the item
    * that counts as a treat and the clock.
    */
    public class Animal : Entity {
        public const string Dog = "dog";
        public const string Cat = "cat";

        /** Where an animal stands when on the tile plane (as ChickenGroundHeight). */
        public const float GroundHeight = 0.6f;

        /** How many companions the player can keep. */
        public const int MaxCompanions = 3;

        /** The owner id pet-core records: there is one player. */
        public const string PlayerOwner = "player";

        private static readonly Rgba DogBrown = new Rgba(0.55f, 0.38f, 0.22f);
        private static readonly Rgba DogTan = new Rgba(0.82f, 0.66f, 0.42f);
        private static readonly Rgba CatGrey = new Rgba(0.55f, 0.55f, 0.58f);
        private static readonly Rgba CatGinger = new Rgba(0.93f, 0.55f, 0.2f);
        private static readonly Rgba Dark = new Rgba(0.2f, 0.16f, 0.13f);

        private static readonly string[] DogNames = {
            "Bram", "Rook", "Tansy", "Fletch", "Moss", "Barley", "Rufus", "Wren", "Thorn", "Hazel", "Bran", "Cobble",
        };
        private static readonly string[] CatNames = {
            "Sorrel", "Pip", "Juniper", "Smudge", "Clover", "Ember", "Nettle", "Sloe", "Tibbs", "Marigold", "Soot", "Fern",
        };

        /** pet-core's follow rules at Beyond Nations' scale (the player walks at 25 units a second). */
        internal static readonly PC.FollowRules Follow = new PC.FollowRules {
            TeleportDistance = 140,
            CatchUpDistance = 30,
            RejoinDistance = 40,
            StartSlack = 2,
            StopSlack = 0.5,
            StillSpeed = 1.5,
            RunGap = 12,
            OwnerRunSpeed = 35,
            WalkSpeed = 24,
            RunSpeed = 56,
            MaxSpeed = 75,
            MinFollowDistance = 2,
            WanderSpeed = 6,
            WanderRadius = 10,
            RoamRadius = 22,
            HomeTeleportDistance = 100,
            StayReturnDistance = 2,
            StayTeleportDistance = 140,
            StayRunDistance = 12,
            Arrived = 1.2,
        };

        /** How far behind the player a companion walks. */
        public const double FollowDistance = 5;

        /** Befriending: three meals, a few seconds apart, within ten minutes; it keeps 8 units off when wary, 3 when trusting. */
        internal static readonly PC.BondRules Befriend = new PC.BondRules {
            FeedsNeeded = 3,
            MinGapSeconds = 4,
            ForgetSeconds = 600,
            FarKeep = 8,
            NearKeep = 3,
        };

        private string kind;
        // everything chance decides about it comes from pet-core's Hash3 of this seed,
        // so it needs no random stream of its own (WildAnimals)
        private int seed;
        private int speed;
        private int wanderCount;

        // the wilds: where it is wandering to
        private Vector3 wanderTarget;
        private float wanderTimer;

        // a companion: pet-core's record (null while wild)
        private PC.PetRecord pet;
        private int moodDay = -1;

        // the bond is rebuilt on load by replaying the meals it remembers (feedTimes),
        // on this animal's own clock, so a half-finished befriending survives a save
        private double clock;
        private List<double> feedTimes = new List<double>();
        private PC.Bond bond = new PC.Bond(Befriend);
        // not saved: the follow controller's idle, nap and wander timers start
        // afresh after a load, and the pose is whatever the next step decides
        private PC.FollowController brain;
        private PC.Pose pose = PC.Pose.Stand;

        public Animal(Vector3 position, string kind, int seed) : base(EntityType.ANIMAL, kind == Cat ? "Cat" : "Dog") {
            this.kind = kind == Cat ? Cat : Dog;
            this.seed = seed;
            this.speed = 8 + (int) (hash(0, 1) * 6);
            setPosition(position);
            redraw();
        }

        /** A number in [0, 1) that depends only on this animal's seed and the two values. */
        private double hash(int step, int salt) {
            return PC.PetRandom.Hash3(seed, step, salt);
        }

        public string getKind() { return kind; }

        /** "dog" or "cat" in a sentence. */
        public string describeKind() { return kind; }

        public bool isCompanion() { return pet != null; }

        /** pet-core's record of this companion, or null while wild. */
        internal PC.PetRecord getPet() { return pet; }

        internal PC.PetMode getMode() { return pet == null ? PC.PetMode.Wander : pet.Mode; }

        public double getHappiness() { return pet == null ? 0 : pet.Happiness; }

        internal PC.Pose getPose() { return pose; }

        /** Seconds this animal has been simulated since it was made or loaded: the bond's clock. */
        public double getClock() { return clock; }

        /** How far a wild one keeps from the player: further while wary, nearer as it comes to trust them. */
        public float keepAway() {
            return (float) bond.KeepAway(clock);
        }

        public int getFeedsTowardBond() {
            return bond.Remembers(clock) ? bond.Feeds : 0;
        }

        // --- the wilds ---

        /**
        * One fixed step in the wilds: it wanders like a chicken, but steps back
        * from the player when they come closer than it trusts them to.
        */
        public void roam(float deltaTime, Player player) {
            clock += deltaTime;
            wanderTimer += deltaTime;
            Vector3 position = getPosition();
            float verticalVelocity = getVelocity().Y;

            Vector3 fromPlayer = position - player.getPosition();
            fromPlayer.Y = 0;
            float keep = keepAway();
            if (!player.isCurrentlyInSettlement() && fromPlayer.Length() < keep && fromPlayer.Length() > 0.01f) {
                Vector3 away = VectorMath.normalized(fromPlayer) * speed * 1.5f;
                setVelocity(new Vector3(away.X, verticalVelocity, away.Z));
                pose = PC.Pose.Run;
                return;
            }

            if (wanderTimer >= 4f) {
                wanderCount++;
                wanderTarget = position + new Vector3((float) (hash(wanderCount, 3) * 24 - 12), 0, (float) (hash(wanderCount, 4) * 24 - 12));
                wanderTimer = 0f;
            }
            Vector3 direction = wanderTarget - position;
            direction.Y = 0;
            if (direction.Length() > 0.75f) {
                Vector3 velocity = VectorMath.normalized(direction) * speed;
                setVelocity(new Vector3(velocity.X, verticalVelocity, velocity.Z));
                pose = PC.Pose.Walk;
            } else {
                setVelocity(new Vector3(0, verticalVelocity, 0));
                pose = PC.Pose.Stand;
            }
        }

        /**
        * A treat from the player while it is wild. Befriended means it is
        * theirs now: it takes a name the player's other companions do not
        * have, and follows.
        */
        internal PC.BondResult feedWild(int today, ICollection<string> takenNames, int seed) {
            if (feedTimes.Count > 0 && clock - feedTimes[feedTimes.Count - 1] > Befriend.ForgetSeconds) {
                // it has forgotten the player, as the bond will see
                feedTimes.Clear();
            }
            PC.BondResult result = bond.Feed(clock);
            if (result == PC.BondResult.Ate) {
                feedTimes.Add(clock);
            }
            if (result == PC.BondResult.Befriended) {
                adopt(today, takenNames, seed);
            }
            return result;
        }

        /** For a staged scene (PetsShowcase): a companion already, as if befriended today. */
        internal void stageAsCompanion(int today, ICollection<string> takenNames, int seed) {
            adopt(today, takenNames, seed);
        }

        private void adopt(int today, ICollection<string> takenNames, int seed) {
            string name = PC.Naming.Suggest(kind == Cat ? CatNames : DogNames, 1, seed, takenNames)[0];
            pet = new PC.PetRecord {
                Id = getId().ToString(),
                Owner = PlayerOwner,
                Name = name,
                Kind = kind,
                Mode = PC.PetMode.Follow,
                AdoptedDay = today,
                // the meal that won it over was today's
                FedDay = today,
                TreatsDay = today,
                TreatsToday = 1,
            };
            moodDay = today;
            // a companion is past befriending: what it remembers of the meals goes
            feedTimes.Clear();
            bond = new PC.Bond(Befriend);
            rename(name);
            redraw();
        }

        // --- a companion ---

        /**
        * One fixed step as a companion: pet-core's follow controller decides
        * whether to walk, run, wait or catch up, and this turns that into a
        * velocity (or a jump to the target when it has fallen far behind).
        */
        public void accompany(float deltaTime, Player player, bool night) {
            clock += deltaTime;
            if (brain == null) {
                brain = new PC.FollowController(getId().GetHashCode(), Follow);
            }
            Vector3 position = getPosition();
            Vector3 owner = player.getPosition();
            Vector3 ownerVelocity = player.getVelocity();
            ownerVelocity.Y = 0;
            PC.FollowInput input = new PC.FollowInput {
                Mode = pet.Mode,
                Pet = toCore(position),
                Owner = toCore(owner),
                OwnerForward = toCore(player.getForward()),
                OwnerSpeed = ownerVelocity.Length(),
                OwnerInVehicle = false,
                HasStay = pet.HasStay,
                Stay = pet.Stay,
                FollowDistance = FollowDistance,
                Night = night,
            };
            PC.FollowDecision decision = brain.Tick(input, deltaTime);
            pose = decision.Pose;
            float verticalVelocity = getVelocity().Y;
            switch (decision.Act) {
                case PC.Act.Teleport:
                    setPosition(new Vector3((float) decision.Target.X, owner.Y, (float) decision.Target.Z));
                    setVelocity(Vector3.Zero);
                    break;
                case PC.Act.Move:
                    Vector3 direction = fromCore(decision.Target) - position;
                    direction.Y = 0;
                    if (direction.Length() > 0.05f) {
                        Vector3 velocity = VectorMath.normalized(direction) * (float) decision.Speed;
                        setVelocity(new Vector3(velocity.X, verticalVelocity, velocity.Z));
                    }
                    break;
                default:
                    setVelocity(new Vector3(0, verticalVelocity, 0));
                    break;
            }
        }

        /**
        * Brings its mood up to today: each day that ended without a meal costs
        * pet-core's HungryDayLoss. Run on every step; it does nothing until the
        * day changes.
        */
        public void advanceMood(int today) {
            if (pet == null || today == moodDay) {
                return;
            }
            PC.PetState state = new PC.PetState { LastDay = moodDay };
            state.Pets.Add(pet);
            PC.Mood.AdvanceTo(state, today);
            moodDay = state.LastDay;
        }

        /** A pat: the happiness it gained (0 once it has had the day's fill of fuss). */
        public double pat(int today) {
            return PC.Mood.Pet(pet, today);
        }

        /** Whether it has not eaten today. */
        public bool isHungry(int today) {
            return PC.Mood.Hungry(pet, today);
        }

        /** A meal or a snack from the player's own food (the caller takes the item). */
        internal PC.FeedResult feedCompanion(int today) {
            PC.PetState state = new PC.PetState { Treats = PC.PetState.UnlimitedTreats };
            return PC.Mood.Feed(state, pet, today);
        }

        public bool isSad() {
            return pet != null && PC.Mood.Sad(pet.Happiness);
        }

        /** Follow, then stay where it stands, then wander about that spot, then follow again. */
        internal PC.PetMode cycleMode() {
            PC.PetMode next = pet.Mode == PC.PetMode.Follow ? PC.PetMode.Stay
                : pet.Mode == PC.PetMode.Stay ? PC.PetMode.Wander
                : PC.PetMode.Follow;
            setMode(next);
            return next;
        }

        internal void setMode(PC.PetMode mode) {
            pet.Mode = mode;
            // stay and wander keep to where it is now; follow forgets the spot
            pet.HasStay = mode != PC.PetMode.Follow;
            pet.Stay = toCore(getPosition());
            brain?.Recall();
        }

        // --- looks ---

        private void redraw() {
            bool dog = kind == Dog;
            bool first = hash(0, 2) < 0.5;
            Rgba coat = dog ? (first ? DogBrown : DogTan) : (first ? CatGrey : CatGinger);
            float size = dog ? 1f : 0.7f;
            Appearance look = new Appearance(PrimitiveKind.Sphere, new Vector3(1.4f, 0.8f, 1.4f) * size, coat)
                .addPart(PrimitiveKind.Sphere, new Vector3(0, 0.6f, 0) * size, new Vector3(0.7f, 0.7f, 0.7f) * size, coat)
                .addPart(PrimitiveKind.Cube, new Vector3(-0.22f, 1.0f, 0) * size, new Vector3(0.16f, dog ? 0.3f : 0.26f, 0.12f) * size, Dark)
                .addPart(PrimitiveKind.Cube, new Vector3(0.22f, 1.0f, 0) * size, new Vector3(0.16f, dog ? 0.3f : 0.26f, 0.12f) * size, Dark);
            if (pet != null) {
                look.setLabel(pet.Name);
            }
            setAppearance(look);
        }

        private static PC.Vec3 toCore(Vector3 v) {
            return new PC.Vec3(v.X, v.Y, v.Z);
        }

        private static Vector3 fromCore(PC.Vec3 v) {
            return new Vector3((float) v.X, (float) v.Y, (float) v.Z);
        }

        // --- saving (docs/SAVES.md) ---

        internal override void saveState(SaveWriter writer) {
            writer.write("kind", kind);
            writer.write("clock", clock.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            List<string> feeds = new List<string>();
            foreach (double at in feedTimes) {
                feeds.Add(at.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
            writer.writeStringList("feedTimes", feeds);
            writer.write("seed", seed);
            writer.write("speed", speed);
            writer.write("wanderCount", wanderCount);
            writer.write("wanderTarget", wanderTarget);
            writer.write("wanderTimer", wanderTimer);
            writer.write("companion", pet != null);
            if (pet != null) {
                writer.write("petName", pet.Name);
                writer.write("mode", PC.PetModes.Name(pet.Mode));
                writer.write("happiness", (float) pet.Happiness);
                writer.write("hasStay", pet.HasStay);
                writer.write("stay", fromCore(pet.Stay));
                writer.write("fedDay", pet.FedDay);
                writer.write("treatsDay", pet.TreatsDay);
                writer.write("treatsToday", pet.TreatsToday);
                writer.write("patDay", pet.PetDay);
                writer.write("patsToday", pet.PetsToday);
                writer.write("adoptedDay", pet.AdoptedDay);
                writer.write("moodDay", moodDay);
            }
        }

        internal override void loadState(JsonElement element, SaveReader reader) {
            kind = SaveReader.getString(element, "kind") == Cat ? Cat : Dog;
            seed = SaveReader.getInt(element, "seed");
            speed = SaveReader.getInt(element, "speed");
            wanderCount = SaveReader.getInt(element, "wanderCount");
            wanderTarget = SaveReader.getVector3(element, "wanderTarget");
            wanderTimer = SaveReader.getFloat(element, "wanderTimer");
            clock = double.Parse(SaveReader.getString(element, "clock"), System.Globalization.CultureInfo.InvariantCulture);
            feedTimes = new List<double>();
            bond = new PC.Bond(Befriend);
            foreach (string at in SaveReader.getStringList(element, "feedTimes")) {
                double time = double.Parse(at, System.Globalization.CultureInfo.InvariantCulture);
                feedTimes.Add(time);
                // replaying each remembered meal rebuilds the bond exactly
                bond.Feed(time);
            }
            brain = null;
            pet = null;
            if (SaveReader.getBool(element, "companion")) {
                pet = new PC.PetRecord {
                    Id = getId().ToString(),
                    Owner = PlayerOwner,
                    Name = SaveReader.getString(element, "petName"),
                    Kind = kind,
                    Mode = PC.PetModes.Parse(SaveReader.getString(element, "mode"), PC.PetMode.Follow),
                    Happiness = PC.Mood.Clamp(SaveReader.getFloat(element, "happiness")),
                    HasStay = SaveReader.getBool(element, "hasStay"),
                    Stay = toCore(SaveReader.getVector3(element, "stay")),
                    FedDay = SaveReader.getInt(element, "fedDay"),
                    TreatsDay = SaveReader.getInt(element, "treatsDay"),
                    TreatsToday = SaveReader.getInt(element, "treatsToday"),
                    PetDay = SaveReader.getInt(element, "patDay"),
                    PetsToday = SaveReader.getInt(element, "patsToday"),
                    AdoptedDay = SaveReader.getInt(element, "adoptedDay"),
                };
                moodDay = SaveReader.getInt(element, "moodDay");
            }
            // the appearance was loaded with the entity; the label follows the record
            getAppearance().setLabel(pet?.Name);
        }
    }
}
