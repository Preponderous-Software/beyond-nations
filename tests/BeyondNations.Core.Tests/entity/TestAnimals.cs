using System.Collections.Generic;
using System.Numerics;
using Xunit;

using beyondnations;

namespace beyondnationstests {

    /**
    * Dogs and cats (docs/PETS.md): befriending with meat, a companion's mood,
    * its orders, its following, saving it, and where the wild ones are.
    */
    public class TestAnimals {
        private const float Step = 1f / 50f;

        private readonly RandomSource random = new RandomSource(20261204);
        private readonly EntityRepository entityRepository;
        private readonly InteractCommand interact;
        private readonly Player player;

        public TestAnimals() {
            entityRepository = new EntityRepository(random);
            Environment environment = new Environment(5, 5, entityRepository, random);
            interact = new InteractCommand(environment, new NationRepository(random), new EventProducer(new EventRepository()), entityRepository, random);
            player = new Player(5, 10, new TickCounter(), 500, 200, random);
            player.setPosition(Vector3.Zero);
            player.getInventory().clear();
            entityRepository.addEntity(player);
        }

        private Animal addAnimal(string kind, Vector3 position) {
            Animal animal = new Animal(position, kind, 7);
            entityRepository.addEntity(animal);
            return animal;
        }

        /** Lets the animal's own clock run on, as the simulation does each step. */
        private void wait(Animal animal, float seconds) {
            for (float t = 0; t < seconds; t += Step) {
                if (animal.isCompanion()) {
                    animal.accompany(Step, player, false);
                } else {
                    animal.roam(Step, player);
                }
            }
            animal.setPosition(new Vector3(2, animal.getPosition().Y, 0));
        }

        private string status() {
            return player.getStatus().getStatus();
        }

        private Animal befriend(string kind) {
            Animal animal = addAnimal(kind, new Vector3(2, 0, 0));
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 3);
            for (int meal = 0; meal < 3; meal++) {
                PetCommands.interact(player, animal, entityRepository, 0);
                wait(animal, 5);
            }
            Assert.True(animal.isCompanion());
            return animal;
        }

        // --- befriending ---

        [Fact]
        public void testAWildDog_WithoutMeat_StaysWild() {
            Animal dog = addAnimal(Animal.Dog, new Vector3(2, 0, 0));

            interact.execute(player);

            Assert.False(dog.isCompanion());
            Assert.Contains("watches you warily", status());
        }

        [Fact]
        public void testThreeMeals_AFewSecondsApart_MakeACompanion() {
            Animal dog = addAnimal(Animal.Dog, new Vector3(2, 0, 0));
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 5);

            interact.execute(player);
            Assert.Contains("(1 of 3)", status());
            wait(dog, 5);
            interact.execute(player);
            Assert.Contains("(2 of 3)", status());
            wait(dog, 5);
            interact.execute(player);

            Assert.True(dog.isCompanion());
            Assert.Contains("is your companion", status());
            Assert.NotEqual("Dog", dog.getName());
            Assert.Equal(dog.getName(), dog.getAppearance().getLabel());
            Assert.Equal(2, player.getInventory().getNumItems(ItemType.CHICKEN_MEAT));
            Assert.Equal("follow", PetCommands.getModeName(dog));
        }

        [Fact]
        public void testASecondMeal_TooSoon_IsNotEatenOrCounted() {
            Animal cat = addAnimal(Animal.Cat, new Vector3(2, 0, 0));
            player.getInventory().addItem(ItemType.COOKED_MEAT, 2);

            interact.execute(player);
            interact.execute(player);

            Assert.Contains("still eating", status());
            Assert.Equal(1, cat.getFeedsTowardBond());
            Assert.Equal(1, player.getInventory().getNumItems(ItemType.COOKED_MEAT));
        }

        [Fact]
        public void testAWildAnimal_ForgetsAPlayerWhoStaysAwayTenMinutes() {
            Animal dog = addAnimal(Animal.Dog, new Vector3(2, 0, 0));
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 3);
            interact.execute(player);
            wait(dog, 5);
            interact.execute(player);
            Assert.Equal(2, dog.getFeedsTowardBond());

            wait(dog, 601);

            Assert.Equal(0, dog.getFeedsTowardBond());
            interact.execute(player);
            Assert.Contains("(1 of 3)", status());
        }

        [Fact]
        public void testAWaryAnimal_KeepsFurtherOffThanATrustingOne() {
            Animal dog = addAnimal(Animal.Dog, new Vector3(2, 0, 0));
            float wary = dog.keepAway();
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 2);
            interact.execute(player);
            wait(dog, 5);
            interact.execute(player);

            Assert.True(dog.keepAway() < wary);
        }

        [Fact]
        public void testAWildAnimal_TooClose_StepsAwayFromThePlayer() {
            Animal dog = addAnimal(Animal.Dog, new Vector3(1, 0, 0));

            dog.roam(Step, player);

            Assert.True(dog.getVelocity().X > 0);
        }

        [Fact]
        public void testAFourthCompanion_IsRefused() {
            befriend(Animal.Dog);
            befriend(Animal.Cat);
            befriend(Animal.Dog);
            Animal fourth = addAnimal(Animal.Cat, new Vector3(2, 0, 0));
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 1);

            PetCommands.interact(player, fourth, entityRepository, 0);

            Assert.False(fourth.isCompanion());
            Assert.Contains("already have 3 companions", status());
            Assert.Equal(1, player.getInventory().getNumItems(ItemType.CHICKEN_MEAT));
        }

        [Fact]
        public void testCompanions_GetDifferentNames() {
            HashSet<string> names = new HashSet<string>();
            names.Add(befriend(Animal.Dog).getName());
            names.Add(befriend(Animal.Dog).getName());
            names.Add(befriend(Animal.Dog).getName());

            Assert.Equal(3, names.Count);
        }

        // --- a companion's mood ---

        [Fact]
        public void testAPat_RaisesMood_UntilTheDaysFussIsUsed() {
            Animal dog = befriend(Animal.Dog);
            double before = dog.getHappiness();

            PetCommands.interact(player, dog, entityRepository, 0);
            Assert.Contains("You scratch", status());
            Assert.True(dog.getHappiness() > before);

            for (int i = 0; i < 5; i++) {
                PetCommands.interact(player, dog, entityRepository, 0);
            }
            Assert.Contains("all the fuss it wants today", status());
        }

        [Fact]
        public void testADayWithoutAMeal_LowersMood_AndAMealTheNextDayLiftsIt() {
            Animal cat = befriend(Animal.Cat);
            double start = cat.getHappiness();

            cat.advanceMood(1);
            cat.advanceMood(2);
            Assert.Equal(start - 12, cat.getHappiness(), 3);
            Assert.True(cat.isHungry(2));

            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 1);
            PetCommands.interact(player, cat, entityRepository, 2);

            Assert.Contains("eats the chicken meat", status());
            Assert.Equal(0, player.getInventory().getNumItems(ItemType.CHICKEN_MEAT));
            Assert.False(cat.isHungry(2));
            Assert.True(cat.getHappiness() > start - 12);
        }

        [Fact]
        public void testAHungryCompanion_WithNoMeat_SaysSoOnceItsPatsAreUsed() {
            Animal dog = befriend(Animal.Dog);
            for (int i = 0; i < 6; i++) {
                PetCommands.interact(player, dog, entityRepository, 3);
            }
            Assert.Contains("is hungry", status());
        }

        // --- orders ---

        [Fact]
        public void testTheModeKey_CyclesFollowStayWander() {
            Animal dog = befriend(Animal.Dog);

            PetCommands.cycleNearestMode(player, entityRepository);
            Assert.Equal("stay", PetCommands.getModeName(dog));
            Assert.Contains("stays here", status());
            PetCommands.cycleNearestMode(player, entityRepository);
            Assert.Equal("wander", PetCommands.getModeName(dog));
            PetCommands.cycleNearestMode(player, entityRepository);
            Assert.Equal("follow", PetCommands.getModeName(dog));
        }

        [Fact]
        public void testTheModeKey_WithNoCompanion_SaysHowToGetOne() {
            Assert.False(PetCommands.cycleNearestMode(player, entityRepository));
            Assert.Contains("Befriend a wild dog or cat", status());
        }

        // --- following ---

        [Fact]
        public void testAFollowingCompanion_HeadsForThePlayer() {
            Animal dog = befriend(Animal.Dog);
            dog.setPosition(new Vector3(25, Animal.GroundHeight, 0));

            for (int i = 0; i < 50; i++) {
                dog.accompany(Step, player, false);
                MovementIntegrator.step(dog, Step, Animal.GroundHeight);
            }

            Assert.True(dog.getPosition().X < 25);
        }

        [Fact]
        public void testAFollowingCompanion_FarBehind_CatchesUpAtOnce() {
            Animal dog = befriend(Animal.Dog);
            dog.setPosition(new Vector3(500, Animal.GroundHeight, 0));

            dog.accompany(Step, player, false);

            Assert.True(Vector3.Distance(dog.getPosition(), player.getPosition()) < 50);
        }

        [Fact]
        public void testAStayingCompanion_KeepsToItsSpot() {
            Animal dog = befriend(Animal.Dog);
            dog.setPosition(new Vector3(20, Animal.GroundHeight, 0));
            PetCommands.cycleNearestMode(player, entityRepository);
            player.setPosition(new Vector3(-20, 1, 0));

            for (int i = 0; i < 200; i++) {
                dog.accompany(Step, player, false);
                MovementIntegrator.step(dog, Step, Animal.GroundHeight);
            }

            Assert.True(Vector3.Distance(dog.getPosition(), new Vector3(20, Animal.GroundHeight, 0)) < 5);
        }

        // --- interact picks the animal ---

        [Fact]
        public void testInteract_InFrontOfADog_ActsOnTheDog() {
            addAnimal(Animal.Dog, player.getForward() * 2);

            interact.execute(player);

            Assert.Contains("watches you warily", status());
        }

        [Fact]
        public void testInteract_HasATargetWithOnlyADogInReach() {
            addAnimal(Animal.Dog, new Vector3(2, 0, 0));

            Assert.True(interact.hasTargetInRange(player));
        }

        // --- saving ---

        [Fact]
        public void testACompanionAndAHalfBefriendedAnimal_SurviveASave() {
            GameConfig config = new GameConfig();
            config.setWorldSeed(42);
            Simulation world = new Simulation(config);
            for (int i = 0; i < 100; i++) {
                world.fixedUpdate(Step);
            }
            Player hero = world.getPlayer();
            hero.getInventory().addItem(ItemType.CHICKEN_MEAT, 5);
            Animal companion = new Animal(hero.getPosition() + new Vector3(2, 0, 0), Animal.Cat, 11);
            Animal shy = new Animal(hero.getPosition() + new Vector3(-2, 0, 0), Animal.Dog, 12);
            world.getEntityRepository().addEntity(companion);
            world.getEntityRepository().addEntity(shy);
            for (int meal = 0; meal < 3; meal++) {
                PetCommands.interact(hero, companion, world.getEntityRepository(), 0);
                for (int i = 0; i < 250; i++) {
                    world.fixedUpdate(Step);
                }
            }
            PetCommands.interact(hero, shy, world.getEntityRepository(), 0);
            PetCommands.cycleNearestMode(hero, world.getEntityRepository());
            Assert.True(companion.isCompanion());

            Simulation copy = SaveGame.decode(SaveGame.encode(world, "test"));

            string difference = WorldComparer.difference(world, copy);
            Assert.True(difference == null, difference);
            Animal loadedCompanion = (Animal) copy.getEntityRepository().getEntity(companion.getId());
            Animal loadedShy = (Animal) copy.getEntityRepository().getEntity(shy.getId());
            Assert.True(loadedCompanion.isCompanion());
            Assert.Equal(companion.getName(), loadedCompanion.getName());
            Assert.Equal(companion.getName(), loadedCompanion.getAppearance().getLabel());
            Assert.Equal(PetCommands.getModeName(companion), PetCommands.getModeName(loadedCompanion));
            Assert.Equal(companion.getHappiness(), loadedCompanion.getHappiness());
            Assert.Equal(1, loadedShy.getFeedsTowardBond());
            Assert.False(loadedShy.isCompanion());
        }

        // --- the wild ones ---

        [Fact]
        public void testANewWorld_HasWildAnimals_ThatComeFromItsSeed() {
            int Count(int seed) {
                GameConfig config = new GameConfig();
                config.setWorldSeed(seed);
                Simulation world = new Simulation(config);
                for (int i = 0; i < 50; i++) {
                    world.fixedUpdate(Step);
                }
                return world.getEntityRepository().getNumEntitiesOfType(EntityType.ANIMAL);
            }
            int first = Count(42);
            Assert.True(first > 0);
            Assert.Equal(first, Count(42));
        }

        [Fact]
        public void testAWorldWithoutAnimals_IsGivenThemOnce() {
            GameConfig config = new GameConfig();
            config.setWorldSeed(42);
            Simulation world = new Simulation(config);
            int wild = world.getEntityRepository().getNumEntitiesOfType(EntityType.ANIMAL);
            foreach (Entity animal in world.getEntityRepository().getEntitiesOfType(EntityType.ANIMAL)) {
                world.getEntityRepository().removeEntity(animal);
            }

            int added = WildAnimals.populateIfNone(world.getEnvironment(), 42, world.getEntityRepository());

            Assert.Equal(wild, added);
            Assert.Equal(0, WildAnimals.populateIfNone(world.getEnvironment(), 42, world.getEntityRepository()));
        }

        [Fact]
        public void testLagPrevention_MayClearWildAnimals_ButNeverACompanion() {
            Animal companion = befriend(Animal.Dog);
            List<Animal> wild = new List<Animal>();
            for (int i = 0; i < 60; i++) {
                wild.Add(addAnimal(Animal.Cat, new Vector3(i, 0, 40)));
            }
            GameConfig config = new GameConfig();
            typeof(GameConfig).GetField("maxNumEntities", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(config, 1);
            LagPreventer lag = new LagPreventer(config, new TickCounter(), entityRepository, new Environment(5, 5, entityRepository, random));

            for (int round = 0; round < 5; round++) {
                lag.markEntitiesForDeletion();
            }

            Assert.False(companion.isMarkedForDeletion());
            Assert.Contains(wild, animal => animal.isMarkedForDeletion());
        }
    }
}
