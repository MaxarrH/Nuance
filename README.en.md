# Nuance

<p align="center"><img src="images/banner-en.png" alt="Nuance: GTA VI PC launcher, NVIDIA RTX and AMD Radeon" width="820"></p>

[Français](README.md) · **English**

**Nuance** is a launcher for GTA VI (Xbox Series build) on PC with [larp](https://github.com/larpcity/larp), the compatibility layer. It looks at your PC, picks **safe** settings for it, then tunes them after each session.

## Our goal: maximum quality, maximum stability, on every PC

Nuance has one aim: **to give you the best possible GTA VI experience on PC**, whatever your setup.

- **Maximum quality**: the best image your PC can hold, without wasting its power.
- **Maximum stability**: smooth, steady frames, even in the busiest areas of the game, and as few crashes as possible.
- **For every setup**: small and big cards, NVIDIA and AMD alike. Nuance finds the best balance for yours, then refines it after each session.

The project keeps moving: each version measures, fixes and improves, always with the same goal.

## Fits your PC: NVIDIA RTX and AMD Radeon

Nuance **adapts to every PC by itself**: it recognises your card, launches the right larp build and picks a **safe** setting for it. There is nothing for you to tune.

| Your card | Build launched | Image and frame generation | On screen |
|---|---|---|---|
| **NVIDIA RTX 50** | NVIDIA build | DLSS Quality + DLSS 3x frame generation | **up to 90 FPS** |
| **NVIDIA RTX 40** | NVIDIA build | DLSS + DLSS 2x frame generation | up to 60 FPS |
| **NVIDIA RTX 20 / 30** | NVIDIA build | DLSS + FSR 2x frame generation | up to 60 FPS |
| **AMD Radeon RX 6000 / 7000 / 9000** | **AMD build** (larp 4.6 AMD) | FSR + FSR 2x frame generation | up to 70 FPS (35 × 2) |

- **Measured in the game** on an **RTX 5080** and on a **Radeon RX 7900 XTX**. Other cards get an estimated setting **with a safety margin**, which Nuance corrects after your sessions.
- **Processor, memory, screen, drive**: Nuance takes them into account too (for example, it lowers the draw distance a little if the processor is the limit).
- **Cards without hardware ray tracing** (GTX, Radeon RX 5000 and older): the game does not run on them; Nuance says so clearly instead of launching for nothing.


## 90 FPS with DLSS

On **RTX 50** cards, Nuance turns on **DLSS 3x frame generation** (Multi Frame Generation) by itself:

1. the game renders a **steady 30 FPS**, with DLSS Quality;
2. for each frame, DLSS generates **2 more**;
3. result: **90 FPS on screen**, smooth, **even in the heaviest area of the game** (measured on an RTX 5080).

| Card | Frame generation | On screen |
|---|---|---|
| **RTX 50** | DLSS 3x | **90 FPS** |
| RTX 40 | DLSS 2x | 60 FPS |
| Other cards | FSR 2x | 60 FPS |

Generated frames make motion smoother. Input response stays that of the 30 rendered frames, kept as low as possible by NVIDIA Reflex, which is on.

> This repository holds the launcher's code. The full package (`Nuance.zip`: Nuance + larp) is in the [releases](https://github.com/MaxarrH/Nuance/releases/latest). It contains neither the game nor any NVIDIA file: during setup, Nuance downloads the official NVIDIA files from NVIDIA's GitHub.

## Install

1. Download `Nuance.zip` from the [releases](https://github.com/MaxarrH/Nuance/releases/latest) and extract it wherever you like (an SSD is best).
2. Run `Nuance.exe` and follow the steps: game folder (your own copy of the Xbox Series build), saves (optional), NVIDIA setting, NVIDIA files (the last two steps do not apply to AMD cards).
3. The very first session prepares the shaders: 10 to 30 minutes, only once.

Nuance speaks English and French: it follows your Windows language, and the **FR | EN** button at the top of the window switches it at any time.

NVIDIA files downloaded during setup, the same way VODKA does it:

| File | Official source |
|---|---|
| DLSS 310.9.16 (`nvngx_dlss.dll`, `nvngx_dlssd.dll` and its licence) | [github.com/NVIDIA/DLSS](https://github.com/NVIDIA/DLSS) |
| Streamline 2.14.16 (`sl.*.dll`, `nvngx_dlssg.dll` and their licences) | [github.com/NVIDIA-RTX/Streamline](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |

Each file is checked against its SHA-256 hash before it is used. For Streamline, Nuance reads only the files it needs from the official kit (about 10 MB instead of 276 MB).

## What Nuance does

- **It detects your PC**: graphics card and its memory, processor (fast and slow cores), RAM, screen (size and refresh rate), game drive (SSD or hard drive).
- **It picks a safe recommended setting** out of 8 steps, from "Très fluide" (Xbox Series S) to "Maximum" (Xbox Series X at full resolution). The recommended setting stays smooth even in the busiest places of the game; for cards that have not been measured, it keeps a safety margin.
- **It tunes itself after each session** (at least 3 minutes in the world):
  - if 30 FPS did not hold and the card was maxed out, it goes down one step;
  - if the processor was the limit, it can lower the draw distance a little (a checkbox to untick if you prefer the full distance);
  - it tunes the pipeline wait (2 to 5 ms) from the objects the game had to skip;
  - it never goes up by itself, unless you allow it.
- **It adapts frame generation**: DLSS 3x on RTX 50, DLSS 2x on RTX 40, FSR 2x otherwise (including all AMD cards). On RTX 20/30, if MFG-Unlocker is already on the PC, a checkbox lets you use DLSS frame generation (off by default, and turned off by itself after a DLSS error).
- **It takes over a larp you already used**: shaders already prepared (copied, or shared if space is short), saves and game folder. The old folder is never changed. On a Radeon, it first offers the last larp AMD 4.6 folder played, whose shaders match the AMD build.
- **It imports saves** from another larp (or from a `saves` folder): yours are first set aside in `sauvegardes-gardees`, nothing is deleted, and the source folder is not changed.
- **It can launch another larp or VODKA** as it is, with its own settings; or tune them its own way if you ask (a copy of their settings is kept).
- **It speaks English and French**: FR | EN button at the top of the window.
- **It updates itself** from this repository: it tells you, and installs nothing without a click.

## Safety

- Nuance **does not touch Windows, the BIOS or the drivers**. It only writes in its own folder (and in another larp's settings, only if you ask, with a copy kept).
- The only exception, on an NVIDIA card and only if you click Yes: larp's official setting against the `0x887A0005` crash (size of the driver's shader cache).
- For VODKA, Nuance only launches `vodka.exe`, **never `vodka-launcher.exe`** (its "PC Setup" page changes Windows).
- Updates come only from this repository (`github.com`), over HTTPS, and their **SHA-256** hash is checked before install. The previous version is kept (`Nuance.old.exe`).
- Nuance never downloads or ships any unofficial file (MFG-Unlocker, etc.): it only uses what is already on the PC.
- NVIDIA files come only from NVIDIA's official repositories on GitHub, and each one is checked against its SHA-256 hash.

To turn off the update check: create an empty `pas-de-mise-a-jour.txt` file next to `Nuance.exe`.

## Compatibility

| Card | Recommended setting |
|---|---|
| NVIDIA RTX 5080 | measured in the game |
| Other NVIDIA RTX 20/30/40/50 | estimated, with a safety margin, then corrected after sessions |
| AMD Radeon RX 7900 XTX | Nuance's AMD build; Best Balance profile setting, measured in the game |
| Other AMD Radeon RX 6000, 7000 and 9000 | Nuance's AMD build; estimated setting, with a safety margin, then corrected after sessions |
| AMD RX 5000 and older | no hardware ray tracing: the game may not run |
| Integrated graphics (Ryzen, Intel) | ignored if there is a real card; on its own, not recommended |
| Intel Arc | starts with the NVIDIA build; image defects are possible |
| GTX and older | no hardware ray tracing: the game may not run |

Windows 10 or 11, with .NET Framework 4.8 (already part of Windows). Nothing to install.

## Test setup

- RTX 5080 16 GB, Intel Core i7-14700K, 32 GB DDR5, 2560 × 1440 screen at 240 Hz, Windows 11.
- larp v1.3.0 with the LarpMH fixes, 30 FPS cap, DLSS 3x frame generation.
- In the heaviest area of the game (back-and-forth runs, 12/12): DLSS Quality holds 30 FPS; Ultra Quality moves between 27 and 29; native drops to 25. This sets the recommended setting.

For AMD cards:

- RX 7900 XTX 24 GB, AMD Ryzen 7 9700X, 32 GB RAM, 2560 × 1440 screen at 180 Hz, Windows 11, Adrenalin 26.11.2 driver.
- larp 4.6 AMD (Best Balance profile): 2560 × 1440, FSR Balanced, FSR 2x frame generation, 35 FPS cap, 7 ms pipeline wait, Anti-Lag 2.
- 12 sessions, about 3 hours in total, with the same build outside Nuance (12/12): 35 FPS median, and in 93 to 98 % of 5-second slices the slowest frame stays under 30 ms. Graphics card losses (`0x887A0006`, `0x887A0005`, `0x887A0004`) in 3 sessions out of 12.
- Launched by Nuance (12/12, short run): AMD safeguards on, FSR loaded, shaders taken over ready, 35 FPS median in the world, no error.

## Build

Double-click `build.cmd`: it uses the .NET Framework 4.8 C# compiler that comes with Windows. The scripts in `scripts\` are put inside `Nuance.exe`, which writes them back to `bin\` at startup.

## larp code

`bin\larp.exe` (in the package) is a build of [larp](https://github.com/larpcity/larp) v1.3.0 with the LarpMH fixes and the Nuance colours. Its source code: [MaxarrH/LarpMH, branch `larpmh/nuance`](https://github.com/MaxarrH/LarpMH/tree/larpmh/nuance). `bin\larp-officiel-v1.3.0.exe` is LarpCity's official exe, unchanged.

`bin\amd\larp.exe` (in the package, used only on an AMD Radeon RX 6000 or newer) is a build of larp 4.6 AMD with the Best Balance profile fixes. Its source code: [MaxarrH/Nuance, branch `larp-amd-46`](https://github.com/MaxarrH/Nuance/tree/larp-amd-46) (GPL-3). It comes with its own `fsr`, `D3D12`, `shader-replace` and `bindings.ini`. It is never used on NVIDIA.

## Licence

GPL-3.0-or-later (see `LICENSE`), like larp. The NVIDIA files downloaded during setup stay under NVIDIA's licence, shipped with them.
