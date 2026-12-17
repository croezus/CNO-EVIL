# CNO-EVIL: Nuclear Option Enhanced Visibility, Identification, Linkage

In vanilla, everyone sees everything. With CNO-EVIL, your faction knows only what its sensors actually find.

Version 1.1.7.1. BepInEx GUID: `com.cnoevil.nuclearoption.overhaul`.

Full guide to every mechanic: [CNO-EVIL Pilot Manual (PDF)](Guide/CNO-EVIL-Pilot-Manual.pdf).

AI Disclaimer: AI was used to create codebase used in this mod.

## Key features

* **Real radar physics.** Detection follows the radar equation. It accounts for RCS, Earth curvature with 4/3 refraction over real terrain, and ground and sea clutter.
* **Electronic warfare.** Jamming pods have a real beam, and stand-off jamming follows the one-way radar equation. Burn-through is modelled, and your jam cone is shown on the map.
* **Tracks and datalink.** Everything you know comes as tracks with a quality Q, shared across the whole faction. The better the track, the more accurate the shot.
* **Missiles that follow the same rules.** Seekers use the radar model, including bistatic clutter for semi-active homing. Anti-radiation missiles home on scanning radars. Hit accuracy depends on track quality and launch distance.
* **Chaff, decoys and a real jammer budget.** Set your flares, chaff and active decoys in the loadout menu, release a package with one key, and watch your power supply while you jam.
* **AI without cheating.** Enemy AI fires by predicted dispersion, not by magic knowledge. Air defense reacts to what it actually perceives, and guided artillery needs a real track.

## Additional changes

* RWR tiers that depend on the platform. A radar beam too weak to detect you still dips the TacScreen EM scan ring.
* Visual contacts come from vanilla optics, and aircraft magnification depends on avionics tier.
* HMD thermal window shows the heat of aircraft engines, flares, ground vehicles and ships. Buildings do not show. A moving vehicle is hotter than a stopped one.
* HMD thermal window as a passive IRST: keep a hostile engine, ground vehicle or ship in the window, and it gives your faction a bearing without range, like an RWR bearing. Zoom increases the range and the accuracy, and a green bracket marks the source. Fly a turn to get a range fix.
* HUD: a detection status line (ID NO to OPT) and your own frontal RCS.
* Config: many parameters can be edited in the config.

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
