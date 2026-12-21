using System;

namespace Ri.AIQuest.Room
{
    /// <summary>
    /// The only way gameplay learns about the room. Platform adapters (PICO, Meta, Sim) implement it;
    /// nothing outside Scripts/Platform calls a vendor SDK.
    /// </summary>
    public interface IRoomProvider
    {
        string Name { get; }
        bool IsSimulated { get; }
        /// <summary>One line for logs and the debug panel.</summary>
        string Status { get; }
        /// <summary>Null until the first room data has arrived.</summary>
        RoomModel Room { get; }
        /// <summary>Raised on the main thread whenever the entity list changes.</summary>
        event Action<RoomModel> RoomChanged;
        /// <summary>Raised on the main thread for each added, updated or removed piece of room mesh.</summary>
        event Action<RoomMeshBlock> MeshBlockChanged;
        void Begin();
    }
}
