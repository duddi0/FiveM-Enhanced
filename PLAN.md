# FiveM Enhanced RP — development plan

**Next milestone — two-player in-game acceptance.** A new player should be able to register, create one character, customize it, disconnect and return to the same character and location.

## Project decisions

- Run one custom resource, `core`. Organize features in folders inside its existing projects.
- Use .NET 10 and FiveM C# v2 for gameplay and server logic. Keep Lua limited to the resource manifest.
- Use the existing React, TypeScript and Tailwind NUI for all browser interfaces.
- Use MariaDB with MySqlConnector 2.6.2 and parameterized queries. Keep database access on the server.
- Bind a unique username and password to the FiveM license. Each account has one permanent character. Returning players log in and load it automatically.
- Treat the server as authoritative for permissions, ownership, prices, payouts and persistence.

## Where changes belong

| Area | Source |
| --- | --- |
| Client controls, appearance and gameplay | [Core.Client](src/resources/core/Core.Client/) |
| Authentication, administration and persistence | [Core.Server](src/resources/core/Core.Server/) |
| Shared contracts and validation | [Core.Shared](src/resources/core/Core.Shared/) |
| Schema changes and database setup | [Database](src/resources/core/Core.Server/Database/) |
| C# integration tests | [Tests](src/resources/core/Core.Server/Tests/) |
| Login and character creation UI | [NUI authentication](src/nui/src/auth/) |
| Server configuration template | [server.cfg](src/server/server.cfg) |

Add feature folders only when needed. Keep generated files in `dev/`, `build/` and `src/.obj/` out of source edits. Never commit credentials or distribute generated server configuration.

## Implementation status

| Area | Implemented | Remaining verification |
| --- | --- | --- |
| Accounts | Sign up and Login tabs, salted password hashes, lockout, bans and optional whitelist | Real FiveM login, failed attempts and retry |
| Sessions | License reservations, duplicate prevention, isolated login and timeout | Simultaneous connections and interrupted login |
| Characters | Single-character creation, appearance editor, position and heading saves | Model loading, collision, reconnect and fallback spawn |
| Administration | Roles, ACE checks, protected targets and moderation audit records | Live commands with two players and different roles |
| Interface | React NUI, chat, HUD, notifications and core panel | Focus, keyboard controls and different screen sizes |

The QA checks cover database and gameplay rules, Chrome with mock NUI events, and local server startup. They do not certify a live player journey. See [gameplay and test guide](GAMEPLAY.md) for current controls, deployment steps and remaining checks.

## Milestone 1 — live acceptance checklist

Run `src\dev.bat` from the project root. In FiveM, press F8 and enter `connect 127.0.0.1:30120`.

### Account and session

- [ ] Confirm both **Sign up** and **Login** are visible. Check that chat, commands and movement cannot bypass login.
- [ ] Register a fresh test account. Check mismatched passwords, duplicate usernames and registration on an already linked license.
- [ ] Disconnect before character creation. Log in again and finish creation without registering twice.
- [ ] Verify wrong-password handling, five-failure lockout and recovery after five minutes.
- [ ] Check duplicate joins, login timeout, disconnect cleanup, bans and whitelist enforcement.

### Character and world

- [ ] Create a character and verify that a second character cannot be created.
- [ ] Use `/look` to preview, cancel and save changes. Confirm the saved values after reconnecting.
- [ ] Move to a safe location, wait at least 30 seconds and reconnect. Check coordinates and heading. Repeat with an immediate disconnect.
- [ ] Confirm that dead, spectating, noclip and private-bucket positions do not replace a safe location.
- [ ] Verify a safe fallback when saved coordinates are missing or unusable. Check that the player regains movement and keyboard focus.

### Staff and release

- [ ] Test `/players`, `/warn`, `/kick`, `/freeze` and `/spectate` with a moderator and an ordinary player.
- [ ] Test `/tp`, `/bring`, `/heal`, `/revive`, `/noclip`, `/ban` and `/unban` with an administrator. Confirm protected targets and audit records.
- [ ] Verify console-only `setrole <serverId> user|mod|admin`. Confirm permissions after promotion, demotion and reconnect.
- [ ] Confirm automatic reload waits for an idle server. Run `src\build.bat` and check Release startup.

**Exit criteria** — Complete the checklist with two test accounts, record any failures and retest fixes. Resolve login bypasses, duplicate sessions and lost character data before releasing economic progression to public players.

## Gameplay milestones and live acceptance

Milestones 2–9 have initial implementations in `core`. The acceptance tests below still require FiveM players. Milestone 10 remains open for production sign-off.

| Milestone | Scope | Acceptance test |
| --- | --- | --- |
| 2. Interactions and status | Shared proximity prompts, zones, keybinds, progress bars, hunger, thirst, HUD and native proximity voice | Interact with an NPC, cancel an action and regain controls without duplicate prompts. |
| 3. Economy and banking | Cash and bank wallets, integer minor units, ledger, deposits, withdrawals, transfers and ATM NUI | Concurrent transfers and repeated requests preserve total funds and produce one ledger entry per operation. |
| 4. Inventory and shops | Weight, slots, metadata, hotbar, item use, drops, stashes and server-priced purchases | A purchase charges and delivers exactly once. A full inventory or disconnect cannot lose money or duplicate items. |
| 5. Vehicles | Stable vehicle IDs, ownership, dealership, garages, keys, fuel, impound and vehicle HUD | Buy, store and retrieve a vehicle. Restart during retrieval and recover without spawning a duplicate. |
| 6. Jobs and businesses | Grades, duty, paychecks, society funds and delivery work first. Add taxi, trucking and mechanic work later. | Complete a delivery, receive one valid payout and spend it at a shop. Reject replayed completions. |
| 7. Emergency services | Injury and hospital flow, EMS, police, dispatch, fines, custody, evidence and records | Two players complete an emergency call with role checks and an auditable outcome. |
| 8. Phone and world | Contacts, messages, calls, GPS, properties, storage, doors, time and weather | Property access survives a restart and revoked keys stop working. |
| 9. Criminal gameplay | Robberies, crafting, illicit trade, evidence, cooldowns and police response | Validate prerequisites and payouts on the server, including interrupted scenarios. |
| 10. Production readiness | Load tests, economy tuning, monitoring, backups, recovery and deployment | Restore a backup into a separate database and complete the player journey on a clean Release build. |

## Definition of done for each feature

- [ ] Validate permissions, ownership, input bounds and request frequency on the server.
- [ ] Add regression tests for normal use, invalid input, retries and disconnects.
- [ ] Apply database changes through numbered migrations. Test upgrades against a backup before production.
- [ ] Verify Debug and Release builds, CEF rendering, focus cleanup and startup logs.
- [ ] Record what was tested in-game and what remains unverified. Keep this checklist current.

