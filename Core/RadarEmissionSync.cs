using System;
using System.Collections.Generic;
using Mirage;
using Mirage.Serialization;
using CnoEvil.Config;

namespace CnoEvil.Core
{
    /// <summary>
    /// Sends the mirror clients the ground and ship units whose main radar (Unit.radar) RadarEmcon holds off (NetKind.RadarEmission, reliable).
    /// Vanilla has no sync of TargetDetector.activated for these units (aircraft use the vanilla RpcToggleRadar).
    /// Every packet has the full list: at once after a change, and every SendIntervalSeconds for a late join.
    /// The client switches off the main radar of the listed units and switches on again only the radars that it switched off.
    /// </summary>
    public static class RadarEmissionSync
    {
        private const float SendIntervalSeconds = 2.0f;
        private const int MaxUnits = 200;

        private static readonly NetChannel s_channel = new NetChannel(NetKind.RadarEmission, OnRadarEmission);
        private static readonly Dictionary<Unit, Radar> s_clientSilenced = new Dictionary<Unit, Radar>();
        private static readonly HashSet<Unit> s_received = new HashSet<Unit>();
        private static readonly List<Unit> s_restore = new List<Unit>();

        public static void Update()
        {
            try
            {
                s_channel.Register();
                if (CnoEvilNet.IsMirrorClient)
                {
                    // The host mod is off: vanilla state again
                    if (!CnoEvilConfig.IsModActive && s_clientSilenced.Count > 0) RestoreClient();
                    return;
                }
                if (!CnoEvilNet.IsServerActive) return;

                bool changed = RadarEmcon.ConsumeSilencedChanged();
                if (changed) s_channel.ResetSend();
                if (!s_channel.SendDue(SendIntervalSeconds)) return;

                List<NetPeer> peers = CnoEvilNet.Peers;
                if (peers.Count == 0) return;
                for (int i = 0; i < peers.Count; i++)
                {
                    NetPeer peer = peers[i];
                    if (peer.Connection != null) SendPeer(peer);
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("RadarEmissionSync.Update", ex);
            }
        }

        private static void SendPeer(NetPeer peer)
        {
            List<Unit> units = RadarEmcon.SilencedSurfaceUnits;
            int count = 0;
            for (int i = 0; i < units.Count && count < MaxUnits; i++)
            {
                if (units[i] != null && units[i].persistentID.Id != 0u) count++;
            }
            PooledNetworkWriter w = CnoEvilNet.Begin(NetKind.RadarEmission);
            w.WriteByte((byte)count);
            int written = 0;
            for (int i = 0; i < units.Count && written < count; i++)
            {
                if (units[i] == null || units[i].persistentID.Id == 0u) continue;
                CnoEvilNet.WriteUnit(w, units[i]);
                written++;
            }
            CnoEvilNet.Send(peer.Connection, w, Channel.Reliable);
        }

        // ---------------------------------------------------------------- client

        private static void OnRadarEmission(INetworkPlayer sender, NetworkReader r)
        {
            int count = r.ReadByte();
            s_received.Clear();
            for (int i = 0; i < count; i++)
            {
                Unit u = CnoEvilNet.ReadUnit(r);
                if (u != null) s_received.Add(u);
            }
            if (!CnoEvilNet.IsMirrorClient) return;

            // Switch on the radars that the host no longer holds off, or that are no longer the main radar of the unit
            s_restore.Clear();
            foreach (KeyValuePair<Unit, Radar> kv in s_clientSilenced)
            {
                if (kv.Key == null || !s_received.Contains(kv.Key) || kv.Key.radar != kv.Value) s_restore.Add(kv.Key);
            }
            for (int i = 0; i < s_restore.Count; i++)
            {
                Restore(s_clientSilenced[s_restore[i]]);
                s_clientSilenced.Remove(s_restore[i]);
            }
            s_restore.Clear();

            foreach (Unit u in s_received)
            {
                if (s_clientSilenced.ContainsKey(u)) continue;
                Radar radar = u.radar as Radar;
                if (radar == null || !radar.activated) continue;
                radar.activated = false;
                if (radar.detectedTargets != null) radar.detectedTargets.Clear();
                s_clientSilenced[u] = radar;
            }
            s_received.Clear();
        }

        private static void Restore(Radar radar)
        {
            if (radar != null) radar.activated = true;
        }

        private static void RestoreClient()
        {
            foreach (Radar radar in s_clientSilenced.Values) Restore(radar);
            s_clientSilenced.Clear();
        }

        public static void ClearAll()
        {
            s_clientSilenced.Clear();
            s_received.Clear();
            s_restore.Clear();
            s_channel.ResetSend();
        }

        public static void Shutdown()
        {
            ClearAll();
            s_channel.Shutdown();
        }
    }
}
