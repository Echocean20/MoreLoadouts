# More Loadouts

A Nuclear Option mod that lets every pylon and weapon bay carry more of the weapons that really fit it.

![A VT-7 Vagrant with AAM-29 Scythes on its fuselage and wings](images/added-weapons.jpg)

Added weapons have an **x** beside them. This VT-7 Vagrant carries AAM-29 Scythes on its fuselage and wings.

This is not "any weapon anywhere". The weapons each aircraft's maker chose are the guide, and every other combination is checked for size, weight, kind of mount and clipping, also with flaps, landing gear and bay doors moving. Weapons keep their own size.

- Added weapons are at the bottom of each list, each with an **x** to hide the ones you don't want.
- Weapons that would go through one you already put on a nearby pylon are greyed out.
- Aircraft and weapons from other mods are checked too, in the background, the first time you start the game with them. The results are kept.
- Weapon lists are widened so that long names aren't cut off.

![A greyed out weapon that would hit one on a nearby pylon](images/greyed-out.jpg)

The pair of AAM-36 Scimitars is greyed out, because it would hit the missiles on the outer fuselage pylons.

## Good to know

- **No new weapons or loads.** The mod only shares what already exists. A pylon or bay can get a weapon, or a rack of them, that until now only other pylons or aircraft could take.
- **Not balanced.** Most aircraft can carry a lot more than they were designed to, so expect to have more firepower than the game intends.

## Multiplayer

Everyone needs it, in the same version. A server running it turns away players without it, and on a server without it the added weapons aren't offered.

Checking shapes needs a graphics card. For a dedicated server without one, copy `BepInEx\cache\MoreLoadouts.txt` from a computer that has the same mods.

## Settings

`BepInEx\config\MoreLoadouts.cfg`

| Setting | Default | |
|---|---|---|
| `AI aircraft use added weapons` | `false` | Let computer-controlled aircraft pick from the added weapons too. In multiplayer, the server's setting counts. |
| `Block weapons that touch each other` | `true` | Grey out weapons that would go through one on a nearby pylon. |
| `Show hidden weapons` | `false` | Show the weapons you have hidden again, each with a + to bring it back. |

## Installing

Install it with [NOMM](https://github.com/Combat787/NuclearOptionModManager), or by hand:

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (the `win_x64` download, 5.4 or newer) into the Nuclear Option folder.
2. Put `MoreLoadouts.dll` from the [latest release](../../releases/latest) in `BepInEx\plugins\MoreLoadouts`.

Made for Nuclear Option 0.35 (tested on 0.35.4).

## Building

Needs the .NET SDK, 6 or newer.

```
dotnet build -c Release -p:GameDir="C:\path\to\Nuclear Option"
```

Add `-t:Install` to copy the result into the game. Without `GameDir`, Steam's usual folder is used.

## AI assistance

This mod is AI-assisted. The code and this page were written by an AI (Claude) at the direction of the author, who came up with the features and tried them in the game.

## License

[MIT](LICENSE)
