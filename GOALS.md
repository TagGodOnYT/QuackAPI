# Development goals

Status: implemented means code exists, verified means observed in-game. Do not mark untested functionality as complete.

## Verified foundation

- [x] Host session and connection tracking, identity, reconnection and kicking.
- [x] Player avatar spawn observation.
- [x] Native player damage, healing, death and health reset callbacks.
- [x] World snapshot, scene enumeration, object transforms and unowned object inspection.

## Current milestone

- [x] Fix inventory module resolution and enumerate inventory slots. (Local host slot IDs and amounts verified.)
- [ ] Verify configured container discovery, combined containers and remote inventories.
- [ ] Aggregate consecutive healing in the activity history, preserving all plugin callbacks. (Implemented; runtime test pending.)
- [ ] Add activity filtering by player and event kind. (API implemented; UI/runtime validation pending.)
- [ ] Dedicated item wrapper. (Read-only native item handler snapshot implemented; runtime test pending.)
- [ ] Dedicated animal/creature wrapper. (Read-only native creature snapshot implemented; runtime test pending.)
- [ ] World object spawn/despawn events. Distinguish observed reconciliation from native lifecycle events.
- [ ] Investigate native item spawning and verify host permissions, persistence and synchronization.
- [ ] Implement host-authorized healing and health modification after native authority behavior is confirmed.
- [x] Improve QuackTools menu background opacity and readability. (Opaque background verified.)
- [ ] Resolve item definitions, localized names, descriptions, stack limits and flags from the native catalog. (Implemented; local compile and runtime test pending.)

## Further validation

- [ ] Persistent and temporary bans: reconnect, expiry, removal and restart persistence.
- [ ] Inventory: host and consenting remote player, physical and combined containers.
- [ ] World item and creature state: compare against the native game UI.
- [ ] Session classification (singleplayer, LAN, Steam) and remote player identity.
- [ ] Item/weapon mutation, custom items, roles and plugin examples.

No client-side bypasses or moderation in other hosts' games. Build against the current local game assemblies before release.
