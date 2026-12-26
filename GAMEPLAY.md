# Core gameplay and acceptance guide

Use the local development environment for playtesting. The account ID shown on the services panel is persistent. Staff and emergency commands take the current server ID. These identifiers are different.

## First playthrough

1. Start `src\dev.bat` if needed and use `connect 127.0.0.1:30120` in F8. Sign up or log in, then finish the appearance editor.
2. Use **E** near the chef at Legion Square. Cancel with **Backspace**, then try again. Hunger falls by one and thirst by two each online minute. A completed meal adds 35 and 45, capped at 100. Low values trigger a warning. **F11** cycles 3, 8 and 20 metre voice ranges.
3. Open `/phone` and select a GPS destination. **Esc** closes a service. The ATM at Legion Square supports deposits, withdrawals and transfers to account IDs. A fresh profile gets $50 cash and $250 bank, stored in cents. History shows the last six financial changes.
4. Buy water at the general store. **I** opens inventory, **1–5** use the first five slots. The bag has 12 slots and a 10 kg limit. The stash has 40 slots. Open inventory within three metres of a drop to pick it up. Each player can leave one drop for ten minutes.
5. Choose delivery at the employment desk near Legion Square. Travel to the assigned point and complete the interaction. Return to the desk to collect wages into the bank. Grades increase every ten completions up to grade three. Switching jobs resets progress. The society retains 10%. The other routes check a driver, a truck or a repair kit. These are simple point-to-point routes.
6. Use the dealer to purchase a Blista or Sultan. The current garage holds one vehicle. Retrieve at Legion garage, use `/keys` nearby, and park empty to store. Fuel decreases while the owner drives. Use the pump to refill. Missing active vehicles can be recovered at impound for $20.
7. Use `/phone` for contacts, messages, calls, answering and hanging up. Buy a private apartment at the lobby. Owners can grant and revoke keys by account ID. Guests use Visit with key. The interior door provides storage and exit.

## Two-player tests

- Validate login interruption, simultaneous login attempts and account switching using the checklist in [PLAN.md](PLAN.md). Test focus after opening chat, inventory and the phone. Confirm that position and appearance survive reconnect.
- Compare voice range with two clients, answer a phone call, hang up and confirm proximity resumes.
- Have two players attempt the same pickup. Check balances after simultaneous transfers and after disconnecting during a shop purchase. Only one pickup and one charge per order should persist.
- Restart with a car outside. Test retrieval, impound, keys, fuel, collision, vehicle plate synchronization and the absence of duplicate vehicles.
- Emergency responders need explicit ACE permissions `core.job.police` or `core.job.ems`. No player receives these by default. Use `/duty police`, `/duty ems` or `/duty off`. Call with `/911 description`, respond with `/respond serverId`. Test nearby `/treat serverId`, `/fine serverId reason` ($25), `/custody serverId reason` (two minutes), `/evidence serverId note` and `/records serverId`. A downed player can request hospital recovery with `/respawn` after 60 seconds.
- Reconnect as an apartment guest. Verify that revocation removes access to the interior and cabinet. Compare time and weather on both clients.
- Craft a tool from a repair kit at the workshop. With another player on police duty, start the store safe action and cancel it. Verify that no loot is granted. Complete a second attempt, check the dispatch and evidence, and trade the sealed payout at the workshop. A 20-minute shared cooldown should prevent a repeat.

## Operations

- Apply [database migrations](src/resources/core/Core.Server/Database/) in numerical order with an administrator. The grants target the local `enhanced_core` database and login. Adjust grant targets for another environment. Keep the game credential restricted. Use `SetDatabase.ps1` in that folder to store a local connection string. Generated configuration contains sensitive information.
- Before upgrades, make a consistent MariaDB backup using `mariadb-dump --single-transaction --hex-blob`. Store it in protected storage outside the repository. Restore to an empty isolated database and compare table counts. Rehearse the upgrade there. For rollback, stop writes and restore the last matching application and database pair.
- From the repository root, build the C# test runner with `dotnet build src/resources/core/Core.Server/Core.Server.csproj -p:AccountTests=true --no-restore -m:1` after a normal build. Run `dotnet src/.obj/Core.Server/account-tests/Core.Server.dll`. Provide the restricted QA connection on standard input and a fixture administrator connection through `CORE_TEST_ADMIN`. Both must point to the same database ending in `_qa`. Never point tests at live data. The test suite changes QA society balances and the robbery cooldown.
- Check startup logs for database, serialization and password readiness. Watch persistence failures, stale menu requests, repeated disconnects and server tick latency. The database concurrency test is not a multiplayer load test.
- Before public release, complete the two-player checklist, tune prices and rewards, test real player load and crash recovery, configure monitoring and scheduled backups, and verify external reachability. Public listing failed during the local smoke test.

## Recorded automated evidence

| Milestone | Checked locally |
| --- | --- |
| 2 | Zone boundaries, cancellation, completion once, decay bounds and meals |
| 3 | Overdraft, duplicate withdrawals, simultaneous transfers and ledger balances |
| 4 | Purchases, capacity rollback, stash, use, pickup proximity and replay |
| 5 | Ownership, insufficient funds, vehicle state transitions and recovery |
| 6 | Payout timing, replay, collecting wages, vehicle and repair prerequisites |
| 7 | Role restrictions, fines, custody deadlines and stored records |
| 8 | Message delivery, ownership, shared storage, persistent and revoked keys |
| 9 | Required police presence, crafting, evidence, cooldown and trade replay |
| 10 | Local backup restored to QA, 32 opposing transfers, clean builds, local Release startup and browser simulations |

The browser checks use mock events. Native GTA actions and connected voice require real clients. No public launch is implied by a passing build.
`/tpm` teleports an administrator to a map waypoint on foot or with the vehicle they are driving. Set a marker first, leave spectator or noclip mode, and choose dry land. The ACE permission is `core.admin.tpm`.

## HUD controls

- Health, hunger and thirst stay visible. Armor, stamina (< 100%), stress, underwater oxygen, parachute status, voice (while speaking or for 4s after **F11**) and radio appear only when active.
- Cash and bank balances appear for 5s when changed or with `/cash`. Quick slots (`1–5`) appear for 4s when pressed or when inventory slots change.
- **F11** cycles voice range. The microphone lights up when you speak. Use `/radio 1` through `/radio 99` to join a public voice channel. Hold **Caps Lock** to talk, and use `/radio 0` to leave. Calls take priority.
- **B** toggles the seatbelt. Unbuckle before exiting. Harness health falls with vehicle body damage while buckled and recovers when repaired. Bikes, boats and trains hide seatbelt and harness indicators.
- The vehicle panel appears when seated and shows km/h, fuel and engine health, plus altitude when airborne/in aircraft, nitro while active, and seatbelt/harness when supported.
- Stress rises after taking damage, shooting or driving at 150 km/h or faster, and eases over time. Stress and harness wear are session-local. Oxygen uses a ten-second underwater baseline.
