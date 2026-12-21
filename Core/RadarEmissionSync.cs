using System;
using System.Collections.Generic;
using Mirage;
using Mirage.Serialization;
using CnoEvil.Config;

namespace CnoEvil.Core
{
    /// <summary>
    /// Sends the mirror clients the ground and ship radars that RadarEmcon holds off (NetKind.RadarEmission, reliable).
    /// Vanilla has no sync of TargetDetector.activated for these units (aircraft use the vanilla RpcToggleRadar).
    /// Every packet has the full list: at once after a change, and every SendIntervalSeconds for a late join.
    /// The client switches off the listed radars and switches on again only the radars that it switched off.
    /// </summary>
    public static class RadarEmissionSync
    {
        private const float SendIntervalSeconds = 2.0f;
        private const int MaxUnits = 200;

        private static readonly NetChannel s_channel = new NetChannel(NetKind.RadarEmission, OnRadarEmission);
        private static readonly Dictionary<Unit, List<Radar>> s_clientSilenced = new Dictionary<Unit, List<Radar>>();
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

            // Switch on the radars that the host no longer holds off
            s_restore.Clear();
            foreach (Unit u in s_clientSilenced.Keys)
            {
                if (!s_received.Contains(u)) s_restore.Add(u);
            }
            for (int i = 0; i < s_restore.Count; i++)
            {
                Unit u = s_restore[i];
                List<Radar> radars;
                if (s_clientSilenced.TryGetValue(u, out radars))
                {
                    RestoreRadarList(radars);
                    s_clientSilenced.Remove(u);
                }
            }
            s_restore.Clear();

            foreach (Unit u in s_received)
            {
                if (u == null || s_clientSilenced.ContainsKey(u)) continue;
                List<Radar> silenced = SilenceUnitRadars(u);
                if (silenced != null && silenced.Count > 0) s_clientSilenced[u] = silenced;
            }
            s_received.Clear();
        }

        private static List<Radar> SilenceUnitRadars(Unit u)
        {
            Ship ship = u as Ship;
            if (ship != null)
            {
                Radar[] all = ColdWarCompat.GetShipRadars(ship);
                if (all != null && all.Length > 0)
                {
                    List<Radar> list = null;
                    for (int i = 0; i < all.Length; i++)
                    {
                        Radar r = all[i];
                        if (r == null || !r.activated) continue;
                        r.activated = false;
                        if (r.detectedTargets != null) r.detectedTargets.Clear();
                        if (list == null) list = new List<Radar>(all.Length);
                        list.Add(r);
                    }
                    return list;
                }
            }
            Radar primary = u.radar as Radar;
            if (primary == null || !primary.activated) return null;
            primary.activated = false;
            if (primary.detectedTargets != null) primary.detectedTargets.Clear();
            return new List<Radar>(1) { primary };
        }

        private static void RestoreRadarList(List<Radar> radars)
        {
            if (radars == null) return;
            for (int i = 0; i < radars.Count; i++)
            {
                if (radars[i] != null) radars[i].activated = true;
            }
        }

        private static void RestoreClient()
        {
            foreach (List<Radar> radars in s_clientSilenced.Values)
            {
                RestoreRadarList(radars);
            }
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
