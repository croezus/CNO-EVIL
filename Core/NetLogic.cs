using UnityEngine;
using Mirage.Serialization;
using CnoEvil.Components;

namespace CnoEvil.Core
{
    public enum HelloResult : byte
    {
        Accept = 0,
        OtherProtocol = 1,
        OtherSettings = 2
    }

    /// <summary>
    /// One RWR ping in NetKind.Feed, without the unit id.
    /// </summary>
    public struct FeedPing
    {
        public RwrThreatState State;
        public float Signal01;
        public bool IsSeeker;
        public bool GuidanceFresh; // A guidance ping arrived in the repeat window; false while the host only holds the state
        public Vector3 Direction;
        public float Age;
    }

    /// <summary>
    /// Decisions and wire formats of the network layer that need no scene and no connection (tests: NetworkTests).
    /// </summary>
    public static class NetLogic
    {
        private const byte FlagSeeker = 1;
        private const byte FlagGuidanceFresh = 2;

        // ---------------------------------------------------------------- handshake

        /// <summary>
        /// Host: the client can be a peer only with the same protocol and the same settings list (A-074).
        /// </summary>
        public static HelloResult CheckHello(ushort protocol, uint keyHash, ushort ownProtocol, uint ownKeyHash)
        {
            if (protocol != ownProtocol) return HelloResult.OtherProtocol;
            return (keyHash == ownKeyHash) ? HelloResult.Accept : HelloResult.OtherSettings;
        }

        public static void WriteHello(NetworkWriter w, ushort protocol, uint keyHash)
        {
            w.WriteUInt16(protocol);
            w.WriteUInt32(keyHash);
        }

        /// <summary>
        /// Reads the key hash only for the own protocol: the rest of the message can differ in another one.
        /// </summary>
        public static void ReadHello(NetworkReader r, ushort ownProtocol, out ushort protocol, out uint keyHash)
        {
            protocol = r.ReadUInt16();
            keyHash = (protocol == ownProtocol) ? r.ReadUInt32() : 0u;
        }

        public static void WriteHostState(NetworkWriter w, bool modActive, bool stationsUsable)
        {
            w.WriteBooleanExtension(modActive);
            w.WriteBooleanExtension(stationsUsable);
        }

        public static void ReadHostState(NetworkReader r, out bool modActive, out bool stationsUsable)
        {
            modActive = r.ReadBooleanExtension();
            stationsUsable = r.ReadBooleanExtension();
        }

        /// <summary>
        /// The countermeasure stations of the mod exist on every computer (A-075). hostStationsUsable: last value from the host.
        /// </summary>
        public static bool StationsUsable(NetRole role, bool hasClientsWithoutMod, bool hostStationsUsable)
        {
            switch (role)
            {
                case NetRole.Authority: return !hasClientsWithoutMod;
                case NetRole.Mirror: return hostStationsUsable;
                default: return false;
            }
        }

        // ---------------------------------------------------------------- RWR feed

        public static void WritePing(NetworkWriter w, FeedPing p)
        {
            byte flags = 0;
            if (p.IsSeeker) flags |= FlagSeeker;
            if (p.GuidanceFresh) flags |= FlagGuidanceFresh;
            w.WriteByte((byte)p.State);
            w.WriteByte((byte)Mathf.RoundToInt(Mathf.Clamp01(p.Signal01) * 255.0f));
            w.WriteByte(flags);
            WriteDirection(w, p.Direction);
            WriteShortAge(w, p.Age);
        }

        public static FeedPing ReadPing(NetworkReader r)
        {
            FeedPing p;
            p.State = (RwrThreatState)Mathf.Min(r.ReadByte(), (int)RwrThreatState.MissileGuidance);
            p.Signal01 = r.ReadByte() / 255.0f;
            byte flags = r.ReadByte();
            p.IsSeeker = (flags & FlagSeeker) != 0;
            p.GuidanceFresh = (flags & FlagGuidanceFresh) != 0;
            p.Direction = ReadDirection(r);
            p.Age = ReadShortAge(r);
            return p;
        }

        // World direction: yaw 0..360 deg as ushort, pitch -90..90 deg as sbyte
        public static void WriteDirection(NetworkWriter w, Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            dir.Normalize();
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            if (yaw < 0.0f) yaw += 360.0f;
            float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1.0f, 1.0f)) * Mathf.Rad2Deg;
            w.WriteUInt16((ushort)(Mathf.RoundToInt(yaw / 360.0f * 65536.0f) & 0xFFFF));
            w.WriteByte((byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(pitch * 127.0f / 90.0f), -127, 127));
        }

        private static Vector3 ReadDirection(NetworkReader r)
        {
            float yaw = r.ReadUInt16() / 65536.0f * 360.0f * Mathf.Deg2Rad;
            float pitch = (sbyte)r.ReadByte() * 90.0f / 127.0f * Mathf.Deg2Rad;
            float c = Mathf.Cos(pitch);
            return new Vector3(Mathf.Sin(yaw) * c, Mathf.Sin(pitch), Mathf.Cos(yaw) * c);
        }

        // Age in 20 ms steps (max 5.1 s)
        public static void WriteShortAge(NetworkWriter w, float age)
        {
            w.WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(age * 50.0f), 0, 255));
        }

        public static float ReadShortAge(NetworkReader r)
        {
            return r.ReadByte() * 0.02f;
        }
    }
}
