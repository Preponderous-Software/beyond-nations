using System;
using System.Collections.Generic;
using System.Reflection;

using beyondnations;

namespace beyondnationstests {

    /**
    * Every field of every type a Simulation is made of, and what a save does
    * with it (docs/SAVES.md). TestSaveCoverage fails when a type gains a field
    * that is not listed here, so a new piece of world state cannot slip into
    * the game without someone deciding how it is saved.
    *
    *   Saved     -- written to the save and read back.
    *   Derived   -- not written: rebuilt on load, from the settings, from other
    *                saved fields, or by wiring (a reference to a service the
    *                fresh Simulation builds). Still compared by WorldComparer,
    *                so a derived field that comes back wrong fails the
    *                round-trip tests.
    *   Transient -- not world state, and not compared: wall-clock
    *                measurements, and what a fresh event points at.
    */
    public static class SaveCoverage {
        public class Entry {
            public string[] Saved = new string[0];
            public string[] Derived = new string[0];
            public string[] Transient = new string[0];
        }

        private static Entry saved(params string[] fields) {
            return new Entry { Saved = fields };
        }

        /** A type from vendored pet-core, which is compiled into Core as internal types. */
        private static Type petCore(string name) {
            Type type = typeof(Simulation).Assembly.GetType("PetCore." + name);
            if (type == null) {
                throw new InvalidOperationException("pet-core type " + name + " not found in BeyondNations.Core");
            }
            return type;
        }

        private static string[] fieldsOf(Type type) {
            List<string> names = new List<string>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                names.Add(field.Name);
            }
            return names.ToArray();
        }

        public static readonly Dictionary<Type, Entry> Manifest = new Dictionary<Type, Entry> {
            [typeof(Simulation)] = new Entry {
                Saved = new[] { "gameConfig", "random", "tickCounter", "timeOfDay", "player", "eventRepository", "entityRepository",
                    "environment", "worldGenerator", "nationRepository", "pawnNameGenerator", "nationNameGenerator", "settlementLife",
                    "diplomacy", "playerTerritory", "playerTerritoryKnown", "traitRandom", "populationGrowth", "numPawnDeaths", "numPlayerDeaths",
                    "objectiveTracker", "chronicle", "realm", "worldEvents", "tradeCaravans", "eraTracker" },
                // seasons come from the tick count and regions from the seed, so all five are rebuilt (docs/SAVES.md)
                Derived = new[] { "eventProducer", "pawnBehaviorCalculator", "pawnBehaviorExecutor", "lagPreventer",
                    "regionMap", "seasonCalendar", "seasonalWorld", "worldPalette", "nationResources", "reservedGround" },
            },
            [typeof(GameConfig)] = new Entry {
                Saved = new[] { "chunkSize", "locationScale", "respawnPawns", "keepInventoryOnDeath", "lagPreventionEnabled", "worldSeed",
                    "ticksPerSecond", "statusExpirationTicks", "playerWalkSpeed", "playerRunSpeed", "ticksBetweenBehaviorCalculations",
                    "ticksBetweenBehaviorExecutions", "minDistanceBetweenSettlements", "settlementJoinRange", "settlementMetabolismMultiplier",
                    "playerMetabolism", "ticksBetweenSettlementIncome", "renderDistance", "maxNumEntities", "maxNumChunks", "maxNumPawns" },
                // the machine's data directory, not the world's
                Derived = new[] { "beyondNationsDirectoryPath" },
            },
            [typeof(RandomSource)] = new Entry {
                Saved = new[] { "seed", "seedArray", "inext", "inextp" },
            },
            [typeof(TickCounter)] = new Entry {
                Saved = new[] { "totalTicks" },
                Derived = new[] { "ticksPerSecond" },
                Transient = new[] { "mtps", "ticksSinceMeasurement", "lastMeasurement" },
            },
            [typeof(TimeOfDay)] = new Entry {
                Saved = new[] { "startFraction" },
                Derived = new[] { "tickCounter", "ticksPerDay" },
            },
            [typeof(EventRepository)] = new Entry {
                Saved = new[] { "events", "droppedCounts" },
                // subscriptions: the fresh Simulation's chronicle subscribes again as it is built
                Derived = new[] { "listeners", "typedListeners" },
            },
            [typeof(EventProducer)] = new Entry { Derived = new[] { "eventRepository" } },
            [typeof(Event)] = new Entry {
                Saved = new[] { "type", "description" },
                // saved, but the clock it reads is the wall clock, so it is not compared
                Transient = new[] { "date" },
            },
            [typeof(EntityRepository)] = new Entry {
                Saved = new[] { "entities", "entityIds", "orderedEntities" },
                Derived = new[] { "random" },
            },
            [typeof(Entity)] = saved("id", "type", "name", "markedForDeletion", "visible", "inventory", "position", "velocity", "appearance"),
            [typeof(EntityId)] = saved("id"),
            [typeof(Pawn)] = saved("random", "speed", "nationId", "homeSettlementId", "targetEntity", "currentBehaviorType", "distanceThreshold",
                "energy", "metabolism", "relationships", "currentSettlementId", "millTarget", "hasMillTargetValue", "lastConversationTicks",
                "order", "traits", "settler"),
            // the open ground a refusal just named: taken by ReservedGround on the next tick
            [typeof(Player)] = new Entry {
                Saved = new[] { "walkSpeed", "runSpeed", "currentSpeed", "renderDistance", "horizontalInput", "verticalInput",
                    "jumpRequested", "yaw", "nationId", "homeSettlementId", "status", "autoWalk", "energy", "metabolism", "relationships",
                    "currentSettlementId", "mealsEaten", "marketSales" },
                // pushingInside: whether the "cannot walk inside" line was said for this push
                Transient = new[] { "pointedOutGround", "pushingInside" },
            },
            [typeof(Settlement)] = new Entry {
                Saved = new[] { "color", "nationId", "nationName", "currentlyPresentEntities", "market", "buildings",
                    "residentCount", "drawnLayoutSignature", "claimRadius", "siegeText", "ownerId", "ownerName" },
                // from the saved era, by EraTracker.applyRules at the end of a load
                Derived = new[] { "buildingEra", "tierCap" },
            },
            [typeof(Chicken)] = saved("random", "speed", "wanderTarget", "wanderTimer", "wanderInterval"),
            // dogs and cats (docs/PETS.md); pet-core's types are internal to Core, so they are named below
            [typeof(Animal)] = new Entry {
                Saved = new[] { "kind", "seed", "speed", "wanderCount", "wanderTarget", "wanderTimer", "pet", "moodDay", "clock", "feedTimes" },
                // rebuilt on load by replaying the remembered meals
                Derived = new[] { "bond" },
                // the follow controller's idle, nap and wander timers start afresh after a load;
                // the pose is what the last step showed
                Transient = new[] { "brain", "pose" },
            },
            [petCore("PetRecord")] = new Entry {
                Saved = new[] { "Name", "Kind", "Mode", "Happiness", "HasStay", "Stay", "FedDay", "TreatsDay", "TreatsToday", "PetDay", "PetsToday", "AdoptedDay" },
                // the id is the entity's, the owner is always the player, and the rest are pet-core
                // features Beyond Nations does not use yet (homes, locking, trusted players, extras)
                Derived = new[] { "Id", "Owner", "Home", "Locked", "Trusted", "Extra" },
            },
            [petCore("Vec3")] = saved("X", "Y", "Z"),
            [petCore("Bond")] = new Entry { Derived = new[] { "_r", "_started", "_last", "<Feeds>k__BackingField" } },
            [petCore("BondRules")] = new Entry { Derived = fieldsOf(petCore("BondRules")) },
            [petCore("FollowController")] = new Entry { Transient = fieldsOf(petCore("FollowController")) },
            [petCore("FollowRules")] = new Entry { Transient = fieldsOf(petCore("FollowRules")) },
            [petCore("PetRandom")] = new Entry { Transient = fieldsOf(petCore("PetRandom")) },
            [typeof(Sapling)] = new Entry { Saved = new[] { "height", "plantedTick", "growTime" }, Derived = new[] { "tickCounter" } },
            [typeof(AppleTree)] = saved("height"),
            [typeof(ItemDrop)] = saved("itemStack"),
            [typeof(Rock)] = new Entry(),
            [typeof(Status)] = new Entry {
                Saved = new[] { "ticksToExpire", "status", "tickLastSet", "duplicateMessageCount" },
                Derived = new[] { "tickCounter" },
                // which messages share the line this step: the saved text is the line
                Transient = new[] { "parts", "stepping", "joinable", "showingNote" },
            },
            [typeof(Inventory)] = saved("slots", "toolWear"),
            [typeof(ItemSlot)] = saved("itemStack"),
            [typeof(ItemStack)] = saved("item", "quantity"),
            [typeof(Item)] = saved("type"),
            [typeof(Appearance)] = saved("parts", "label", "labelOffset", "labelScale"),
            [typeof(AppearancePart)] = saved("kind", "offset", "scale", "color"),
            [typeof(Rgba)] = saved("r", "g", "b", "a"),
            [typeof(Market)] = saved("random", "stalls", "maxNumStalls", "totalNumItemsBought", "totalNumItemsSold", "prices"),
            [typeof(MarketPrices)] = saved("pressure", "reference"),
            [typeof(Caravan)] = saved("nationId", "color", "originId", "destinationId", "state", "escortId", "playerOwned", "earnings",
                "departedTick", "facingX"),
            [typeof(TradeCaravans)] = new Entry {
                Saved = new[] { "lastDispatchTicks", "lastNotableDay", "numDispatched", "numDelivered", "numRaided", "numEscorted" },
                Derived = new[] { "entityRepository", "nationRepository", "eventProducer", "player", "timeOfDay", "needs", "realm" },
            },
            [typeof(TradeNeeds)] = new Entry {
                Derived = new[] { "nationResources", "nationRepository" },
            },
            [typeof(Stall)] = saved("ownerId", "inventory"),
            [typeof(Building)] = saved("type", "slot", "level"),
            [typeof(NationOrder)] = saved("nationId", "itemType", "quantity", "delivered"),
            [typeof(Nation)] = new Entry {
                Saved = new[] { "random", "id", "name", "leaderId", "members", "roles", "color", "settlements" },
                // from the saved era, by EraTracker.applyRules at the end of a load
                Derived = new[] { "settlementLimit", "sheltered", "forewarned" },
            },
            [typeof(NationId)] = saved("guid"),
            [typeof(NationRepository)] = new Entry {
                Saved = new[] { "nations", "nationIds", "relations" },
                Derived = new[] { "random" },
            },
            [typeof(NationRelations)] = new Entry {
                Saved = new[] { "scores", "alliances", "denounced" },
                Derived = new[] { "eventProducer" },
            },
            [typeof(Diplomacy)] = new Entry {
                Saved = new[] { "round", "siegeProgress", "besiegers" },
                Derived = new[] { "nationRepository", "entityRepository", "eventProducer", "player", "realm" },
                // reset every round; and only what the status line has already told
                Transient = new[] { "playerRaidedThisRound", "toldPlayer" },
            },
            [typeof(PopulationGrowth)] = new Entry {
                Saved = new[] { "random", "nameGenerator", "lastBirthTicks", "lastImmigrationTicks", "lastSettlerTicks", "numSettlers",
                    "numSecessions", "lastWandererTick", "numBirths", "numImmigrants", "numWanderers" },
                Derived = new[] { "entityRepository", "nationRepository", "environment", "eventProducer", "gameConfig", "player", "realm", "seasonCalendar" },
            },
            [typeof(PawnNameGenerator)] = new Entry { Saved = new[] { "generated" }, Derived = new[] { "random" } },
            [typeof(NationNameGenerator)] = new Entry { Saved = new[] { "generated" }, Derived = new[] { "random" } },
            [typeof(SettlementLife)] = saved("random"),
            [typeof(beyondnations.Environment)] = new Entry { Saved = new[] { "random", "id", "chunks" }, Derived = new[] { "entityRepository" } },
            [typeof(EnvironmentId)] = saved("guid"),
            [typeof(Chunk)] = new Entry {
                Saved = new[] { "random", "id", "size", "locations", "xpos", "zpos" },
                // from the coordinates and size
                Derived = new[] { "position", "name" },
            },
            [typeof(ChunkId)] = saved("guid"),
            [typeof(Location)] = new Entry {
                Saved = new[] { "id", "color", "entityIds" },
                // from the chunk's coordinates and location scale
                Derived = new[] { "position", "scale", "name" },
            },
            [typeof(LocationId)] = saved("guid"),
            [typeof(WorldGenerator)] = new Entry {
                Saved = new[] { "currentChunkX", "currentChunkZ" },
                Derived = new[] { "pawnNameGenerator", "random", "environment", "player", "eventProducer", "chunkSize", "locationScale",
                    "entityRepository", "gameConfig", "traitRandom", "regionMap" },
            },
            [typeof(ObjectiveTracker)] = new Entry {
                Saved = new[] { "currentIndex", "ambitionsGenerated", "currentProgress", "evaluatedOnce", "lastCompleted", "lastCompletedTick" },
                // the arc and the n-th ambition come from ObjectiveCatalog, rebuilt to the saved length
                Derived = new[] { "objectives", "ambitionFactory" },
            },
            [typeof(Objective)] = new Entry { Derived = new[] { "id", "title", "progress", "hint", "reward", "ambition" } },
            [typeof(ScaledAmbition)] = new Entry {
                // the catalog's code and the era's floor, rebuilt with the ambition
                Derived = new[] { "choose", "rebuild", "floor" },
                // the current ambition's goal comes back from its saved progress counter (ObjectiveTracker.load);
                // a finished one's is not saved, and shows its era's floor after a load (ScaledAmbition)
                Transient = new[] { "goal" },
            },
            [typeof(VictoryAmbition)] = new Entry {
                // the catalog's "Win the game" text and reward, rebuilt with the ambition
                Derived = new[] { "winTitle", "winHint", "winReward" },
                // whether it was made after a victory: looked at again on the first evaluation, or brought
                // back with a post-victory goal's saved counter (VictoryAmbition.restore)
                Transient = new[] { "decided", "afterVictory" },
            },
            [typeof(AmbitionGoal)] = new Entry { Derived = new[] { "label", "target", "title", "measure", "hint", "reward" } },
            [typeof(ObjectiveReward)] = new Entry { Derived = new[] { "items" } },
            [typeof(ObjectiveProgress)] = saved("complete", "label", "current", "target", "secondLabel", "secondCurrent", "secondTarget"),
            [typeof(Chronicle)] = new Entry {
                Saved = new[] { "entries", "totalRecorded", "nationsFounded", "raidsToldToday", "raidDay" },
                // the player's nations, read off the kept lines again after a load (getPlayerNations)
                Transient = new[] { "playerNations", "playerNationsFor", "playerNationsAt" },
                Derived = new[] { "entityRepository", "nationRepository", "timeOfDay", "tickCounter", "seed", "capacity" },
            },
            [typeof(ChronicleEntry)] = saved("sequence", "eventType", "tick", "day", "partOfDay", "text", "nationIds", "entityIds"),
            [typeof(WorldEvents)] = new Entry {
                Saved = new[] { "random", "nextPlayerEventTick", "nextWorldEventTick", "numEvents", "numPlayerEvents", "lastPlayerEventId",
                    "pending", "effects" },
                // the events themselves are code, registered again as the Simulation is built
                Derived = new[] { "registry" },
            },
            [typeof(WorldEventRegistry)] = new Entry { Derived = new[] { "events" } },
            [typeof(WorldEventInstance)] = saved("eventId", "sequence", "startTick", "deadlineTick", "forPlayer", "nationId", "otherNationId",
                "settlementId", "entityId", "magnitude"),
            [typeof(WorldEffect)] = saved("kind", "nationId", "settlementId", "startTick", "endTick", "nextTick"),
            // stateless: everything about one happening is in its WorldEventInstance
            [typeof(DroughtEvent)] = new Entry(),
            [typeof(SicknessEvent)] = new Entry(),
            [typeof(WanderersEvent)] = new Entry(),
            [typeof(BanditCampEvent)] = new Entry(),
            [typeof(ClaimantEvent)] = new Entry(),
            [typeof(BountifulHarvestEvent)] = new Entry(),
            [typeof(LostTravellerEvent)] = new Entry(),
            [typeof(StorehouseFireEvent)] = new Entry(),
            [typeof(RareMerchantEvent)] = new Entry(),
            [typeof(EraTracker)] = new Entry {
                Saved = new[] { "era", "reachedTicks", "outcome", "outcomeTick", "outcomeAcknowledged", "everHeldSettlement",
                    "collapseSinceTick", "nationName", "peakMembers", "peakSettlements", "peakFunds", "history", "lastChronicleSequence",
                    "ambitionEras" },
                // counted again once a second, and at the end of a load, for the members hint
                Transient = new[] { "strangersLeft", "worldFull" },
            },
            [typeof(HistoryEntry)] = saved("tick", "day", "partOfDay", "text", "milestone"),
            [typeof(PawnBehaviorCalculator)] = new Entry {
                Derived = new[] { "random", "environment", "entityRepository", "nationRepository", "gameConfig", "tickCounter", "timeOfDay", "seasonCalendar", "reservedGround" },
            },
            [typeof(PawnBehaviorExecutor)] = new Entry {
                Derived = new[] { "nationNameGenerator", "random", "environment", "nationRepository", "eventProducer", "entityRepository", "tickCounter", "seasonCalendar", "realm", "gameConfig", "reservedGround" },
            },
            // the opening comes from the tick count and the player's home; a site held
            // for the player lasts two minutes and a load lets it go (docs/SAVES.md)
            [typeof(ReservedGround)] = new Entry {
                Derived = new[] { "player", "tickCounter" },
                Transient = new[] { "heldSite", "heldUntilTick" },
            },
            // seasons and regions: no state of their own (docs/SAVES.md)
            [typeof(RegionMap)] = new Entry {
                Derived = new[] { "seed", "chunkLength" },
                // a memo of lookups already made: a loaded world fills it again as it asks
                Transient = new[] { "cache" },
            },
            [typeof(SeasonCalendar)] = new Entry { Derived = new[] { "timeOfDay" } },
            [typeof(SeasonalWorld)] = new Entry {
                Derived = new[] { "calendar", "regionMap", "environment", "entityRepository", "gameConfig", "player", "random",
                    "nationRepository", "eventProducer" },
            },
            [typeof(WorldPalette)] = new Entry {
                Derived = new[] { "calendar", "regionMap" },
                // worked out afresh by every frame's beginFrame
                Transient = new[] { "seasonTint", "seasonAmount", "leaf" },
            },
            [typeof(NationResources)] = new Entry { Derived = new[] { "entityRepository", "regionMap" } },
            [typeof(Realm)] = new Entry {
                Saved = new[] { "lawRound", "laws", "wars", "truces", "envoys", "lineage", "reignStartTick", "runOver", "notice", "noticeShown" },
                Derived = new[] { "nationRepository", "entityRepository", "eventProducer", "player", "diplomacy", "gameConfig", "tickCounter" },
                // deliberately not saved: a loaded world warns of old age again before it comes
                Transient = new[] { "oldAgeWarnedAt" },
            },
            [typeof(NationLaws)] = saved("nationId", "levels", "pending", "proclaimedAt", "lastTaxCollected", "totalTaxCollected", "deserters"),
            [typeof(Reign)] = saved("name", "nationName", "startTick", "endTick", "cause"),
            [typeof(SuccessionNotice)] = saved("previousName", "heirName", "nationName", "reignTicks", "reason", "lineEnded"),
            [typeof(LagPreventer)] = new Entry {
                Derived = new[] { "gameConfig", "tickCounter", "entityRepository", "environment" },
            },
        };

        /**
        * Event subclasses carry live references to whatever the event was
        * about. A save keeps only the event's type, description and date
        * (RestoredEvent), so their own fields are transient by design.
        */
        public static bool isEventPayload(Type type) {
            return typeof(Event).IsAssignableFrom(type) && type != typeof(Event);
        }

        public static bool isTransient(Type declaringType, string field) {
            if (isEventPayload(declaringType)) {
                return true;
            }
            Entry entry;
            return Manifest.TryGetValue(declaringType, out entry) && Array.IndexOf(entry.Transient, field) >= 0;
        }

        /**
        * Every Core type a Simulation can hold: the types of its fields, their
        * element types, and every Core subclass of each (so all entity and
        * event kinds count), followed transitively.
        */
        public static List<Type> reachableTypes() {
            Assembly core = typeof(Simulation).Assembly;
            List<Type> all = new List<Type>(core.GetTypes());
            List<Type> found = new List<Type>();
            HashSet<Type> seen = new HashSet<Type>();
            Queue<Type> queue = new Queue<Type>();
            queue.Enqueue(typeof(Simulation));
            while (queue.Count > 0) {
                Type type = queue.Dequeue();
                if (type == null || !seen.Add(type)) {
                    continue;
                }
                if (type.IsArray) {
                    queue.Enqueue(type.GetElementType());
                    continue;
                }
                if (type.IsGenericType) {
                    foreach (Type argument in type.GetGenericArguments()) {
                        queue.Enqueue(argument);
                    }
                }
                if (Nullable.GetUnderlyingType(type) != null) {
                    queue.Enqueue(Nullable.GetUnderlyingType(type));
                }
                if (type.Assembly != core || type.IsEnum) {
                    continue;
                }
                found.Add(type);
                foreach (Type candidate in all) {
                    if (candidate != type && type.IsAssignableFrom(candidate) && !candidate.IsInterface) {
                        queue.Enqueue(candidate);
                    }
                }
                if (type.BaseType != null) {
                    queue.Enqueue(type.BaseType);
                }
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                    queue.Enqueue(field.FieldType);
                }
            }
            return found;
        }

        public static List<string> declaredFields(Type type) {
            List<string> names = new List<string>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                names.Add(field.Name);
            }
            return names;
        }
    }
}
