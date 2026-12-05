using System.Numerics;
using PC = PetCore;

namespace beyondnations {

    /**
    * Where the wild dogs and cats are (docs/PETS.md).
    *
    * Whether a chunk has one, which kind and where it stands come from
    * pet-core's Hash3 of the chunk's coordinates and the world seed, not from
    * the world's random stream. So adding animals shifts nothing else in a
    * seeded world (the trees, pawns and chickens of seed 42 are where they
    * were), and a save from before animals can be given them by the same
    * rule when it is loaded.
    */
    public static class WildAnimals {
        /** About one chunk in ten has a dog or a cat. */
        public const double ChancePerChunk = 0.1;

        private const int Salt = 0x0A41A1;

        /** Adds the chunk's animal, if the hash gives it one. Returns it, or null. */
        public static Animal spawnIn(Chunk chunk, int seed, EntityRepository entityRepository) {
            int x = chunk.getX();
            int z = chunk.getZ();
            if (PC.PetRandom.Hash3(x, z, seed ^ Salt) >= ChancePerChunk) {
                return null;
            }
            int size = chunk.getSize();
            int lx = (int) (PC.PetRandom.Hash3(x, z, (seed ^ Salt) + 1) * size);
            int lz = (int) (PC.PetRandom.Hash3(x, z, (seed ^ Salt) + 2) * size);
            Vector3 ground = chunk.getLocation(clamp(lx, size), clamp(lz, size)).getPosition();
            string kind = PC.PetRandom.Hash3(x, z, (seed ^ Salt) + 3) < 0.55 ? Animal.Dog : Animal.Cat;
            int ownSeed = (int) (PC.PetRandom.Hash3(x, z, (seed ^ Salt) + 4) * int.MaxValue);
            Animal animal = new Animal(new Vector3(ground.X, ground.Y + Animal.GroundHeight, ground.Z), kind, ownSeed);
            entityRepository.addEntity(animal);
            return animal;
        }

        /**
        * A world loaded from a save made before animals (format 8 and older)
        * has none: give every generated chunk the animal it would have had.
        * Does nothing when the world already has animals.
        */
        public static int populateIfNone(Environment environment, int seed, EntityRepository entityRepository) {
            if (entityRepository.getNumEntitiesOfType(EntityType.ANIMAL) > 0) {
                return 0;
            }
            int added = 0;
            foreach (Chunk chunk in environment.getChunks()) {
                if (spawnIn(chunk, seed, entityRepository) != null) {
                    added++;
                }
            }
            return added;
        }

        private static int clamp(int index, int size) {
            return index < 0 ? 0 : index >= size ? size - 1 : index;
        }
    }
}
