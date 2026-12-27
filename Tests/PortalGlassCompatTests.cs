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

        // Texels: rounding of the table values plus the 2 px kept clear between touching screens
        private const float InsideTolerance = 2f;
        private const float FillTolerance = 6.5f;
        // Mirage 2000D left MFD: 0.48, drawn with a larger texture (ADR-67)
        private const float MinSlotDensity = 0.45f;

        private static object Value(object target, string field)
        {
            return target.GetType().GetField(field).GetValue(target);
        }

        private static Rect ToPx(Rect uv)
        {
            return new Rect(uv.x * 1024f, uv.y * 512f, uv.width * 1024f, uv.height * 512f);
        }

        public static IEnumerable<object[]> LayoutKeys()
        {
            IDictionary layouts = (IDictionary)typeof(TacScreenPortalMFD).GetField("s_layouts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            foreach (string key in layouts.Keys) yield return new object[] { key };
        }

        /// <summary>
        /// Audit phase 11: each slot is on one physical screen of the cockpit, with its stretch and rotation, and the
        /// slots fill that screen.
        /// </summary>
        [Theory]
        [MemberData(nameof(LayoutKeys))]
        public void SlotsFillThePhysicalScreens(string key)
        {
            IDictionary layouts = (IDictionary)typeof(TacScreenPortalMFD).GetField("s_layouts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            object layout = layouts[key];
            // Own glass: SlotHasTheAspectOfItsFace. VTOLTrainer1_tacscreen: old prefab name, not in the game 0.35.
            if (key == PortalGlassCompat.EvictorLayout || key == PortalGlassCompat.VortexLayout || key == "VTOLTrainer1_tacscreen") return;
            List<CockpitScreens.Screen> screens = CockpitScreens.All.FindAll(s => s.Prefab == key);
            Assert.NotEmpty(screens);

            Rect main = ToPx((Rect)Value(layout, "Main"));
            Array split = (Array)Value(layout, "Split");
            List<Rect> slots = new List<Rect>();
            HashSet<string> roles = new HashSet<string>();
            if (split == null) slots.Add(main);
            else
            {
                foreach (object s in split)
                {
                    Rect px = ToPx((Rect)Value(s, "Uv"));
                    slots.Add(px);
                    Assert.True(roles.Add(Value(s, "Role").ToString()), "role twice");
                    // One backdrop for all slots: a slot outside it has no backdrop
                    if (main.width > 0f) Assert.True(Inside(px, main, 0.1f), "slot outside Main");
                }
            }

            foreach (CockpitScreens.Screen screen in screens)
            {
                Rect filled = Rect.zero;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (!Inside(slots[i], screen.Px, InsideTolerance)) continue;
                    filled = filled.width <= 0f ? slots[i] : Rect.MinMaxRect(Mathf.Min(filled.xMin, slots[i].xMin), Mathf.Min(filled.yMin, slots[i].yMin),
                        Mathf.Max(filled.xMax, slots[i].xMax), Mathf.Max(filled.yMax, slots[i].yMax));
                    float density = DisplayLogic.PagePairScale(slots[i].width, slots[i].height, TacScreenPortalMFD.ContentHeight, TacScreenPortalMFD.MinContentWidth);
                    if (split != null)
                    {
                        object s = split.GetValue(i);
                        Assert.InRange((float)Value(s, "Stretch"), screen.Stretch - 0.02f, screen.Stretch + 0.02f);
                        Assert.Equal(screen.Rotation, (float)Value(s, "Rotation"));
                        bool turned = Mathf.Abs(screen.Rotation) == 90f;
                        // One page needs half of the pair width
                        density = DisplayLogic.PagePairScale((turned ? slots[i].height : slots[i].width) * screen.Stretch, turned ? slots[i].width : slots[i].height,
                            TacScreenPortalMFD.ContentHeight, TacScreenPortalMFD.MinContentWidth * 0.5f);
                    }
                    Assert.True(density >= MinSlotDensity, "density " + density);
                }
                Assert.True(filled.width > 0f, "no slot on the screen " + screen.Px);
                // MiG-21K: the gauge column on the left of the glass stays vanilla. UFO: one plane shows the whole texture.
                if (key == "tacScreen_MiG21K" && screen.Px.x > 400f) filled.xMin = screen.Px.xMin;
                if (key == "tacScreen_UFO") filled.yMin = screen.Px.yMin;
                Assert.True(Inside(screen.Px, filled, FillTolerance), "slots " + filled + " do not fill " + screen.Px);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                Assert.True(screens.Exists(s => Inside(slots[i], s.Px, InsideTolerance)), "slot " + slots[i] + " is on no screen");
            }
        }

        /// <summary>ADR-68: the dial texels move to a place in the texture that no slot covers.</summary>
        [Theory]
        [MemberData(nameof(LayoutKeys))]
        public void MovedDialIsOutsideTheSlots(string key)
        {
            IDictionary layouts = (IDictionary)typeof(TacScreenPortalMFD).GetField("s_layouts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            object layout = layouts[key];
            Rect dial = (Rect)Value(layout, "DialUv");
            if (dial.width <= 0f) return;
            dial.x += (float)Value(layout, "DialShiftU");
            Assert.True(dial.xMin >= 0f && dial.xMax <= 1f);
            Assert.False(dial.Overlaps((Rect)Value(layout, "Main")));
            foreach (object s in (Array)Value(layout, "Split")) Assert.False(dial.Overlaps((Rect)Value(s, "Uv")));
        }

        private static bool Inside(Rect inner, Rect outer, float tolerance)
        {
            return inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance &&
                   inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        }

        [Fact]
        public void WithoutThePluginsNothingIsPatched()
        {
            Assert.False(PortalGlassCompat.EvictorInstalled);
            Assert.False(PortalGlassCompat.VortexInstalled);
        }
    }
}
