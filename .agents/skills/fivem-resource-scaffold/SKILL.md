---
name: fivem-resource-scaffold
description: >-
  Scaffolds new FiveM Enhanced .NET 10 C# resources under src/resources/ and
  shared class libraries under src/libs/. Use when creating a new resource,
  adding Server/Client/Shared projects, wiring fxmanifest.lua, registering
  projects in src/FiveMEnhanced.sln, or enabling a resource in src/server/server.cfg.
---

# FiveM Enhanced Resource Scaffolding

This repository compiles source-only `.NET 10` (`net10.0`) FiveM Enhanced resources from `src/` into `dev/` (Debug) and `build/` (Release) using conventions in [Directory.Build.props](../../../src/Directory.Build.props) and [Directory.Build.targets](../../../src/Directory.Build.targets).

## Conventions

- **Project naming determines output side:**
  - `*.Server.csproj` -> `CfxSide=server` -> outputs to `<TargetRoot>resources/<relPath>/server/`
  - `*.Client.csproj` -> `CfxSide=client` -> outputs to `<TargetRoot>resources/<relPath>/client/`
  - `*.Shared.csproj` (or projects in `src/libs/`) -> `CfxSide=lib` -> intermediate output in `src/.obj/libs/<Configuration>/<Project>/` and copied automatically into referencing `.Server`/`.Client` folders.
- **Inherited MSBuild settings:** Do not duplicate `TargetFramework`, `ImplicitUsings`, `Nullable`, `PublishReadyToRun`, or `CopyLocalLockFileAssemblies` in new `.csproj` files — [Directory.Build.props](../../../src/Directory.Build.props) sets them globally.
- **Category folders supported:** Nested folders such as `src/resources/[gameplay]/<name>/` work automatically (`ResourceRelPath` preserves the relative path and `_dev_reloader` extracts the leaf folder name).
- **Single source of truth:** Never edit `dev/server.cfg` or `build/server.cfg`; edit [src/server/server.cfg](../../../src/server/server.cfg).

## Step-by-Step: Add a New Resource

1. **Create the resource directory and `fxmanifest.lua`** at `src/resources/<name>/fxmanifest.lua`:
   ```lua
   fx_version 'cerulean'
   game 'gta5'

   author 'FiveM Enhanced Dev'
   description '<Resource description>'
   version '1.0.0'

   server_script 'server/<Name>.Server.dll'
   client_script 'client/<Name>.Client.dll'

   files {
       'client/*.dll'
   }
   ```
   - Omit `server_script` or `client_script` if the resource is single-sided.
   - If the resource has **only** a `.Client` project (no `.Server` project), add `<CopyResourceManifest>true</CopyResourceManifest>` to `<Name>.Client.csproj` so MSBuild `SyncFiveMResourceManifest` copies `fxmanifest.lua` even on standalone `dotnet build` runs.
   - If the resource serves NUI pages, add `ui_page 'nui/index.html'` and `'nui/**/*'` inside `files { ... }` (see the `fivem-nui-react` skill for NUI build syncing).

2. **Create `.csproj` files** matching [core](../../../src/resources/core/fxmanifest.lua):
   - `src/resources/<name>/<Name>.Shared/<Name>.Shared.csproj`:
     ```xml
     <Project Sdk="Microsoft.NET.Sdk">
       <ItemGroup>
         <PackageReference Include="CitizenFX.FiveM.Shared" Version="0.0.5-alpha" />
       </ItemGroup>
     </Project>
     ```
   - `src/resources/<name>/<Name>.Server/<Name>.Server.csproj`:
     ```xml
     <Project Sdk="Microsoft.NET.Sdk">
       <ItemGroup>
         <PackageReference Include="CitizenFX.FiveM.Server" Version="0.0.5-alpha" />
       </ItemGroup>

       <ItemGroup>
         <ProjectReference Include="..\<Name>.Shared\<Name>.Shared.csproj" />
       </ItemGroup>
     </Project>
     ```
   - `src/resources/<name>/<Name>.Client/<Name>.Client.csproj`:
     ```xml
     <Project Sdk="Microsoft.NET.Sdk">
       <ItemGroup>
         <PackageReference Include="CitizenFX.FiveM.Client" Version="0.0.5-alpha" />
       </ItemGroup>

       <ItemGroup>
         <ProjectReference Include="..\<Name>.Shared\<Name>.Shared.csproj" />
       </ItemGroup>
     </Project>
     ```

3. **Add minimal `IScript` entrypoints** in `ServerMain.cs` and `ClientMain.cs` (refer to the `fivem-csharp-v2-scripting` skill for v2 `CitizenFX.FiveM.*` APIs).

4. **Register projects in [FiveMEnhanced.sln](../../../src/FiveMEnhanced.sln):**
   ```powershell
   dotnet sln src\FiveMEnhanced.sln add -s "resources\<name>" `
     src\resources\<name>\<Name>.Shared\<Name>.Shared.csproj `
     src\resources\<name>\<Name>.Server\<Name>.Server.csproj `
     src\resources\<name>\<Name>.Client\<Name>.Client.csproj
   ```

5. **Enable the resource in [src/server/server.cfg](../../../src/server/server.cfg):**
   Add `ensure <name>` under `# Custom resources (built from src/resources/)`.

## Adding a Shared Cross-Resource Library (`src/libs/`)

1. Create `src/libs/<LibName>/<LibName>.csproj` targeting `<Project Sdk="Microsoft.NET.Sdk">` (it automatically gets `CfxSide=lib`).
2. Add it to the solution under a `libs` solution folder:
   ```powershell
   dotnet sln src\FiveMEnhanced.sln add -s "libs" src\libs\<LibName>\<LibName>.csproj
   ```
3. Reference it via `<ProjectReference>` from each consumer resource's `.Shared`, `.Server`, or `.Client` `.csproj`.

## Validation

1. Run a dev build without launching the server:
   ```bat
   src\build.bat dev
   ```
   *(If running `dotnet build` directly, pass `--configfile src\nuget.config` on restore or `--no-restore` when packages are already restored.)*
2. Verify outputs exist:
   - `dev\resources\<name>\fxmanifest.lua`
   - `dev\resources\<name>\server\<Name>.Server.dll` (and `<Name>.Shared.dll`)
   - `dev\resources\<name>\client\<Name>.Client.dll` (and `<Name>.Shared.dll`)
   - `ensure <name>` present in `dev\server.cfg` (do **not** print `dev\server.cfg` contents if displaying output, as it contains the license key).
