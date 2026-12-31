# CaveDiver.bot

**CaveDiver.bot is a 2D horror roguelike about a small light robot in a cave that is completely dark and never stays the same.** You only see what your light touches. Your light and your weapon run on the same battery, so every shot costs you some of your sight. And when you walk away from a part of the cave, it may be different when you come back.

Made in Unity 6 (C#, Universal Render Pipeline 2D). It runs in the browser and on Windows.

## The idea

The whole game grew out of one question: *what if light was the thing you had to spend?*

- **Light is a resource.** The flashlight drains the same battery that you throw at enemies. Turning it off saves energy and hides you, but then you can't see.
- **The dark is real.** Nothing outside your light is drawn. All you may notice is a pair of glowing eyes.
- **The cave shifts.** Parts you leave behind are thrown away and grow back differently. You never see it happen, you only hear the rock move.

## How a run works

1. Find the power cores hidden in the cave. A violet arrow points the way.
2. Bring them to the lift while more and more creatures wake up.
3. Spend the gold you found on one of three upgrade cards, then go deeper.
4. Survive four floors. Something is waiting on the last one.

Dying ends the run, but you keep your gold and the upgrades you bought.

**What's in it**

- 4 floors and a final boss
- 15 biomes with their own look, dangers and creatures, such as a frozen cavern, a buried town and a giant hive
- 21 kinds of enemies, each with its own behavior: one hunts by sound, one freezes in your light, one pretends to be something harmless
- 40 upgrades with 3 levels each, 8 of them active abilities
- A practice level that teaches the controls

## How it works

**An endless cave.** The cave is generated in chunks of 36 x 36 tiles around the player with cellular automata, and only the closest few exist at any time. The openings between two chunks depend only on the seed, and everything inside a chunk is always connected. Together those two rules guarantee that you can reach every part of the cave, without ever having to look at all of it.

**Smooth walls from square tiles.** Marching squares turns the tile grid into curved rock. The picture and the colliders come from the same outline, so what you see is exactly what you bump into.

**Darkness.** Every time the robot moves, rays are sent out in all directions to find the nearest walls, and everything behind them is covered in black. Extra rays search for the exact position of each corner, which keeps the shadow edges from jumping around.

**Enemies.** All enemies share one base that notices, hunts, searches and gives up. Each species then changes a part of it. They find paths with a breadth-first search over the current cave, and only two can attack at the same time, so fights stay hard but fair.

**Running in a browser.** On a computer, new chunks are made on a second thread. Browsers only give the game one, which froze the first web version as soon as a new game started. There, the cave is now built in tiny steps between frames.

## Controls

| Key | Action |
|---|---|
| WASD | Move |
| Mouse | Aim the light |
| Left click | Shoot |
| Shift | Sprint |
| Space twice | Dash |
| F | Light on or off |
| R | Use a spare battery |
| C (hold) | Pick things up |
| E | Use the lift |
| Q / right click | Abilities |
| X (hold, at a lift) | Give up the run |
| Esc | Pause |

## Open it in Unity

1. Clone this repository.
2. Open the folder with **Unity 6000.7.1f1** through Unity Hub.
3. Open `Assets/Game Lab Summer Institute/Scenes/Start.unity` and press Play.

The game's own code is in `Assets/Scripts`, and the biomes are in `Assets/Biomes`.

## Credits

A game by Arnav Bhatt. It started as a project for the Game Lab Summer Institute and builds on its starter kit.