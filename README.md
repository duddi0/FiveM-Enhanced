# FiveM Enhanced Core

A source-only **FiveM Enhanced** roleplay framework built with **`.NET 10` (`net10.0`) C# v2** (`CitizenFX.FiveM.*` `0.0.5-alpha`), **React 19 + TypeScript + Tailwind CSS v4** NUI, and **MariaDB**.

> **License:** Free to **use** and **modify** — **not for sale or commercial resale**. See [LICENSE](LICENSE).

---

## Features

### Architecture & Tooling
- **Unified `core` resource** ([src/resources/core/](src/resources/core/)): `Core.Server`, `Core.Client`, and `Core.Shared` built cleanly with centralized MSBuild outputs (`dev/` for Debug, `build/` for Release, `src/.obj/` for intermediates).
- **C# v2 (`IScript`) + Performance Optimized Client:** Event-driven and on-demand async loops without idle per-frame `[OnTick]` polling, stack-allocated HUD state diffing to skip redundant NUI IPC, and zero-allocation proximity checks.
- **React 19 + Tailwind v4 NUI** ([src/nui/](src/nui/)): Bundled with Vite (`base: './'`) for `nui://core/nui/index.html`, CEF-safe hex palette, transparent background with `pointer-events-none` passthrough, and disabled unwanted text-selection highlighting across UI overlays.
- **Dev Hot-Reload & DPAPI Secrets:** Automated dev sync ([src/dev.bat](src/dev.bat), [src/watch.bat](src/watch.bat)) with `_dev_reloader` and Windows DPAPI-encrypted CFX license & MariaDB credentials in `.secrets/`.

### Authentication, Characters & Persistence
- **Accounts & Security:** License-bound account registration and login (`account_logins` with PBKDF2 password hashing, failed-attempt lockout, whitelist enforcement, permanent/expiring/revoked bans).
- **Characters:** Character creation, `/look` appearance editor, and automatic persistence of appearance and world coordinates.

### Contextual Player & Vehicle HUD
- **Player HUD (Contextual):**
  - Always visible: **Health**, **Hunger**, and **Thirst**.
  - Appears only when active: **Armor** (`> 0%`), **Stamina** (`< 100%`), **Stress** (`> 0%`), **Oxygen** (underwater / `< 100%`), **Voice** (while speaking or for 4s after `F11`), **Radio** (on channel `1–99` or transmitting), **Parachute** (when equipped/active), and **Money** (Cash & Bank card for 5s on balance changes or `/cash`).
  - Suppresses GTA V's default minimap health/armor bars (`SETUP_HEALTH_ARMOUR`) while keeping the radar and compass.
- **Vehicle HUD (When Seated):**
  - Always shows **Speed (`km/h`)**, **Engine Health**, and **Fuel**.
  - Appears when applicable: **Altitude (`m`)** while airborne or in aircraft, **Nitro** while nitrous/rocket boost is active, and **Seatbelt (`B`)** + **Harness Health** on belted vehicle classes (hidden on motorcycles, cycles, boats, and trains).

### Roleplay Gameplay, Chat & Moderation
- **Custom Chat & Voice:** Built-in React + C# chat (`T` to open, `L` to cycle visibility, command autocomplete, `/clearchat`), Mumble proximity ranges (`F11` for `3 m` / `8 m` / `20 m`), and public radio channels (`/radio 1–99`, hold `Caps Lock` to talk, `/radio 0` to leave).
- **Banking & Economy:** Atomic MariaDB transactions for deposits, withdrawals, transfers to account IDs, and transaction history (`gameplay_events`).
- **Inventory, Needs & Drops:** Hunger/thirst decay and canteen/consumable recovery, 12-slot / 10 kg bag, 40-slot stash, auto-hiding `1–5` quick-slots hotbar (`4s` on key press or item change), and nearby ground drops.
- **Vehicles, Jobs, Housing & Phone:** Car dealership (`blista`, `sultan`), garage retrieve/store, impound recovery, `/keys` locks, server-side fuel burn & refueling, mechanic repair; delivery/taxi/trucking/mechanic shifts (`society_funds`); apartment ownership, keys, and cabinet storage; `/phone` contacts, SMS, calls, and GPS waypoints; workshop tool crafting and police-required store safe robbery.
- **Police, EMS & Staff Tools:** `/duty`, `/911`, `/respond`, `/treat`, `/fine`, `/custody`, `/evidence`, `/records`, `/respawn`, and ACE-restricted staff moderation (`/players`, `/kick`, `/ban`, `/unban`, `/warn`, `/freeze`, `/tp`, `/tpm`, `/bring`, `/heal`, `/revive`, `/spectate`, `/noclip`, `/setrole`, `/say`).

See [GAMEPLAY.md](GAMEPLAY.md) for detailed gameplay walkthroughs, acceptance checks, and operations notes.

---

## Controls & Commands

| Input / Command | Action |
| :--- | :--- |
| `T` / `L` | Open chat / cycle chat visibility (`whenactive` / `visible` / `hidden`) |
| `E` / `Backspace` | Interact at nearby world marker / cancel timed action |
| `I` / `1`–`5` | Open inventory / use quick-slot `1–5` (shows hotbar for 4s) |
| `B` | Toggle vehicle seatbelt (cars/trucks/aircraft) |
| `F11` | Cycle voice proximity (`3 m` / `8 m` / `20 m`) |
| `/radio 1–99` / `Caps Lock` / `/radio 0` | Join public radio channel / hold to talk / leave channel |
| `/cash` | Show Cash & Bank wallet HUD for 5s |
| `/phone` | Open phone menu (contacts, messages, calls, GPS) |
| `/keys` | Lock / unlock your active owned vehicle |
| `/look` | Open character appearance editor (on foot) |
| `/ui` | Open Core control panel |
| `/respawn` | Hospital recovery (60s after going down) |

---

## Setup & Running Locally

### Prerequisites
- **Git**
- **.NET 10 SDK** (`net10.0`)
- **Node.js & npm** (for bundling `src/nui/`)
- **MariaDB** (for accounts, characters, and gameplay persistence)
- **Windows FiveM Enhanced server binaries** extracted into `Artifact/`

### 1. Clone & Add Server Artifacts
```bat
git clone https://github.com/duddi0/FiveM-Enhanced.git Enhanced
cd Enhanced
```

Extract the Windows `cfx-server` Enhanced artifact into `Enhanced\Artifact\` (gitignored):
```text
Enhanced\
├── Artifact\
│   ├── cfx-server.exe
│   ├── libnode26.dll
│   ├── coreclr_server\
│   └── system_resources\
└── src\
```

*(Optional)* Unblock downloaded binaries in PowerShell:
```powershell
Get-ChildItem -Path .\Artifact -Recurse | Unblock-File
```

### 2. Configure Database & Secrets
1. Create the `enhanced_core` schema and runtime MariaDB user, then apply migrations `001` through `007` under [src/resources/core/Core.Server/Database/](src/resources/core/Core.Server/Database/) in numerical order.
2. Store your encrypted MariaDB connection string (writes `.secrets/rp_db.enc` via Windows DPAPI `CurrentUser` scope):
   ```powershell
   powershell -File src\resources\core\Core.Server\Database\SetDatabase.ps1
   ```
3. Store your CFX license key from the [Cfx.re Portal](https://portal.cfx.re/) (writes DPAPI-encrypted `.secrets\cfx_license.enc`):
   ```bat
   src\set-cfx-key.bat
   ```

### 3. Build & Start
- **Debug build + start server (or hot-reload if running):**
  ```bat
  src\dev.bat
  ```
- **Debug build only (`dev/`):**
  ```bat
  src\build.bat dev
  ```
- **Auto-rebuild & hot-reload watcher:**
  ```bat
  src\watch.bat
  ```
- **Clean Release build (`build/` — optimized IL, no JIT warning):**
  ```bat
  src\build.bat
  ```
  Start via `build\start.bat`. Allow TCP/UDP port `30120` in Windows Firewall if remote players connect, or use `connect 127.0.0.1:30120` in F8 for local testing.

### 4. Browser NUI Preview (Without GTA V)
```bat
cd src\nui
npm install
npm run dev
```
The built-in `DebugToolbar` (`Debug UI`) lets you toggle HUD panels, vehicle preview, hotbar preview, toasts, chat events, and custom NUI payloads directly in a browser.

### 5. Automated QA Tests
The standalone `AccountTests` runner requires an isolated `_qa` MariaDB schema (never live data) and is documented in [GAMEPLAY.md](GAMEPLAY.md):
```bat
dotnet build src/resources/core/Core.Server/Core.Server.csproj -p:AccountTests=true --no-restore -m:1
dotnet src/.obj/Core.Server/account-tests/Core.Server.dll
```

---

## Repository Structure & Secrets Safety

| Path | Purpose | Tracked in Git? |
| :--- | :--- | :--- |
| `src/` | C# resources, shared code, React NUI, `server.cfg` template (`"CHANGEME"`), and build scripts | **Yes** (except `src/.obj/` and `src/nui/dist/`) |
| `Artifact/` | Downloaded `cfx-server.exe` runtime binaries | **No** (`.gitignore`) |
| `.secrets/` | Windows DPAPI-encrypted `cfx_license.enc` and `rp_db.enc` | **No** (`.gitignore`) |
| `dev/` | Generated Debug server output + injected `dev/server.cfg` | **No** (`.gitignore`) |
| `build/` | Generated Release server output + injected `build/server.cfg` | **No** (`.gitignore`) |

> **Security:** Never commit `.secrets/`, `dev/server.cfg`, or `build/server.cfg` — generated target `server.cfg` files contain your decrypted `sv_licenseKey` and base64-encoded DB connection string.

---

## License

Copyright (c) 2026 Duddi.

You may **use** and **modify** this project (including for your own FiveM server), and share free modifications with attribution, **but you may NOT sell, resell, or commercially distribute** the software or any modified version of it. See [LICENSE](LICENSE) for full terms.
