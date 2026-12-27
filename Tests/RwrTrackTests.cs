using System;
using System.Collections.Generic;
using System.Linq;
using CnoEvil.Components;
using CnoEvil.Core;
using Mono.Cecil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// RWR states, missile positions and faction tracks (audit phase 6).
    /// </summary>
    public class RwrTrackTests
    {
        public RwrTrackTests()
        {
            ConfigFixture.Ensure();
        }

        // ---------------------------------------------------------------- RWR states

        /// <summary>
        /// A-058: one guidance ping, then a search radar of the same unit once per second.
        /// </summary>
        [Theory]
        [InlineData(RwrThreatState.Search)]
        [InlineData(RwrThreatState.Track)]
        public void Guidance_EndsThreeSecondsAfterItsLastPing(RwrThreatState lower)
        {
            var entry = new RwrThreatEntry();
            RwrStateLogic.RegisterPing(entry, RwrThreatState.MissileGuidance, 10.0f);
            RwrStateLogic.RegisterPing(entry, lower, 11.0f);
            RwrStateLogic.RegisterPing(entry, lower, 12.0f);
            Assert.Equal(RwrThreatState.MissileGuidance, entry.State);
            RwrStateLogic.RegisterPing(entry, lower, 13.0f);
            Assert.Equal(lower, entry.State);
            Assert.Equal(13.0f, entry.LastPingTime);
        }

        [Fact]
        public void Guidance_IsHeldAgain_ByANewGuidancePing()
        {
            var entry = new RwrThreatEntry();
            RwrStateLogic.RegisterPing(entry, RwrThreatState.MissileGuidance, 10.0f);
            RwrStateLogic.RegisterPing(entry, RwrThreatState.Search, 12.0f);
            RwrStateLogic.RegisterPing(entry, RwrThreatState.MissileGuidance, 12.5f);
            RwrStateLogic.RegisterPing(entry, RwrThreatState.Search, 15.0f);
            Assert.Equal(RwrThreatState.MissileGuidance, entry.State);
        }

        [Fact]
        public void FirstPing_AtTheStartOfTheGame_SetsItsOwnState()
        {
            var entry = new RwrThreatEntry();
            RwrStateLogic.RegisterPing(entry, RwrThreatState.Track, 0.5f);
            Assert.Equal(RwrThreatState.Track, entry.State);
            RwrStateLogic.RegisterPing(entry, RwrThreatState.Search, 0.6f);
            Assert.Equal(RwrThreatState.Search, entry.State);
        }

        /// <summary>
        /// A-059: the host already holds the state, the client shows it as received.
        /// </summary>
        [Fact]
        public void MirrorClient_TakesTheStateOfTheHost()
        {
            var entry = new RwrThreatEntry();
            RwrStateLogic.RegisterHostPing(entry, RwrThreatState.MissileGuidance, true, 10.0f);
            RwrStateLogic.RegisterHostPing(entry, RwrThreatState.Search, false, 11.0f);
            Assert.Equal(RwrThreatState.Search, entry.State);
        }

        // ---------------------------------------------------------------- positions

        /// <summary>
        /// A-060: vanilla moves the scene origin when the camera is more than 1024 m from it.
        /// </summary>
        [Theory]
        [InlineData(typeof(MissilePicture.Sighting))]
        [InlineData(typeof(MissileWarningModel.Warning))]
        public void HeldMissilePositions_AreGlobal(Type type)
        {
            Assert.Equal(typeof(GlobalPosition), type.GetField("Position").FieldType);
        }

        [Fact]
        public void Coast_MovesWithTheVelocity_AndNeverBack()
        {
            var start = new GlobalPosition(50000.0f, 1000.0f, -20000.0f);
            var velocity = new Vector3(800.0f, 0.0f, 0.0f);
            Assert.Equal(51600.0f, RwrStateLogic.Coast(start, velocity, 2.0f).x, 1);
            Assert.Equal(50000.0f, RwrStateLogic.Coast(start, velocity, -1.0f).x, 1);
        }

        // ---------------------------------------------------------------- tracks

        [Theory]
        // persistentStatic, hadContact, inContact, lastUpdate, lastDetection, now (cap 60 s)
        [InlineData(true, true, false, 0.0f, 0.0f, 9000.0f, false)]
        [InlineData(false, true, true, 100.0f, 0.0f, 1000.0f, false)]
        [InlineData(false, true, false, 100.0f, 100.0f, 159.0f, false)]
        [InlineData(false, true, false, 100.0f, 100.0f, 161.0f, true)]
        [InlineData(false, false, false, 100.0f, 0.0f, 159.0f, false)]
        [InlineData(false, false, false, 100.0f, 0.0f, 161.0f, true)]
        public void Track_IsForgotten_AfterTheMemoryTime(bool persistent, bool hadContact, bool inContact, float lastUpdate,
            float lastDetection, float now, bool expected)
        {
            Assert.Equal(expected, RwrStateLogic.IsMemoryOver(persistent, hadContact, inContact, lastUpdate, lastDetection, 60.0f, now));
        }

        /// <summary>
        /// A-061: a captured radar building stayed in the tracks of its new owner.
        /// </summary>
        [Theory]
        [InlineData(true, false, false, true)]   // hostile
        [InlineData(true, true, false, false)]   // captured by the faction of the track
        [InlineData(false, false, false, false)] // neutral
        [InlineData(false, false, true, true)]   // a missile can have no faction
        [InlineData(true, true, true, false)]
        public void Track_EndsWhenTheUnitIsNotHostile(bool hasFaction, bool same, bool missile, bool expected)
        {
            Assert.Equal(expected, RwrStateLogic.MayHoldTrack(hasFaction, same, missile));
        }

        /// <summary>
        /// Rate 0.1 1/s for 10 s in steps of 0.1 s: 1 - 1/e. Q only grows and stays below 1.
        /// </summary>
        [Fact]
        public void Quality_GrowsWithTheSensorRate()
        {
            float q = 0.0f;
            for (int i = 0; i < 100; i++)
            {
                float next = TrackUncertaintyCalculator.FilledQuality(q, 0.1f, 0.1f);
                Assert.True(next > q && next < 1.0f);
                q = next;
            }
            Assert.Equal(0.632f, q, 3);
        }

        [Fact]
        public void Quality_DoesNotFall_WithoutASensor()
        {
            var track = new TriangulationTrack { TrackingQuality = 0.4f };
            TrackUncertaintyCalculator.ApplyQualityFill(track, 0.1f, 100.0f);
            Assert.Equal(0.4f, track.TrackingQuality, 5);
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static MethodDefinition Method(ModuleDefinition module, string type, string method)
        {
            return module.Types.Single(x => x.Name == type).Methods.Single(x => x.Name == method);
        }

        private static List<string> Members(MethodDefinition m)
        {
            return m.Body.Instructions.Select(i => i.Operand as MemberReference).Where(r => r != null).Select(r => r.Name).ToList();
        }

        [Theory]
        [InlineData("PhysRWRReceiver", "RegisterRadarPing", "RegisterPing")]
        [InlineData("PhysRWRReceiver", "ApplyRemoteThreat", "RegisterHostPing")]
        [InlineData("PhysRWRReceiver", "HearsMissile", "LastGuidanceTime")]
        // A-063: a dead emitter does not flash the warning light
        [InlineData("PhysRWRReceiver", "GetHighestThreatState", "disabled")]
        [InlineData("MissilePicture", "TryGet", "Coast")]
        [InlineData("RWRTriangulationProcessor", "IsTrackForgotten", "IsMemoryOver")]
        [InlineData("RWRTriangulationProcessor", "UpdateAllTracksNow", "IsHostileTo")]
        [InlineData("RWRTriangulationProcessor", "UpdateMirrorTracks", "IsHostileTo")]
        [InlineData("RWRTriangulationProcessor", "IsHostileTo", "MayHoldTrack")]
        // A-062: the faction of the player without an aircraft
        [InlineData("RWRTriangulationProcessor", "GetPlayerFactionHQ", "GetLocalHQ")]
        public void SceneCode_UsesTheRule(string type, string method, string rule)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.Contains(rule, Members(Method(module, type, method)));
            }
        }
    }
}
