using System;
using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// One-time per-level terrain map processor for PortalMFD plan views (NAV and TSD).
    /// Takes the level's MapSettings.MapImage, measures luminance percentiles so dark maps lift cleanly,
    /// maps relief into a sea-to-emerald-land ramp, and feathers the world border smoothly.
    /// Cached once per source sprite and released on scene change / plugin destroy.
    /// </summary>
    public static class PortalTerrainProcessor
    {
        private const int SampleSize = 128;
        private const int OutputSize = 512;
        private const float LowPercentile = 0.05f;
        private const float HighPercentile = 0.98f;
        private const float MinSpan = 0.08f;
        private const float LiftGamma = 0.68f;
        private const float EdgeFadeFraction = 0.04f;

        private static readonly Color SeaColor = new Color(5f / 255f, 16f / 255f, 12f / 255f, 1f);
        private static readonly Color LandColor = new Color(34f / 255f, 168f / 255f, 92f / 255f, 1f);

        private static Sprite s_source;
        private static Texture2D s_tex;
        private static Sprite s_sprite;

        public static Sprite GetOrCreate(Sprite source)
        {
            if (source == null || source.texture == null) return null;
            if (s_source == source && s_sprite != null && s_tex != null) return s_sprite;

            ClearAll();
            s_source = source;
            try
            {
                s_sprite = Build(source);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("PortalTerrainProcessor.Build", ex);
                ClearAll();
                return source;
            }
            return s_sprite != null ? s_sprite : source;
        }

        private static Sprite Build(Sprite source)
        {
            Texture srcTex = source.texture;
            RenderTexture prev = RenderTexture.active;

            // 1. Percentile luminance sampling on a compact RT
            float[] lums = new float[SampleSize * SampleSize];
            RenderTexture sampleRt = RenderTexture.GetTemporary(SampleSize, SampleSize, 0, RenderTextureFormat.ARGB32);
            Texture2D sampleTex = null;
            try
            {
                Graphics.Blit(srcTex, sampleRt);
                RenderTexture.active = sampleRt;
                sampleTex = new Texture2D(SampleSize, SampleSize, TextureFormat.RGBA32, false);
                sampleTex.ReadPixels(new Rect(0, 0, SampleSize, SampleSize), 0, 0);
                RenderTexture.active = prev;
                Color[] sPx = sampleTex.GetPixels();
                for (int i = 0; i < sPx.Length; i++) lums[i] = sPx[i].grayscale * sPx[i].a;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(sampleRt);
                if (sampleTex != null) UnityEngine.Object.Destroy(sampleTex);
            }

            Array.Sort(lums);
            int last = lums.Length - 1;
            float pLow = lums[Mathf.Clamp(Mathf.RoundToInt(last * LowPercentile), 0, last)];
            float pHigh = lums[Mathf.Clamp(Mathf.RoundToInt(last * HighPercentile), 0, last)];
            float span = Mathf.Max(pHigh - pLow, MinSpan);

            // 2. Resample to OutputSize and apply emerald relief ramp + edge feathering
            RenderTexture outRt = RenderTexture.GetTemporary(OutputSize, OutputSize, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(srcTex, outRt);
                RenderTexture.active = outRt;
                s_tex = new Texture2D(OutputSize, OutputSize, TextureFormat.RGBA32, false);
                s_tex.name = "PortalMFD_TerrainRelief";
                s_tex.wrapMode = TextureWrapMode.Clamp;
                s_tex.filterMode = FilterMode.Bilinear;
                s_tex.ReadPixels(new Rect(0, 0, OutputSize, OutputSize), 0, 0);
                RenderTexture.active = prev;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(outRt);
            }

            Color32[] px32 = s_tex.GetPixels32();
            float invN = 1f / OutputSize;
            for (int y = 0; y < OutputSize; y++)
            {
                float v = (y + 0.5f) * invN;
                float ev = Mathf.Min(v, 1f - v);
                int row = y * OutputSize;
                for (int x = 0; x < OutputSize; x++)
                {
                    float u = (x + 0.5f) * invN;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), ev);
                    Color sc = px32[row + x];
                    float lv = sc.grayscale * sc.a;
                    float t = Mathf.Pow(Mathf.Clamp01((lv - pLow) / span), LiftGamma);
                    Color oc = Color.Lerp(SeaColor, LandColor, t);
                    oc.a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / EdgeFadeFraction));
                    px32[row + x] = oc;
                }
            }
            s_tex.SetPixels32(px32);
            s_tex.Apply(false, true);

            Sprite sp = Sprite.Create(s_tex, new Rect(0, 0, OutputSize, OutputSize), new Vector2(0.5f, 0.5f));
            sp.name = "PortalMFD_TerrainRelief";
            return sp;
        }

        public static void ClearAll()
        {
            s_source = null;
            if (s_sprite != null)
            {
                UnityEngine.Object.Destroy(s_sprite);
                s_sprite = null;
            }
            if (s_tex != null)
            {
                UnityEngine.Object.Destroy(s_tex);
                s_tex = null;
            }
        }
    }
}
