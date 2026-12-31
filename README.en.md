# Nuance

<p align="center"><img src="images/banner-en.png" alt="Nuance: GTA VI launcher on PC for VODKA" width="820"></p>

[Français](README.md) · **English**

**Nuance** is a launcher for GTA VI (Xbox Series version) on PC. Its main engine is **[VODKA](https://github.com/skuza-oss/vodka)**, the compatibility layer by **skuza** (free software, GPL-3). Nuance looks at your PC, picks **safe** settings for it, launches VODKA with them, then adjusts those settings after each session.

Nuance also launches **larp builds** (compatibility): a larp folder on your PC, or the built-in larp of an older Nuance install, which works as before.

> **Thanks to VODKA.** The game runs thanks to VODKA, by skuza ([github.com/skuza-oss/vodka](https://github.com/skuza-oss/vodka), GPL-3). Nuance does not contain VODKA and does not change it: it launches its `vodka.exe` program with settings chosen for your PC. For anything about VODKA itself, its own repository is the reference.

## Our goal: maximum quality, maximum stability, on every PC

- **Maximum quality**: the prettiest picture your PC can hold, without wasting its power.
- **Maximum stability**: a smooth, steady picture, even in the busiest places of the game.
- **For every setup**: Nuance starts from a safe setting for your card, then refines it after each session.

## Install

1. Download `Nuance.zip` from the [releases](https://github.com/MaxarrH/Nuance/releases/latest) and unzip it wherever you like.
2. Download **VODKA** from its [official page](https://github.com/skuza-oss/vodka/releases/latest) and unzip it wherever you like (next to Nuance, on the Desktop, in Documents or Downloads: Nuance finds it by itself).
3. Start `Nuance.exe`. If it can't find VODKA, it tells you and lets you choose its folder (the one that contains `vodka.exe`).
4. Choose the game folder if Nuance doesn't know it (your own copy of the Xbox Series version), then press **PLAY**.
5. The very first session prepares the shaders: it takes longer, only once.

Nuance speaks French and English: it follows Windows' language, and the **FR | EN** button at the top of the window changes it at any time.

## Official files, checked

Nuance's package contains **neither the game, nor VODKA, nor any NVIDIA or Microsoft file**. Beside `vodka.exe`, VODKA needs official files. If they are missing, Nuance shows **one single request** listing the files, their sites and the total size; if you accept, it downloads them from their publisher:

| Files | For | Official source |
|---|---|---|
| Direct3D 12 Agility SDK 1.620.2 (`D3D12\D3D12Core.dll` and its licences) | every card | `Microsoft.Direct3D.D3D12` package on [api.nuget.org](https://www.nuget.org/packages/Microsoft.Direct3D.D3D12/1.620.2) |
| DLSS 310.9.16 (`nvngx_dlss.dll`, `nvngx_dlssd.dll` and its licence) | NVIDIA | [github.com/NVIDIA/DLSS](https://github.com/NVIDIA/DLSS) |
| Streamline 2.14.16 (`sl.*.dll`, `nvngx_dlssg.dll` and their licences) | NVIDIA | [github.com/NVIDIA-RTX/Streamline](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |

- Every file is checked by its **SHA-256 fingerprint** (the same as VODKA's). On any mismatch, **nothing is kept**.
- A file that is already there is never replaced.
- Nuance **never downloads anything unofficial** (no MFG-Unlocker, no dlssg_sm86, no OptiScaler).

## What Nuance does

- **It finds VODKA** on your PC and takes the newest one; you can pick another one, or a larp, at the top right ("Engine").
- **It detects your PC**: graphics card and its memory, processor, RAM, screen, game drive.
- **It picks a safe recommended setting** among 8 steps, from "Smoothest" (Xbox Series S) to "Maximum" (Xbox Series X at full resolution), with a safety margin for cards that were not measured.
- **It tunes VODKA for you** (by default, reversible):
  - in its `settings.ini`: DLSS/FSR mode, textures, shadows, view distance (the upscaler and the 30 fps cap only if they were not chosen yet);
  - at launch: the output resolution, the DLSS model (L on RTX 40/50, K on RTX 20/30) and the console (Series X or S);
  - frame generation and Reflex stay VODKA's own; on RTX 40/50, never MFG-Unlocker;
  - a copy of its original settings is kept, and "Give back its settings" puts it back.
- **It adjusts after each session** (at least 3 minutes in the world): it goes one step down if 30 fps did not hold and the card was maxed out (with VODKA, which does not report the card's load: once only, to try), may lower the view distance a bit if the processor is the limit, and never goes up by itself unless you allow it.
- **It checks your PC** (read only) and says so in an amber box when something is wrong:
  - **virtual memory** too small for the game (about 26 GB, 18 on Series S, plus the card's memory): a click offers to fix it, after you agree (see Safety);
  - **Resizable BAR** off (NVIDIA cards): the game's streaming budget goes one notch lower; turning it on is done in the BIOS, by you;
  - **NVIDIA driver shader cache** too big for your RAM: a click offers to set it aside (renamed to `.old`).
- **It cleans up leftovers** (**More ▾ → Clean up leftovers…**): the NVIDIA driver caches your engine no longer uses (leftovers of old builds), with the list and the size; nothing is deleted without your "Yes".
- **It imports saves** from another folder: yours are put aside first, nothing is deleted.
- **It shows the multiplayer servers** (**Servers** tab) of [AmericasM](https://americasm.tech), a separate program, with their players and a search. "Join" opens AmericasM, if it is installed, on the server you picked; Nuance does not download it and contains none of it. The list is requested from americasm.tech only when you open the tab.
- **It updates itself** from this repository: it tells you, and installs nothing without a click.

## Safety

- Nuance **never touches the BIOS or the drivers**. In Windows, one thing only, and **only if you click and agree**: setting the page file back to "system managed" when the virtual memory is too small for the game (Windows asks for permission, your previous settings are kept and **More ▾ → Page file: put back as before** restores them).
- It only launches `vodka.exe`, **never `vodka-launcher.exe`** (its "PC Setup" page changes Windows).
- It writes into its own folder, into VODKA's `settings.ini` when it tunes it (copy kept), and into VODKA's folder only the official files you accepted. In the NVIDIA driver cache, it sets aside or deletes nothing without your agreement.
- Nuance's updates come only from this repository (`github.com`), over HTTPS, with a checked **SHA-256** fingerprint. The previous version is kept (`Nuance.old.exe`).

To turn off the update check: create an empty `pas-de-mise-a-jour.txt` file next to `Nuance.exe`.

## Compatibility

| Card | Setting recommended by Nuance |
|---|---|
| NVIDIA RTX 5080 | setting measured in the game |
| Other NVIDIA RTX 20/30/40/50 | estimated, with a safety margin, then corrected after sessions |
| AMD Radeon RX 6000, 7000, 9000 | estimated, with a safety margin; VODKA on Radeon was not measured by us |
| GTX, AMD RX 5000 and older | no hardware ray tracing: the game may not run |

Windows 10 or 11, with .NET Framework 4.8 (already part of Windows). Nothing to install for Nuance itself.

## Test setup

- RTX 5080 16 GB, Intel Core i7-14700K, 32 GB DDR5, 2560 × 1440 screen at 240 Hz, Windows 11.
- VODKA 0.7.0 (Dec 13): 2560 × 1440, DLSS Quality, DLSS frame generation, Reflex, 30 fps cap, medium shadows. In that session, the picture was steadier than with our larp build at the same settings (smaller frame-to-frame variation, no hitch recorded).
- The recommended setting for the RTX 5080 comes from measurements in the busiest area of the game (Dec 12): DLSS Quality holds 30 fps.
- Other cards, and VODKA on Radeon, were not measured by us.

## Older install (with the built-in larp)

A Nuance install that still contains `bin\larp.exe` (or `bin\amd\larp.exe`) keeps "Nuance (built-in)": it works exactly as before, and VODKA is offered next to it.

## Build

Double-click `build.cmd`: it uses the C# compiler of .NET Framework 4.8 included in Windows. The scripts in `scripts\` are put inside `Nuance.exe`, which writes them back into `bin\` at start.

## Licence

Nuance: GPL-3.0-or-later (see `LICENSE`). VODKA: GPL-3, by skuza ([github.com/skuza-oss/vodka](https://github.com/skuza-oss/vodka)). The NVIDIA and Microsoft files downloaded stay under their publisher's licence, provided with them.
