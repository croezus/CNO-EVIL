# CNO-EVIL: Nuclear Option Enhanced Visibility, Identification, Linkage

In vanilla, everyone sees everything. With CNO-EVIL, your faction knows only what its sensors actually find.

Version 1.2.0. BepInEx GUID: `com.cnoevil.nuclearoption.overhaul`.

AI Disclaimer: AI was used to create codebase used in this mod.

## Main features

### Finding things

In the base game, once a target is known, your whole faction sees exactly where it is and missiles fly straight at it. Here a radar has to get enough of an echo back first. That depends on the range, the terrain and horizon in between, and the angle it sees the target from. Hang bombs under your wings or open a bay door, and you show up from further away.

Whatever your faction does find is shared between everyone as **tracks**, and each track has a quality that builds up while sensors watch the target. At first you only know that something is flying there, then its class, then the exact type. When contact is lost, the track stays at the last known position and gets less accurate with time.

Your RWR gives you a direction, and how precise it is depends on your aircraft. **To attack a radar you have to locate it first**: fly across its bearing until you get a fix, let two aircraft cross their bearings, or have an ally spot it. You can do all of that with your own radar off, which is a good idea, because the enemy hears your radar too.

### Shooting

Weapons fly to where the track says the target is, so a bad track usually means a miss, unless the missile's own seeker picks the target up on the way in. The colour of the HUD marker tells you what you have: pale white is a rough position, amber is enough for weapons with their own seeker, red is good for everything.

Active radar missiles stay silent until about 12 km from the target. Semi-active ones need the launching side to keep a radar on the target the whole way.

### Staying alive

Stay low, put a ridge between you and the radar, or notch it: fly at 90 degrees to it with the ground behind you. Helicopters can't notch, so they need the terrain.

Your jammer works well at long range, but up close the radar burns through it, missiles can home on it, and it drains your battery. The EW-25's jamming pod is a real beam that also covers friends flying inside it.

You also get **chaff and active decoys** next to your flares. You split them in the loadout menu and release a mix with one key.

Nobody tells you about a missile for free. You get a warning if your RWR hears it, if it gets close, or if a radar on your side sees it coming.

### The AI

**The AI plays by the same rules.** It needs a good enough track before it fires a guided weapon at you, so hiding works on it too.

Air defense also fights back against anti-radiation missiles. A SAM site tries to shoot the missile down, and if it can't, it turns its radar off and waits. Mobile radars pack up and drive to a new spot.

Each faction's air defense is also placed differently **every time a mission starts**, so you can't learn the SAM sites by heart. Units that belong to a mission objective stay where they were.

### The cockpit

The main cockpit screen now has pages for the tactical map, radar, RWR, target camera and navigation, usually two at a time, up to four on some modded aircraft. If they're hard to read, you can put copies of them on the helmet display.

`B` opens a thermal window on your helmet. Keep an enemy engine, vehicle or ship in it and your faction gets a bearing to it, with no radar involved.

The HUD tells you how well the enemy sees you, shows your own frontal RCS, and warns you when you're in the notch or when your jammer is about to get you killed. How much of this you get depends on the aircraft.

## Good to know

- `F10` switches between CNO-EVIL and vanilla in flight, if you want to compare. In multiplayer only the host can do it.
- In multiplayer, the host and all players need the same version of the mod.
- Modded aircraft get the same physics from their own game data, and more than 20 of them have their own screen layouts.
- There are over 300 settings in the config, and you can turn off most of what's described here.

The [Pilot Manual](Guide/CNO-EVIL-Pilot-Manual.pdf) explains all of it in detail, with a first flight to start from.

## Check out CNO-Extensions by dunlun

[![FS-12 cockpit with CNO-Extensions during a missile warning](https://raw.githubusercontent.com/dunlun/CNO-Extensions/69b68ab5e9fd3ce209d36598289d98b955043805/assets/screenshots/fs-12-missile-warning.jpg)](https://github.com/dunlun/CNO-Extensions)

[dunlun](https://github.com/dunlun) made a really, really cool add-on for CNO-EVIL. **[CNO-Extensions](https://github.com/dunlun/CNO-Extensions)** redraws the cockpit screens of 14 aircraft: a wide tactical map with detailed terrain and runways, a new RWR page, new weapon displays, and speed and altitude next to tracked aircraft. It also cleans up the helmet display.

It's a separate mod that runs on top of CNO-EVIL, and it's still in testing. Get it from [its releases page](https://github.com/dunlun/CNO-Extensions/releases), and report problems with it there.

## Controls

| Key | Function |
|---|---|
| `F10` | Change between CNO-EVIL and vanilla at any time |
| `;` | PortalMFD: next page on the left half (with `Shift`: next range) |
| `'` | PortalMFD: next page on the right half (with `Shift`: next range) |
| `/` | PortalMFD: next page on the centre screen (with `Shift`: next range), only cockpits with a centre screen |
| `.` | PortalMFD: next page on the lower centre screen (with `Shift`: next range), only cockpits with a lower centre screen |
| `B` | Open or close the HMD thermal window (aircraft with a target camera, cockpit view) |
| `V` | Change the zoom of the HMD thermal window (levels in `HMDThermalZoomLevels`, default 1x, 5x, 10x) |
| `LeftAlt` (tap) | Countermeasure program 1: 1 flare, 1 chaff, 1 decoy |
| `C` | Countermeasure program 2: 2 flares, 2 chaff |
| `Right Shift` (tap) | Small cockpit screen: attitude page or datalink page |
| `]` | Zoom the minimap in |
| `[` | Zoom the minimap out |
| `F9` | Show or hide the telemetry panel (debug) |
| `F8` | Show or hide the datalink overlay (debug) |
| `F11` | Show or hide the radar rays (debug) |

You can change each key in the config file, in sections `01. General`, `02. Debug Overlays`, `13. Tactical Map & Minimap`, `14. Cockpit TacScreen`, `15. HMD Thermal Window` and `16. Countermeasure Programs`.

## Installation

* Requires BepInEx. Put the mod in `BepInEx\plugins\CNO-EVIL`.
* If you used Radio Wars before, delete `BepInEx\plugins\RadioWars` or the game loads both. The first start copies your old settings from `com.radiowars.nuclearoption.overhaul.cfg` to `com.cnoevil.nuclearoption.overhaul.cfg`.

## Build

Requirements: the .NET SDK 8 or later, and the game with BepInEx installed. The project targets .NET Framework 4.8 and compiles against the base class library of the game, so no .NET Framework targeting pack is needed. If the game is not in the default folder, add `-p:GameDir=<game folder>`.

```powershell
dotnet build CnoEvil.csproj -c Release
```

The build copies `CNOEVIL.dll` to `BepInEx\plugins\CNO-EVIL` in the game folder.

Unit tests of the physics (radar equation, burn-through, CEP and track quality):

```powershell
dotnet test Tests\CnoEvil.Tests.csproj
```

## Patreon

If you enjoy this modification, you can support my work here: https://www.patreon.com/croezus

All contributions ~~will go to the European Alliance Organization~~ and be reinvested in development tools to help create new modifications.

## Credits
croezus - Author
crozeus - Advisor & Designer
