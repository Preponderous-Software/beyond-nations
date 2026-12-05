using System.Collections.Generic;
using System.Numerics;
using Xunit;

using beyondnations;
using beyondnations.desktop.ui;

namespace beyondnationstests.desktop.ui {

    /** The command bar's companion button (docs/PETS.md): it names the next order, as Q gives it. */
    public class TestCompanionCommand {

        [Fact]
        public void testTheLabel_NamesTheNextOrder() {
            RandomSource random = new RandomSource(5);
            EntityRepository entities = new EntityRepository(random);
            Player player = new Player(5, 10, new TickCounter(), 500, 200, random);
            entities.addEntity(player);
            Animal dog = new Animal(new Vector3(2, 0, 0), Animal.Dog, 9);
            entities.addEntity(dog);
            player.getInventory().addItem(ItemType.CHICKEN_MEAT, 3);
            for (int meal = 0; meal < 3; meal++) {
                PetCommands.interact(player, dog, entities, 0);
                for (int i = 0; i < 250; i++) {
                    dog.roam(1f / 50f, player);
                }
            }
            Assert.True(dog.isCompanion());

            List<string> labels = new List<string>();
            for (int i = 0; i < 4; i++) {
                labels.Add(WorldCommandBar.companionLabel(dog));
                PetCommands.cycleNearestMode(player, entities);
            }

            Assert.Equal(new[] { dog.getName() + ": Stay", dog.getName() + ": Wander", dog.getName() + ": Follow", dog.getName() + ": Stay" }, labels);
        }
    }
}
