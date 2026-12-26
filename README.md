# Building Wands Server Guard

A **server-only** add-on for [QP's Building Wands](https://mods.vintagestory.at/buildingwands) (Vintage Story 1.22)
that makes the server check wand placements. Players install nothing extra.

## Why

Building Wands 1.0.2 works out which blocks to fill on the client and sends that list to the server. The server
checks land claims, reinforcement and that the player has enough blocks, then places them. It does not check that the
player holds a wand, how far away the blocks are (range and the 1000-block cap are client-side only), or that the
blocks form a shape a wand could make. A modified client could place its own blocks anywhere in unclaimed, loaded land.

## What it checks

| Check | Default |
|---|---|
| Player holds a building wand in the active hotbar slot | |
| No more blocks than the cap | 1000 |
| No block further than this from the player's eyes | 64 blocks |
| Block nearest the player within their reach plus slack | reach + 3 |
| All blocks touch each other (face, edge or corner) | |
| Time since this player's last wand use | 250 ms |

Normal wand use always passes: lines and areas connect through faces, the checker pattern through corners.
Creative-mode players are not checked, like the original. A refused use places nothing; the player sees
`Building wand: <reason>.` and the server log gets a `[WandGuard]` line.

Config `ModConfig/BuildingWandsGuard.json`:

```json
{ "MaxBlocks": 1000, "MaxDistance": 64, "ReachSlack": 3, "CooldownMs": 250, "LogRejections": true }
```

## How it works

A Harmony prefix on `buildingwands.buildingwandsModSystem.HandleBlockPlacementPacket`. The original mod is not
modified or redistributed. If the handler can't be found (e.g. renamed in a Building Wands update), the add-on logs an
error and does nothing.

## Building

```sh
dotnet build -c Release -p:VINTAGE_STORY=/path/to/vintagestory
BUILDINGWANDS_DLL=/path/to/buildingwands.dll dotnet run -c Release --project tests/Tests.csproj -p:VINTAGE_STORY=/path/to/vintagestory
```

Tested against Vintage Story 1.22.8 and Building Wands 1.0.2. Made for the ProsperCraft server. MIT license
(this add-on only; Building Wands belongs to QPTech and is not included).

Download it from [ModDB](https://mods.vintagestory.at/buildingwandsguard). Report problems in [Issues](https://github.com/ProsperCraft/BuildingWandsGuard/issues).

**For the Vintage Story developers** — Anego Studios and the original game authors may [reuse any of our own code in the game](UPSTREAM-PERMISSION.md), including in commercial releases.
