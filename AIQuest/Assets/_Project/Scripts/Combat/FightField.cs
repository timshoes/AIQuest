using System;
using System.Collections.Generic;
using Ri.AIQuest.Room;
using UnityEngine;

namespace Ri.AIQuest.Combat
{
    /// <summary>What the fighters of one fight share: the room, the ways through it, and whose turn it is.</summary>
    public class FightField
    {
        public RoomModel Room;
        public RoomPath Path;
        public FallSpace Fall;
        /// <summary>False in small rooms: nobody comes to punch, but they still defend themselves up close.</summary>
        public bool HandToHand = true;
        public readonly List<Infiltrator> Standing = new List<Infiltrator>();
        /// <summary>Where the fallen lie (hips and chest), so the others step over them.</summary>
        public readonly List<Vector3> Fallen = new List<Vector3>();
        /// <summary>A free place to hide from where the player is now: (who asks, true = not the one they have).</summary>
        public Func<Infiltrator, bool, HidingSpot> Cover;

        float _nextAttack;

        /// <summary>Attacks take turns, so the player can always see the next one coming.</summary>
        public bool TakeTurn(float gap)
        {
            if (Time.time < _nextAttack) return false;
            _nextAttack = Time.time + gap;
            return true;
        }
    }
}
