using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using Runtime.Entities.Player;
using Runtime.Entities.Item;
using Runtime.Entities.Creatures;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QuackAPI.API.Features
{
    /// <summary>Immutable diagnostic snapshot; object IDs can be reused after despawn.</summary>
    public sealed class WorldObject
    {
        public int Id { get; }
        public string Name { get; }
        public string Scene { get; }
        public int? OwnerId { get; }
        public bool IsSceneObject { get; }
        public bool IsPlayerAvatar { get; }
        public WorldItem? Item { get; }
        public WorldCreature? Creature { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public IReadOnlyList<string> BehaviourTypes { get; }

        internal WorldObject(NetworkObject entity)
        {
            Id = entity.ObjectId;
            Name = entity.gameObject.name;
            Scene = entity.gameObject.scene.name;
            var owner = entity.Owner;
            OwnerId = owner != null && owner.IsValid ? (int?)owner.ClientId : null;
            IsSceneObject = entity.IsSceneObject;
            Position = entity.transform.position;
            Rotation = entity.transform.rotation;
            var types = new List<string>();
            bool avatar = false;
            foreach (var behaviour in entity.NetworkBehaviours)
            {
                if (behaviour == null)
                {
                    continue;
                }

                types.Add(behaviour.GetType().FullName ?? behaviour.GetType().Name);
                if (behaviour is ItemEntity item && Item == null)
                {
                    Item = WorldItem.Capture(item);
                }

                if (behaviour is NetworkCreature creature && Creature == null)
                {
                    Creature = WorldCreature.Capture(creature);
                }

                if (behaviour is NetworkPlayer)
                {
                    avatar = true;
                }
            }

            IsPlayerAvatar = avatar;
            BehaviourTypes = types.AsReadOnly();
        }
    }

    /// <summary>Read-only world queries for the local host. No global Unity object scans.</summary>
    public static class World
    {
        public static bool IsAvailable => Server.HasHostAuthority;
        public static string? ActiveScene => IsAvailable ? SceneManager.GetActiveScene().name : null;

        public static IReadOnlyList<string> LoadedScenes
        {
            get
            {
                var result = new List<string>();
                if (IsAvailable)
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var scene = SceneManager.GetSceneAt(i);
                        if (scene.isLoaded)
                        {
                            result.Add(scene.name);
                        }
                    }
                }

                return result.AsReadOnly();
            }
        }

        /// <summary>Capture only objects currently spawned on the local server. Call explicitly, not every frame.</summary>
        public static IReadOnlyList<WorldObject> Snapshot()
        {
            var result = new List<WorldObject>();
            if (!IsAvailable)
            {
                return result.AsReadOnly();
            }

            var manager = InstanceFinder.NetworkManager;
            if (manager == null || !manager.IsHostStarted)
            {
                return result.AsReadOnly();
            }

            foreach (var entity in manager.ServerManager.Objects.Spawned.Values)
            {
                if (entity != null && entity.IsSpawned && entity.IsServerInitialized)
                {
                    result.Add(new WorldObject(entity));
                }
            }

            result.Sort((left, right) => left.Id.CompareTo(right.Id));
            return result.AsReadOnly();
        }

        /// <summary>Read the object currently assigned this session-local ID, not a historical object.</summary>
        public static WorldObject? Get(int id)
        {
            if (!IsAvailable)
            {
                return null;
            }

            var manager = InstanceFinder.NetworkManager;
            if (manager == null || !manager.IsHostStarted ||
                !manager.ServerManager.Objects.Spawned.TryGetValue(id, out var entity) ||
                entity == null || !entity.IsSpawned || !entity.IsServerInitialized)
            {
                return null;
            }

            return new WorldObject(entity);
        }
    }
}
