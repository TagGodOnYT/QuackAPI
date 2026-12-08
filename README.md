# QuackAPI

An early MelonLoader API for Quack Hunters, intended for singleplayer tooling and administration of lobbies you host.

## Building

Requires the .NET Framework 4.7.2 targeting pack and a local copy of the game with MelonLoader installed. The project uses local game assembly references. Override the game location using `-p:GamePath="C:\path\to\QuackHuntersDemo"` when building, or set it in your local build configuration. Use `-p:DeployMod=false` to skip copying the built DLL to Mods.

## Initial API

- `Server.State`: local FishNet role (Offline, Client, Host, Server).
- `Server.IsHost` / `Server.IsServer`: cached local role.
- `Server.Players` / `Server.GetPlayer(id)`: authenticated connections, visible on the local server.
- `Player.IsConnected`: checks that the exact connection is still active.
- `Player.Kick()`: requests a normal disconnect, only on the local host, never against the host.
- `ServerEvents.SessionChanged`, `PlayerJoined`, `PlayerLeft`: observed changes on the Unity game thread.

Call the API from the Unity game thread. Events are based on observed connection snapshots, not pre-join or pre-disconnect interception. IDs are session-local; do not use them for persistent bans. Network role does not distinguish singleplayer, LAN, or Steam lobby visibility. Player snapshots include authenticated connections, not necessarily spawned avatars.

This is an initial implementation; build and runtime testing against the game are still required. No game binaries are distributed.
