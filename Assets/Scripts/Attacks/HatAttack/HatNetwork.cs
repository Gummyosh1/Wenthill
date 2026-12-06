using System;
using Unity.Netcode;
using UnityEngine;

// On the thrown hat. The host runs the hat; instead of streaming its position every
// tick (which made it hang at the player's feet before catching up), the host sends
// where it is and where it's heading whenever that changes: when it's thrown, when it
// bounces off an enemy, and when it stops. Each screen then flies its own copy.
public class HatNetwork : NetworkBehaviour
{
    public struct HatState : INetworkSerializable, IEquatable<HatState>
    {
        public Vector2 position;
        public float direction;
        public float speed;
        public bool moving;
        // Bumped every send, so two bounces in the same spot still count as a change.
        public int version;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref direction);
            serializer.SerializeValue(ref speed);
            serializer.SerializeValue(ref moving);
            serializer.SerializeValue(ref version);
        }

        public bool Equals(HatState other)
        {
            return version == other.version && position == other.position &&
                direction == other.direction && speed == other.speed && moving == other.moving;
        }
    }

    private readonly NetworkVariable<HatState> netState = new NetworkVariable<HatState>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private HatProjectile hat;

    private void Awake()
    {
        hat = GetComponent<HatProjectile>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            // Runs inside Spawn(), so the first state goes out with the hat itself.
            hat.EnsureInitialized();
            SendState();
        }
        else
        {
            netState.OnValueChanged += OnStateChanged;
            Apply(netState.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        netState.OnValueChanged -= OnStateChanged;
    }

    // Host: share the hat's current position and heading.
    public void SendState()
    {
        if (!IsSpawned || !IsServer)
        {
            return;
        }

        netState.Value = new HatState
        {
            position = hat.Position,
            direction = hat.Direction,
            speed = hat.Speed,
            moving = hat.IsMoving,
            version = netState.Value.version + 1,
        };
    }

    private void OnStateChanged(HatState previous, HatState current)
    {
        Apply(current);
    }

    private void Apply(HatState state)
    {
        if (state.version == 0)
        {
            return;
        }
        hat.ApplyNetworkState(state.position, state.direction, state.speed, state.moving);
    }
}
