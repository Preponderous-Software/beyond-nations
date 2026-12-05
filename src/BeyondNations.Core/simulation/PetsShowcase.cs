using System.Collections.Generic;
using System.Numerics;

namespace beyondnations {

    /**
    * Dogs and cats, for screenshots (docs/PETS.md): the player out in the
    * wilds with a dog that follows at heel, a cat told to stay a little way
    * off, and a wild dog keeping its distance ahead, with meat in the
    * player's pack to win it over.
    */
    public static class PetsShowcase {

        public static Animal stage(Simulation simulation) {
            Player player = simulation.getPlayer();
            EntityRepository entities = simulation.getEntityRepository();
            Vector3 at = player.getPosition();
            Vector3 forward = player.getForward();
            Vector3 right = new Vector3(forward.Z, 0, -forward.X);
            float ground = Animal.GroundHeight;
            int today = simulation.getTimeOfDay().getDay();

            Animal dog = new Animal(new Vector3(at.X, ground, at.Z) - forward * 4 + right * 3, Animal.Dog, 101);
            Animal cat = new Animal(new Vector3(at.X, ground, at.Z) + forward * 10 - right * 7, Animal.Cat, 202);
            Animal wild = new Animal(new Vector3(at.X, ground, at.Z) + forward * 22 + right * 6, Animal.Dog, 303);
            entities.addEntity(dog);
            entities.addEntity(cat);
            entities.addEntity(wild);

            List<string> taken = new List<string>();
            dog.stageAsCompanion(today, taken, 1);
            taken.Add(dog.getName());
            cat.stageAsCompanion(today, taken, 2);
            cat.setMode(PetCore.PetMode.Stay);

            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 3);
            return wild;
        }
    }
}
