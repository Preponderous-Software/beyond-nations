using System.Collections.Generic;
using System.Numerics;
using PC = PetCore;

namespace beyondnations {

    /**
    * What the player does with dogs and cats (docs/PETS.md). Interact (E, or
    * a tap) on one calls interact; the pet-mode key and the command bar's
    * button call cycleNearestMode.
    *
    * A wild one is befriended with meat: pet-core's taming gate (the
    * companion limit and the food) and then its bond (three meals a few
    * seconds apart) decide. A companion is fed if it has not eaten today and
    * the player carries meat, and patted otherwise.
    */
    public static class PetCommands {
        /** Raw meat first, then cooked: what a dog or a cat will take. */
        public static readonly ItemType[] Treats = { ItemType.CHICKEN_MEAT, ItemType.COOKED_MEAT };

        /** How far the pet-mode key reaches for a companion. */
        public const float ModeReach = 30f;

        public static void interact(Player player, Animal animal, EntityRepository entityRepository, int today) {
            if (animal.isCompanion()) {
                care(player, animal, today);
            }
            else {
                befriend(player, animal, entityRepository, today);
            }
        }

        private static void befriend(Player player, Animal animal, EntityRepository entityRepository, int today) {
            List<Animal> companions = getCompanions(entityRepository);
            ItemType? treat = treatHeld(player.getInventory());
            PC.TameRequest request = new PC.TameRequest {
                Tameable = true,
                AlreadyPet = false,
                Enabled = true,
                PetCount = companions.Count,
                PetLimit = Animal.MaxCompanions,
                ItemsHeld = treat == null ? 0 : player.getInventory().getNumItems(treat.Value),
                ItemsRequired = 1,
            };
            string the = "The " + animal.describeKind();
            switch (PC.Taming.Check(request)) {
                case PC.TameCheck.AtLimit:
                    player.getStatus().update("You already have " + Animal.MaxCompanions + " companions. " + the + " watches you go.");
                    return;
                case PC.TameCheck.MissingItems:
                    player.getStatus().update(the + " watches you warily. It might come round for some meat.");
                    return;
            }

            List<string> taken = new List<string>();
            foreach (Animal companion in companions) {
                taken.Add(companion.getName());
            }
            PC.BondResult result = animal.feedWild(today, taken, animal.getId().GetHashCode());
            switch (result) {
                case PC.BondResult.TooSoon:
                    player.getStatus().update(the + " is still eating.");
                    return;
                case PC.BondResult.Refused:
                    player.getStatus().update(the + " sniffs the " + ItemNames.getSingularName(treat.Value) + " and turns away.");
                    return;
            }
            player.getInventory().removeItem(treat.Value, 1);
            if (result == PC.BondResult.Befriended) {
                player.getStatus().update(the + " trusts you now. " + animal.getName() + " is your companion and follows you.");
            }
            else {
                player.getStatus().update(the + " takes the " + ItemNames.getSingularName(treat.Value) + " and backs off to eat it ("
                    + animal.getFeedsTowardBond() + " of " + Animal.Befriend.FeedsNeeded + ").");
            }
        }

        private static void care(Player player, Animal animal, int today) {
            ItemType? treat = treatHeld(player.getInventory());
            if (treat != null && animal.isHungry(today) && animal.feedCompanion(today) == PC.FeedResult.Fed) {
                player.getInventory().removeItem(treat.Value, 1);
                player.getStatus().update(animal.getName() + " eats the " + ItemNames.getSingularName(treat.Value) + " (" + describeMood(animal) + ").");
                return;
            }
            double gained = animal.pat(today);
            string touch = animal.getKind() == Animal.Cat ? "You stroke " : "You scratch ";
            if (gained > 0) {
                player.getStatus().update(touch + animal.getName() + " behind the ears (" + describeMood(animal) + ").");
            }
            else if (animal.isHungry(today)) {
                player.getStatus().update(animal.getName() + " is hungry. Some meat would cheer it up.");
            }
            else {
                player.getStatus().update(animal.getName() + " has had all the fuss it wants today (" + describeMood(animal) + ").");
            }
        }

        /**
        * Tells the nearest companion within reach to follow, stay where it
        * is, or wander about that spot, in that order. Returns false (and
        * says why) when none is near.
        */
        public static bool cycleNearestMode(Player player, EntityRepository entityRepository) {
            Animal animal = nearestCompanion(player, entityRepository, ModeReach);
            if (animal == null) {
                player.getStatus().update(getCompanions(entityRepository).Count == 0
                    ? "You have no companion. Befriend a wild dog or cat with meat."
                    : "No companion is close enough to hear you.");
                return false;
            }
            PC.PetMode mode = animal.cycleMode();
            player.getStatus().update(mode == PC.PetMode.Stay ? animal.getName() + " sits and stays here."
                : mode == PC.PetMode.Wander ? animal.getName() + " pads off to explore nearby."
                : animal.getName() + " follows you.");
            return true;
        }

        /** "follow", "stay" or "wander": what the nearest companion is doing, or null with none in reach. */
        public static string describeNearestMode(Player player, EntityRepository entityRepository) {
            Animal animal = nearestCompanion(player, entityRepository, ModeReach);
            return animal == null ? null : getModeName(animal);
        }

        public static string getModeName(Animal animal) {
            return animal.isCompanion() ? PC.PetModes.Name(animal.getMode()) : null;
        }

        /** "happy", "content", "restless" or "sad", from pet-core's 0-100 happiness. */
        public static string describeMood(Animal animal) {
            double h = animal.getHappiness();
            return h >= 80 ? "happy" : h >= 50 ? "content" : animal.isSad() ? "sad" : "restless";
        }

        public static List<Animal> getCompanions(EntityRepository entityRepository) {
            List<Animal> companions = new List<Animal>();
            foreach (Entity entity in entityRepository.getEntitiesOfType(EntityType.ANIMAL)) {
                if (entity is Animal animal && animal.isCompanion() && !animal.isMarkedForDeletion()) {
                    companions.Add(animal);
                }
            }
            return companions;
        }

        public static Animal nearestCompanion(Player player, EntityRepository entityRepository, float reach) {
            Animal best = null;
            float bestDistance = reach;
            foreach (Animal animal in getCompanions(entityRepository)) {
                float distance = Vector3.Distance(player.getPosition(), animal.getPosition());
                if (distance < bestDistance) {
                    best = animal;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static ItemType? treatHeld(Inventory inventory) {
            foreach (ItemType item in Treats) {
                if (inventory.getNumItems(item) > 0) {
                    return item;
                }
            }
            return null;
        }
    }
}
