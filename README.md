# QuackAPI

An early MelonLoader API for Quack Hunters, intended for singleplayer tooling and administration of lobbies you host.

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

The native identity service is captured via its Start/Stop/Dispose lifecycle and its name-resolution callback. Debug logging shows service attachment. Persistent bans and session-type classification are not implemented yet.

## Lobby, avatar lifecycle and moderation

- `Lobby.Players`, `Lobby.Host`, `Lobby.PlayerCount`, `Lobby.RemotePlayers`, `Lobby.CanModerate`, `Lobby.IsEmptyOfRemotePlayers`: host-side queries. An empty host lobby is not necessarily singleplayer.
- `Server.HasHostAuthority`, `Server.IsGameThread`, `Server.PlayerCount`: live authority checks and tracked connection count.
- `Player.ConnectedAtUtc`, `Player.ConnectedDuration`, `Player.DisconnectedAtUtc`, `Player.HasAvatar`, `Player.Get(NetworkPlayer)`, `Player.Find(string)`: connection timing, avatar lookup and partial name search.
- `ServerEvents.PlayerSpawned` / `PlayerDespawned`: observed avatar presence changes during reconciliation (normally within one second). These can miss short-lived avatars and are not death or pre-spawn hooks. A despawned component may already be destroyed.
- `Moderation.Kick(player, reason)`: detailed result, rechecks live host authority and protects the local host. `Player.Kick(reason)` is a boolean convenience wrapper. The reason stays local; it is not a network disconnect reason.
- `Moderation.KickHistory` / `ServerEvents.KickRequested`: last 128 submitted requests for the current game process, with timestamps, resolved identity and reason. A request does not prove disconnection; observe PlayerLeft to confirm.

No persistent bans, health mutations, session classification or inventory modifications yet. API calls and event subscriptions are intended for the Unity game thread.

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
