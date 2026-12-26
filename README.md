# FiveM Enhanced C# Server

Source-only `.NET 10` (`net10.0`) multi-resource setup for **FiveM Enhanced (`cfx-server.exe`)**.

---

## 1. Will My CFX License Key Transfer When I Clone on Another Machine?

**No.** By design, your CFX license key is **never** uploaded to Git or GitHub, and it cannot be copied between machines as-is:

1. **Git-ignored:** `.secrets/`, `*.enc`, `dev/`, and `build/` are all excluded in `.gitignore`.
2. **Machine & user locked:** `.secrets\cfx_license.enc` is encrypted with **Windows DPAPI (`CurrentUser` scope)**, which only your Windows login on the machine that created it can decrypt.

### How to Put Your CFX Key on Your Workplace Machine
Get your license key from the [Cfx.re Portal](https://portal.cfx.re/) (you can reuse your existing dev key or generate a dedicated workplace key), then run:

```bat
src\set-cfx-key.bat
```

- Enter your CFX key at the masked prompt.
- The script automatically creates `.secrets\` (if missing) and writes an encrypted `.secrets\cfx_license.enc` bound to your workplace Windows account.
- *(Alternative)* If you prefer pasting into a text file, create `.secrets\cfx_license.txt` containing just your key on one line; the next `src\build.bat dev` or `src\dev.bat` run will auto-encrypt it into `.secrets\cfx_license.enc` and delete `.secrets\cfx_license.txt`.

---

## 2. Full Setup Steps on Your Workplace Machine

### Prerequisites
- **Git**
- **.NET 10 SDK** (`net10.0` — e.g. `10.0.x`, matching `Artifact\coreclr_server\CitizenFX.Host.Server.runtimeconfig.json`)
- **Internet access** on first build (to restore `CitizenFX.FiveM.*` `0.0.5-alpha` NuGet packages via `src\nuget.config`)

### Step-by-Step Clone & Boot
1. **Clone the repository:**
   ```bat
   git clone <your-repo-url> Enhanced
   cd Enhanced
   ```

2. **Add FiveM Enhanced server artifacts (`Artifact/`):**
   Because `Artifact/` is gitignored, download the Windows `cfx-server` Enhanced artifact and extract it into `Enhanced\Artifact\` so the layout matches:
   ```text
   Enhanced\
   ├── Artifact\
   │   ├── cfx-server.exe
   │   ├── libnode26.dll
   │   ├── coreclr_server\
   │   └── system_resources\
   └── src\
   ```
   *(Optional)* If Windows marks downloaded `.exe`/`.dll` files with Mark-of-the-Web, unblock them once in PowerShell:
   ```powershell
   Get-ChildItem -Path .\Artifact -Recurse | Unblock-File
   ```

3. **Store your CFX license key locally (encrypted):**
   ```bat
   src\set-cfx-key.bat
   ```

4. **Build (auto-creates `dev/` or `build/` and injects the CFX key):**
   - **Dev build only (Debug -> `dev/`):**
     ```bat
     src\build.bat dev
     ```
   - **Dev build + start server (or hot-reload if already running):**
     ```bat
     src\dev.bat
     ```
   - **Auto-build & hot-reload on file save (no server restart or client reconnect):**
     Keep `src\dev.bat` running in one terminal, and run in a second terminal:
     ```bat
     src\watch.bat
     ```
   - **Release build (optimized IL, no JIT optimization warning -> `build/`):**
     ```bat
     src\build.bat
     ```
     Then start the Release server via `build\start.bat`.

5. **Firewall / Ports (if others connect):**
   Allow TCP and UDP port `30120` in Windows Defender Firewall (or use `127.0.0.1` for local testing).

---

## 3. Repository Structure & Git Safety

| Path | Purpose | Tracked in Git? |
| :--- | :--- | :--- |
| `src/` | All C# resources, shared libs, `server.cfg` template (`"CHANGEME"`), and scripts | **Yes** (except `src/.obj/`) |
| `Artifact/` | Downloaded `cfx-server.exe` runtime binaries | **No** (`.gitignore`) |
| `.secrets/` | DPAPI-encrypted `cfx_license.enc` | **No** (`.gitignore`) |
| `dev/` | Auto-generated Debug server output + injected `server.cfg` | **No** (`.gitignore`) |
| `build/` | Auto-generated Release server output + injected `server.cfg` | **No** (`.gitignore`) |

### Build Warnings Reference
- **`<Resource>.Server is not optimized... Compile this script in Release mode to silence this warning.`**
  Normal during `Debug` builds (`src\dev.bat` / `src\build.bat dev`). Run `src\build.bat` (Release) to compile with JIT optimizations enabled and silence the warning.
