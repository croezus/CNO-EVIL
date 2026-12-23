using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Xunit;
using CnoEvil.Components;
using CnoEvil.Core;

namespace CnoEvil.Tests
{
    public class PortalGlassCompatTests
    {
        // Physical width / height of the faces, measured from the meshes of the mods
        [Theory]
        [InlineData("EvictorLeft", 0.769f)]
        [InlineData("EvictorCenter", 1.076f)]
        [InlineData("EvictorRight", 0.873f)]
        [InlineData("EvictorLower", 1.064f)]
        [InlineData("VortexUpper", 3.110f)]
        [InlineData("VortexLowerLeft", 1.266f)]
        [InlineData("VortexLowerRight", 1.281f)]
        public void SlotHasTheAspectOfItsFace(string field, float aspect)
        {
            Rect r = (Rect)typeof(PortalGlassCompat).GetField(field).GetValue(null);
            Assert.InRange(r.width / r.height / aspect, 0.99f, 1.01f);
        }

        [Fact]
        public void UpperGlassIsTheTwoUpperPages()
        {
            Assert.Equal(PortalGlassCompat.VortexUpper.xMin, PortalGlassCompat.VortexUpperLeft.xMin);
            Assert.Equal(PortalGlassCompat.VortexUpperLeft.xMax, PortalGlassCompat.VortexUpperRight.xMin);
            Assert.Equal(PortalGlassCompat.VortexUpper.xMax, PortalGlassCompat.VortexUpperRight.xMax);
        }

        [Fact]
        public void ScaleOffsetIsAFractionOfTheCanvas()
        {
            Vector4 st = PortalGlassCompat.ScaleOffset(new Rect(256f, 128f, 512f, 256f));
            Assert.Equal(0.5f, st.x);
            Assert.Equal(0.5f, st.y);
            Assert.Equal(0.25f, st.z);
            Assert.Equal(0.25f, st.w);
        }

        [Theory]
        [InlineData(0.2f, 0.7f, 0)]
        [InlineData(0.8f, 0.7f, 0)]
        [InlineData(0.3f, 0.3f, 1)]
        [InlineData(0.7f, 0.3f, 2)]
        public void GlassPartsMapOntoTheirSlots(float u, float v, int part)
        {
            Assert.Equal(part, PortalGlassCompat.VortexPart(new Vector2(u, v)));
            Rect to = part == 0 ? PortalGlassCompat.VortexUpper
                : part == 1 ? PortalGlassCompat.VortexLowerLeft : PortalGlassCompat.VortexLowerRight;
            Rect from = new Rect(u - 0.01f, v - 0.01f, 0.02f, 0.02f);
            Vector2 low = PortalGlassCompat.MapVortexUv(from.min, from);
            Vector2 high = PortalGlassCompat.MapVortexUv(from.max, from);
            Assert.Equal(to.xMin / 1024f, low.x, 3);
            Assert.Equal(to.yMin / 512f, low.y, 3);
            Assert.Equal(to.xMax / 1024f, high.x, 3);
            Assert.Equal(to.yMax / 512f, high.y, 3);
        }

        [Fact]
        public void EveryLayoutKeepsItsSlotsInsideTheTextureAndApart()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            IDictionary layouts = (IDictionary)typeof(TacScreenPortalMFD).GetField("s_layouts", flags).GetValue(null);
            Assert.True(layouts.Contains("NX_TacScreen"));
            Assert.True(layouts.Contains("Centurion_TacScreen"));
            Assert.True(layouts.Contains(PortalGlassCompat.EvictorLayout));
            Assert.True(layouts.Contains(PortalGlassCompat.VortexLayout));
            foreach (DictionaryEntry entry in layouts)
            {
                Array split = (Array)entry.Value.GetType().GetField("Split").GetValue(entry.Value);
                List<Rect> slots = new List<Rect>();
                if (split == null) slots.Add((Rect)entry.Value.GetType().GetField("Main").GetValue(entry.Value));
                else
                {
                    foreach (object screen in split) slots.Add((Rect)screen.GetType().GetField("Uv").GetValue(screen));
                }
                for (int i = 0; i < slots.Count; i++)
                {
                    Rect a = slots[i];
                    Assert.True(a.xMin >= 0f && a.yMin >= 0f && a.xMax <= 1.0001f && a.yMax <= 1.0001f, (string)entry.Key);
                    for (int j = i + 1; j < slots.Count; j++)
                    {
                        Rect b = slots[j];
                        bool apart = a.xMax <= b.xMin + 0.0001f || b.xMax <= a.xMin + 0.0001f ||
                                     a.yMax <= b.yMin + 0.0001f || b.yMax <= a.yMin + 0.0001f;
                        Assert.True(apart, (string)entry.Key);
                    }
                }
            }
        }

        [Fact]
        public void WithoutThePluginsNothingIsPatched()
        {
            Assert.False(PortalGlassCompat.EvictorInstalled);
            Assert.False(PortalGlassCompat.VortexInstalled);
        }
    }
}
