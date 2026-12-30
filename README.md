# Smart Botanists

Botanists keep their own mushroom spawn stations stocked.

A spawn station needs grain bags and spore syringes. When it runs out it stands still until
somebody brings more, usually a handler. With this mod the botanist assigned to the station
fetches them from the rack in their own Supplies field, whenever they have nothing else to do.

Every property has a hard cap on employees, so a handler who no longer has to feed spawn
stations is a handler you can use for something else.

## What it does

When a botanist is idle, the mod checks the spawn stations assigned to them. If the grain bag
or syringe slot has room and the supply rack has stock, the botanist walks over and brings it.
Empty slots go first. It uses the game's own delivery behaviour.

- Only grain bags and spore syringes are ever carried. Soil, seeds and fertilizer in the same
  rack are left alone.
- Regular work goes first. A supply run is only handed to a botanist who is doing nothing.
- No supplies picked, or no spawn station assigned, means nothing changes.
- The game decides whether an employee may work, so unpaid botanists do not fetch either.

## Settings

`UserData/MelonPreferences.cfg`, category `SmartBotanist`. Press **F9** in game to re-read
them without restarting.

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | Master switch. Off is fully vanilla. |
| `MaxPerTrip` | 20 | Most items carried in one trip. |
| `MinPerTrip` | 5 | Do not walk for fewer than this, unless the slot is empty. Never more than half a stack. |
| `CheckIntervalSeconds` | 2 | Seconds between checks per botanist. |
| `Debug` | false | Write every decision to the log. |

## Compatibility

- Requires MelonLoader. Built and tested on Schedule I 0.4.9f5.
- Two postfixes, on `Botanist.UpdateBehaviour` and `MoveItemBehaviour.Initialize`. Nothing is
  stored in your save.
- Multiplayer is untested.

## Building

Needs the .NET SDK and an installed copy of the game with MelonLoader. If the game is not in
the default Steam folder, copy `Directory.Build.props.example` to `Directory.Build.props` and
set the path. Then run `dotnet build -c Release`, or `package.ps1` for a release zip.

## Credits

Built by CoolCraftBuilds. MIT licensed.
