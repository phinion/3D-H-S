using System.Collections.Concurrent;
using Unity.Collections;
using UnityEngine;

namespace Attack
{
    // PhysX can invoke contact modification on worker threads. Only read cached IDs here.
    public sealed class CharacterContacts
    {
        static readonly ConcurrentDictionary<EntityId, byte> enemies = new();
        readonly EntityId player;

        public static void Register(Rigidbody body) => enemies.TryAdd(body.GetEntityId(), 0);
        public static void Unregister(Rigidbody body) => enemies.TryRemove(body.GetEntityId(), out _);

        public CharacterContacts(Rigidbody body)
        {
            player = body.GetEntityId();
            foreach (var shape in body.GetComponents<Collider>())
                if (!shape.isTrigger) shape.hasModifiableContacts = true;
            Physics.ContactModifyEvent += Modify;
            Physics.ContactModifyEventCCD += Modify;
        }

        public void Detach()
        {
            Physics.ContactModifyEvent -= Modify;
            Physics.ContactModifyEventCCD -= Modify;
        }

        void Modify(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            foreach (var pair in pairs)
            {
                if (pair.bodyEntityId == player ? !enemies.ContainsKey(pair.otherBodyEntityId) :
                    pair.otherBodyEntityId != player || !enemies.ContainsKey(pair.bodyEntityId)) continue;

                for (int i = 0; i < pair.contactCount; i++)
                {
                    var normal = pair.GetNormal(i);
                    normal.y = 0;
                    // A character directly overhead cannot act as a floor or ceiling.
                    if (normal.sqrMagnitude < 0.001f) { pair.IgnoreContact(i); continue; }
                    pair.SetNormal(i, normal.normalized);
                    pair.SetStaticFriction(i, 0);
                    pair.SetDynamicFriction(i, 0);
                }
            }
        }
    }
}
