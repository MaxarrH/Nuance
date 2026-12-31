NUANCE 1.3 - GTA VI (Xbox Series) on PC with VODKA, tuned for YOUR computer
============================================================================

WHAT IT IS
  Nuance is a launcher. The game runs on VODKA (by skuza, free software, GPL-3:
  https://github.com/skuza-oss/vodka), the compatibility layer Nuance launches. Nuance picks SAFE
  settings for your PC, then adjusts them after each session.
  Nuance also launches larp builds (compatibility): a larp folder on your PC, or the built-in larp of an
  older Nuance install (bin\larp.exe), which works as before.
  This package contains neither the game, nor VODKA, nor any NVIDIA or Microsoft file.

TO PLAY
  1. Double-click Nuance.exe: the Nuance window opens.
     If Windows shows "Windows protected your PC": Nuance.exe is not signed by a company.
     Click "More info", then "Run anyway".
  2. Nuance looks for VODKA by itself (next to Nuance, on the Desktop, in Documents and Downloads) and
     takes the newest one. None found? It shows "Nuance uses VODKA":
       - "Download VODKA" opens VODKA's official page on GitHub (Nuance downloads nothing itself
         there). Unzip VODKA wherever you like.
       - "Choose my VODKA folder": pick the folder that contains vodka.exe.
  3. If the game folder is not known: "change" link at the bottom left, then pick the folder that
     contains game_scarlett_master.exe (your own copy of the game).
  4. Press PLAY. If VODKA is missing official files (see below), Nuance asks you first.
  The very first session prepares the shaders: it can take a while, ONLY ONCE. Don't close it.

VODKA'S OFFICIAL FILES
  Beside vodka.exe, VODKA needs:
    D3D12\D3D12Core.dll   Microsoft Direct3D 12 Agility SDK 1.620.2 (official package on api.nuget.org)
    dlss\, streamline\    NVIDIA cards only: DLSS 310.9.16 (github.com/NVIDIA/DLSS) and
                          Streamline 2.14.16 (github.com/NVIDIA-RTX/Streamline)
  If they are missing, Nuance shows ONE request listing the files, their sites and the total size
  (about 117 MB on NVIDIA if everything is missing, about 5 MB for D3D12 alone). If you say Yes, it
  downloads them from their publisher and checks the SHA-256 fingerprint of each one (the same as
  VODKA's). On any mismatch, nothing is kept. A file that is already there is never replaced.
  Nuance never downloads anything unofficial (no MFG-Unlocker, no dlssg_sm86, no OptiScaler).

THE NUANCE WINDOW
  Engine        : top right, what PLAY will launch. Click it to change: VODKA first ("★ advised" on the
                  newest), then the other larp folders on your PC ("larp compatibility").
  Tuned by Nuance (VODKA, by default):
                  - Nuance writes the safe value for your PC into its settings.ini (DLSS/FSR mode, textures,
                    shadows, view distance; the upscaler and the 30 fps cap only if they were not chosen
                    yet), then adjusts it after each session.
                  - At launch, it gives it its output resolution (for example 2560 x 1440 on a 1440p
                    screen), its DLSS model (L on RTX 40/50, K on RTX 20/30, none elsewhere) and the
                    console (Xbox Series X or S). These values come before those of a VODKA
                    launcher-config.json.
                  - Its frame generation and its Reflex stay its own. On RTX 40/50, never MFG-Unlocker
                    (DLSS frame generation already exists there).
                  - A copy of its original settings is kept (settings.ini.avant-nuance).
                  "Give back its settings": Nuance stops tuning it (and puts the copy back if you want).
                  This choice is kept; "Tune with Nuance" starts again.
  Not tuned     : VODKA is launched with its own settings and its launcher-config.json if it has one.
  Your PC       : what Nuance found (card, processor, memory, screen, drive).
  Quality       : 8 steps, from "Smoothest" to "Maximum". The star ★ = recommended for your PC.
                  Recommended = SAFE VALUE, with a margin for cards that were not measured.
  Last session  : after each session (at least 3 minutes in the world), Nuance tells you if it was smooth.
                  In recommended mode, if it slowed down, it goes one step down by itself.
                  It NEVER goes up by itself, unless you tick the box.
  Import saves  : copies the saves of another folder into the chosen engine; yours are first put aside
                  in "sauvegardes-gardees".
  Servers       : the tab next to "Game". The multiplayer servers of AmericasM (https://americasm.tech), a
                  separate program Nuance does not download. "Join" opens it on the server you picked; it
                  starts the game with its own settings. The list is only requested when you open the tab.
  Full report   : everything Nuance measured and decided.
  FR | EN       : the window's language.

WHAT NUANCE NEVER DOES
  It never touches the BIOS or the drivers, nor Windows, with one exception, and only if you
  click and agree: setting the page file back to "system managed" when the virtual memory is
  too small for the game. Your previous settings are kept
  (More ▾ → Page file: put back as before).
  It only launches vodka.exe, NEVER vodka-launcher.exe (its "PC Setup" page changes Windows).
  It writes into its own folder, into VODKA's settings.ini when it tunes it (copy kept), and into
  VODKA's folder only the official files you accepted.

AN OLDER NUANCE INSTALL (with bin\larp.exe)
  Put the new Nuance.exe in place of the old one (or let Nuance update itself): "Nuance (built-in)"
  stays and works as before; VODKA and the other larp folders stay in the list.

IF SOMETHING GOES WRONG
  Send to whoever gave you Nuance: the Full report (button at the bottom) and logs\play.log from VODKA's folder.

LICENCE
  Nuance: GPL-3.0-or-later (LICENSE.txt). VODKA: GPL-3, by skuza (https://github.com/skuza-oss/vodka).
  The NVIDIA and Microsoft files downloaded stay under their publisher's licence, provided with them.
