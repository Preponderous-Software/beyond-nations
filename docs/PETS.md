# Dogs and cats

![A dog companion, Moss, following the player; a cat, Ember, told to stay a little way off; and a wild dog keeping its distance](./screenshots/pets/stage-pets.png)

*`--stage-pets`, seed 42: Moss follows at heel (behind the player, nearest the camera), Ember stays where she was told, and a wild dog to the left keeps its distance. The command bar's **Moss: Stay** button is the same order as `Q`.*

Wild dogs and cats roam the wilds. Win one over with meat and it becomes your companion: it follows you, stays where you leave it or wanders about one spot, and it is happier for a pat and a daily meal. You can keep three.

The rules are [pet-core](https://github.com/Preponderous-Software/pet-core)'s, a small library of pet behaviour shared between games and pinned by language-neutral test vectors. Its C# client is vendored into Core (`src/BeyondNations.Core/vendor/pet-core`, see [THIRD-PARTY.md](./THIRD-PARTY.md)); `Animal` and `PetCommands` adapt it to the world.

## Finding one

About one chunk in ten has a dog or a cat (55 to 45). Whether a chunk has one, which kind, its coat, its speed and where it wanders come from pet-core's `Hash3` of the chunk's coordinates, the world seed and the animal's own seed, not from the world's random stream, so adding animals moved nothing else in a seeded world. A wild one wanders like a chicken, but steps back from the player when they come closer than it trusts them: 8 units while it is wary, 3 once it is nearly won over. Pawns leave them alone.

## Befriending

Press `E` (or tap) facing a wild dog or cat while carrying chicken meat or cooked meat (raw is offered first). pet-core decides:

- **The gate** (`Taming.Check`): with three companions already, or no meat, nothing is eaten and the status line says why.
- **The bond** (`Bond`): each meal it accepts counts, and the third makes it yours. A second meal within 4 seconds of the last is refused ("still eating") and not used up. Ten minutes without a meal and it forgets you, and the count starts again.

Each counted meal says how far along it is (`(2 of 3)`). The third gives it a name, from a pool for its kind, that none of your other companions has; the name floats over it.

## A companion

- **Follow, stay, wander.** `Q`, or the command bar's *Name: Stay / Wander / Follow* button while one is within 30 units, tells the nearest companion the next of: follow you, stay where it stands, wander about that spot. A following companion walks to a place just behind you, runs when you run, and appears beside you if it falls far behind (140 units) or you teleport home (pet-core's `FollowController`, with distances and speeds set for this world, where the player walks at 25 units a second).
- **Mood** (`Mood`, 0 to 100, starting at 70). `E` on a companion feeds it if it has not eaten today and you carry meat (the first meal of a day is worth 15, later snacks 4, three at most), and otherwise pats it (3 each, five a day). Each day that ends without a meal costs 12. The status line names the mood: happy (80 and over), content (50 and over), restless, sad (under 30).

## Saving

Animals are entities of type `ANIMAL`, saved with format 9 ([SAVES.md](./SAVES.md)). A companion's record (name, mode, the spot it stays at, mood, and the days it last ate, had treats and was patted) is saved field by field. A half-finished befriending is kept too: the times of the meals it remembers are saved and replayed into a fresh `Bond` on load. The follow controller's idle, nap and wander timers are not saved, so a companion may idle a moment differently after a load. A save from before animals loads with none, and is given the wild ones its chunks would have had.

## Not yet

- Animals cannot be hurt and do not die.
- Companions have no behaviour of their own around settlements yet.
- The follow controller's poses (sit, lie) are decided but not drawn.
- pet-core's home mode, send-to-spot, lock and trusted players, and naming by the player are not used yet.
- The look is four primitives, which do not turn with the animal.
