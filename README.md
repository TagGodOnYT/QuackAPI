# QuackAPI

An early MelonLoader API for Quack Hunters, intended for singleplayer tooling and administration of lobbies you host.

See [development goals](GOALS.md) for the roadmap and runtime verification status.

## Building

Requires the .NET Framework 4.8 targeting pack and a local copy of the game with MelonLoader installed. The project uses local game assembly references. Override the game location using `-p:GamePath="C:\path\to\QuackHuntersDemo"` when building, or set it in your local build configuration. Use `-p:DeployMod=false` to skip copying the built DLL to Mods.

## Logging

Normal logging reports API initialization, session transitions and named player joins/leaves. Join messages wait for a resolved name to settle for two seconds, with a five-second maximum wait; early departures still log both messages. Identity changes, local host resolution, resolved Steam IDs, raw FishNet callbacks and initialization diagnostics are debug-only. API event timing is unchanged. Errors are always logged.

To enable verbose diagnostics, set `DebugLogging = true` in the `[QuackAPI]` section of `UserData/MelonPreferences.cfg` and restart the game.

## Player identity and avatars

- `Player.List` / `Player.Get(int clientId)` / `Player.Get(ulong steamId)` / `Player.Get(string displayName)`: local server lookups; ambiguous results return null.
- `Player.IdentityReady`, `Player.SteamId`, `Player.DisplayName`: last resolved identity for the connection. Steam ID and name may be null. The identity comes from the game, not independently verified Steam authentication.
- `Player.Entity`, `Player.GameObject`, `Player.Position`, `Player.Rotation`: live read-only avatar access; null until a unique spawned player component belongs to the connection.
- `ServerEvents.PlayerIdentityChanged`: observed identity changes after the join event. The last identity remains on a disconnected wrapper for departure handlers; lookups only return current connections.

The native identity service is captured via its Start/Stop/Dispose lifecycle and its name-resolution callback. Debug logging shows service attachment. Session-type classification is not implemented yet.

## Lobby, avatar lifecycle and moderation

- `Lobby.Players`, `Lobby.Host`, `Lobby.PlayerCount`, `Lobby.RemotePlayers`, `Lobby.CanModerate`, `Lobby.IsEmptyOfRemotePlayers`: host-side queries. An empty host lobby is not necessarily singleplayer.
- `Server.HasHostAuthority`, `Server.IsGameThread`, `Server.PlayerCount`: live authority checks and tracked connection count.
- `Player.ConnectedAtUtc`, `Player.ConnectedDuration`, `Player.DisconnectedAtUtc`, `Player.HasAvatar`, `Player.Get(NetworkPlayer)`, `Player.Find(string)`: connection timing, avatar lookup and partial name search.
- `ServerEvents.PlayerSpawned` / `PlayerDespawned`: observed avatar presence changes during reconciliation (normally within one second). These can miss short-lived avatars and are not death or pre-spawn hooks. A despawned component may already be destroyed.
- `Moderation.Kick(player, reason)`: detailed result, rechecks live host authority and protects the local host. `Player.Kick(reason)` is a boolean convenience wrapper. The reason stays local; it is not a network disconnect reason.
- `Moderation.KickHistory` / `ServerEvents.KickRequested`: last 128 submitted requests for the current game process, with timestamps, resolved identity and reason. A request does not prove disconnection; observe PlayerLeft to confirm.

Health mutations, session classification and inventory modifications are not implemented yet. API calls and event subscriptions are intended for the Unity game thread.

## Health and inventory

- `Player.Health`, `MaxHealth`, `IsAlive`: nullable live values from the game's initialized entity health module.
- `PlayerEvents.HealthChanged`, `Damaged`, `Healed`, `Died`, `HealthReset`: native callbacks, subscribed after avatar/module discovery. Early callbacks before discovery can be missed; the numeric callback value is passed through without assuming a damage delta.
- `Player.Inventory.IsAvailable`, `GetContainerSize(containerId)`, `Count(containerId, itemId)`, `Contains(containerId, itemId)`: read-only queries. Container and item IDs are game-defined; null means unavailable.

## Item definitions

- `Item.IsAvailable`: whether the game's native `ItemConfigProvider` exposes its configuration list.
- `Item.Get(int id)`: capture the definition for a unique configured item ID; null if unknown, ambiguous or unavailable.
- `Item.List` / `Item.Snapshot()`: read-only catalog snapshots; duplicate IDs are omitted.
- `Item.Find(string query)`: search localized display names, asset names or exact numeric IDs.
- Definition fields: `Id`, `Name`, `AssetName`, `HasLocalizedName`, `Description`, `MaxStackSize`, `Flags` and `Category`. Category represents the native flags (e.g. equipment), not inferred gameplay classifications.

This is configuration data, not a spawned item or an inventory stack. Localization uses the game's own string getters and falls back to asset names if they return no value or throw. Description can be null. Query on demand on the Unity game thread; the catalog is not polled. No item creation or mutation. For inventory or world item snapshots, pass their ItemId to Item.Get when present.

## Local bans

Set `EnablePersistentBans = true` in the QuackAPI MelonPreferences section to opt in. Disabled by default while remote identity is being tested. `BanManager.Ban(player, reason, duration)` saves a permanent or temporary ban; `BanManager.Unban(steamId)` removes one. `BanManager.Records` lists records and `Get(steamId)` returns an active ban. Ban data is stored at UserData/QuackAPI/bans.tsv, with an atomic replacement and backup on changes. Storage errors are reported without overwriting a malformed existing list.

Enforcement checks live host authority, unique game-resolved Steam identity, and host protection. It requests a normal disconnect after identity resolution, not a pre-authentication rejection. Game-resolved Steam IDs are not independently authenticated by this API. Reasons are host-local. Expired bans are ignored; no LAN fallback.

## Plugin lifecycle

Already-loaded MelonLoader mods can implement `IQuackPlugin` and explicitly register via `PluginRegistry.Register` after `IsReady` becomes true. Unregister and shutdown invoke OnDisable. Plugins must unsubscribe their own event handlers. This is not a custom assembly loader.

## Local commands

`CommandRegistry.Register(name, description, hostOnly, handler)` adds a local command. `Execute(name, args)` returns a CommandResult; `Commands` lists registered commands and `Unregister(name)` removes a command. Built-ins: status and players. Host-only commands recheck live authority. Plugins should unregister their commands on disable. The registry is not connected to Quantum Console, chat, or remote network messages.

With DebugLogging enabled, native damaged, healed, died and health reset callbacks are printed for testing.

## World, inventory snapshots and activity

- `World.Snapshot()` captures the local host's spawned FishNet objects, with names, scene, owner client ID, transform, scene-object and player-avatar flags, and network behaviour type names. `World.Get(id)` queries the current object. These are immutable snapshots, not live object handles. IDs are session-local and reusable. No world data is returned in a client-only session.
- `World.ActiveScene` and `World.LoadedScenes` report the host's Unity scenes; these are not gameplay phase or lobby-type classification.
- `Player.Inventory.GetSlots(containerId)` returns immutable slot records with index, container ID, nullable item ID and amount. Null means the container is unavailable. Container IDs remain game-defined. No item mutations.
- `Activity.Records` contains the latest 256 activity records, oldest first. Consecutive heals for the same connection within two seconds aggregate in the history only; native `PlayerEvents.Healed` remains unchanged. `Count`, `FirstTimestampUtc`, `TimestampUtc` and `CallbackTotal` describe aggregates. `Activity.Query(kind, clientId)` filters records. `Activity.Clear()` clears the in-memory log on the game thread. No disk writes, raw network packets or live object references. Events still depend on native callback availability.

Kicking, native damage/heal/death/reset events and world snapshots have been confirmed by the maintainer. `Player.Inventory.GetContainerIds()` uses the native inventory setup and the registry lookup now uses the interface registered by the game. `WorldObject.Item` and `Creature` expose optional read-only native module snapshots. The maintainer has verified local inventory slot IDs and amounts, and the opaque QuackTools background. Configured container discovery, remote inventory, item/creature state and the new item catalog still need validation. Persistent and temporary bans still require independent testing.

## Initial API

- `Server.State`: local FishNet role (Offline, Client, Host, Server).
- `Server.IsHost` / `Server.IsServer`: cached local role.
- `Server.LocalHost`: the local host player once FishNet has identified it; null during startup or outside host sessions.
- `Player.IsHost`: live host check. An authenticated connection can join before the host role is ready.
- `Server.Players` / `Server.GetPlayer(id)`: authenticated connections, visible on the local server.
- `Player.IsConnected`: checks that the exact connection is still active.
- `Player.Kick()`: requests a normal disconnect, only on the local host, never against the host.
- `ServerEvents.SessionChanged`, `PlayerJoined`, `PlayerLeft`, `LocalHostChanged`: observed changes on the Unity game thread.

Call the API from the Unity game thread. Native FishNet callbacks request a connection snapshot on the next Unity update, with periodic reconciliation. Events are not pre-join or pre-disconnect interception. Host-only kicks fail closed until the host connection is resolved. IDs are session-local; do not use them for persistent bans. Network role does not distinguish singleplayer, LAN, or Steam lobby visibility. Player snapshots include authenticated connections, not necessarily spawned avatars.

This is an initial implementation; build and runtime testing against the game are still required. No game binaries are distributed.
