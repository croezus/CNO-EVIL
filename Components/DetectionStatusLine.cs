using System;
using System.Globalization;
using UnityEngine;
using TMPro;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Components
{
    /// <summary>
    /// More lines below the vanilla altitude readouts (Altitude HUD app):
    /// the best track that a hostile faction holds on the own aircraft ("ID NO / MEM / LOW / MED / HIGH / OPT"),
    /// below it the frontal RCS of the own aircraft ("RCS 3.2", m²), and below that, only while a decoy of the own
    /// aircraft transmits, the seconds of decoy battery left ("XMIT 12").
    /// The lines are clones of the vanilla absolute-altitude text, so font, color and theme are vanilla.
    /// Host / single player evaluate the faction tracks locally; a client shows the tier the host sends.
    /// The RCS is calculated locally on every machine. Both the detection status and RCS lines are hidden until the
    /// landing gear is retracted and locked: the vanilla gear icon occupies the same place on the HMD.
    /// Refreshes in LateUpdate, after the vanilla app refresh of the frame, and follows the vanilla font size.
    /// </summary>
    public class DetectionStatusLine : MonoBehaviour
    {
        private TMP_Text _source;
        private Aircraft _aircraft;
        private float _syncedFontSize = -1.0f;
        private Color _syncedColor;
        private TMP_Text _text;
        private TMP_Text _rcsText;
        private DetectionTier _shownTier = (DetectionTier)255;
        private DetectionTier _localTier = DetectionTier.None;
        private Aircraft _localAircraft;
        private float _nextEvaluate;

        private Aircraft _rcsAircraft;
        private float _nextRcsEvaluate;
        private float _shownRcs = -1.0f;

        private TMP_Text _xmitText;
        private int _shownXmit = -1;

        public void Initialize(TMP_Text radarAlt, TMP_Text absAlt)
        {
            if (_text != null || absAlt == null) return;
            _source = absAlt;

            if (absAlt is TextMeshProUGUI)
            {
                // 2D legacy HUD: lines below the radar altitude using RectTransform anchoredPosition
                RectTransform srcRect = absAlt.rectTransform;
                Vector2 step = Vector2.zero;
                float first = 1.0f;
                if (radarAlt != null)
                {
                    step = radarAlt.rectTransform.anchoredPosition - srcRect.anchoredPosition;
                    first = 2.0f;
                }
                if (step.sqrMagnitude < 1.0f)
                {
                    step = new Vector2(0.0f, -absAlt.fontSize * 1.2f);
                    first = 1.0f;
                }

                _text = CreateLine2D(absAlt, "CnoEvil_DetectionStatus", srcRect.anchoredPosition + first * step);
                _rcsText = CreateLine2D(absAlt, "CnoEvil_OwnRCS", srcRect.anchoredPosition + (first + 1.0f) * step);
                _xmitText = CreateLine2D(absAlt, "CnoEvil_DecoyXmit", srcRect.anchoredPosition + (first + 2.0f) * step);
            }
            else
            {
                // 3D Physical HUD: lines below the radar altitude using Transform localPosition
                Vector3 srcPos = absAlt.transform.localPosition;
                Vector3 step = Vector3.zero;
                float first = 1.0f;
                if (radarAlt != null)
                {
                    step = radarAlt.transform.localPosition - srcPos;
                    first = 2.0f;
                }
                if (step.sqrMagnitude < 1e-6f)
                {
                    float approxH = Mathf.Max(0.01f, absAlt.fontSize * 0.12f * absAlt.transform.localScale.y);
                    step = new Vector3(0.0f, -approxH, 0.0f);
                    first = 1.0f;
                }

                _text = CreateLine3D(absAlt, "CnoEvil_DetectionStatus", srcPos + first * step);
                _rcsText = CreateLine3D(absAlt, "CnoEvil_OwnRCS", srcPos + (first + 1.0f) * step);
                _xmitText = CreateLine3D(absAlt, "CnoEvil_DecoyXmit", srcPos + (first + 2.0f) * step);
            }
        }

        private static TMP_Text CreateLine2D(TMP_Text source, string name, Vector2 position)
        {
            GameObject clone = Instantiate(source.gameObject, source.transform.parent);
            clone.name = name;
            TMP_Text text = clone.GetComponent<TMP_Text>();
            if (text == null)
            {
                Destroy(clone);
                return null;
            }
            text.raycastTarget = false;
            text.text = string.Empty;
            text.enabled = false;
            text.rectTransform.anchoredPosition = position;
            return text;
        }

        private static TMP_Text CreateLine3D(TMP_Text source, string name, Vector3 localPosition)
        {
            GameObject clone = Instantiate(source.gameObject, source.transform.parent);
            clone.name = name;
            TMP_Text text = clone.GetComponent<TMP_Text>();
            if (text == null)
            {
                Destroy(clone);
                return null;
            }
            text.text = string.Empty;
            text.enabled = false;
            text.transform.localPosition = localPosition;
            return text;
        }

        public void SetAircraft(Aircraft aircraft)
        {
            _aircraft = aircraft;
        }

        private void LateUpdate()
        {
            try
            {
                SyncFontSize();
                RefreshDetection(_aircraft);
                RefreshRcs(_aircraft);
                RefreshXmit(_aircraft);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("DetectionStatusLine.LateUpdate", ex);
            }
        }

        // The vanilla RefreshSettings sets the font size and theme color of the source text (HUD or HMD)
        private void SyncFontSize()
        {
            if (_source == null) return;
            float size = _source.fontSize;
            if (size != _syncedFontSize)
            {
                _syncedFontSize = size;
                if (_text != null) _text.fontSize = size;
                if (_rcsText != null) _rcsText.fontSize = size;
                if (_xmitText != null) _xmitText.fontSize = size;
            }
            Color color = _source.color;
            if (color != _syncedColor)
            {
                _syncedColor = color;
                if (_text != null) _text.color = color;
                if (_rcsText != null) _rcsText.color = color;
                if (_xmitText != null) _xmitText.color = color;
            }
        }

        private void RefreshDetection(Aircraft aircraft)
        {
            if (_text == null) return;

            bool show = DetectionStatus.IsEnabled &&
                        aircraft != null &&
                        aircraft.gearState == LandingGear.GearState.LockedRetracted;
            DetectionTier tier = DetectionTier.None;
            if (show)
            {
                if (DetectionStatusNet.IsRemoteClient)
                {
                    // A host without the mod sends nothing: no line
                    show = DetectionStatusNet.HasServerData;
                    tier = DetectionStatusNet.ReceivedTier;
                }
                else
                {
                    float now = Time.unscaledTime;
                    if (aircraft != _localAircraft || now >= _nextEvaluate)
                    {
                        _localAircraft = aircraft;
                        _nextEvaluate = now + DetectionStatus.Interval;
                        _localTier = DetectionStatus.Evaluate(aircraft);
                    }
                    tier = _localTier;
                }
            }

            if (_text.enabled != show) _text.enabled = show;
            if (show && tier != _shownTier)
            {
                _shownTier = tier;
                _text.text = DetectionStatus.GetLabel(tier);
            }
        }

        private void RefreshRcs(Aircraft aircraft)
        {
            if (_rcsText == null) return;

            bool show = CnoEvilConfig.IsModActive &&
                        CnoEvilConfig.EnableHUDOwnRCS.Value &&
                        aircraft != null &&
                        aircraft.gearState == LandingGear.GearState.LockedRetracted;
            PhysRadarTarget target = show ? PhysRadarTarget.Get(aircraft) : null;
            if (target == null) show = false;

            if (_rcsText.enabled != show) _rcsText.enabled = show;
            if (!show) return;

            float now = Time.unscaledTime;
            if (aircraft == _rcsAircraft && now < _nextRcsEvaluate) return;
            _rcsAircraft = aircraft;
            _nextRcsEvaluate = now + DetectionStatus.Interval;

            float rcs = RoundRcs(target.GetFrontalRCS());
            if (rcs == _shownRcs) return;
            _shownRcs = rcs;
            _rcsText.text = "RCS " + rcs.ToString(GetRcsFormat(rcs), CultureInfo.InvariantCulture);
        }

        // Any active countermeasure station: the line exists only while a decoy of the own aircraft transmits
        private void RefreshXmit(Aircraft aircraft)
        {
            if (_xmitText == null) return;

            float left = (CnoEvilConfig.IsModActive && aircraft != null)
                ? ChaffCloudRegistry.DecoyTransmitTimeLeft(aircraft)
                : 0.0f;
            bool show = left > 0.0f;

            if (_xmitText.enabled != show) _xmitText.enabled = show;
            if (!show) return;

            int seconds = Mathf.CeilToInt(left);
            if (seconds == _shownXmit) return;
            _shownXmit = seconds;
            _xmitText.text = "XMIT " + seconds.ToString(CultureInfo.InvariantCulture);
        }

        // Two significant digits (one more below 0.1 m²), so the text changes only with the shown value
        private static float RoundRcs(float rcs)
        {
            string format = GetRcsFormat(rcs);
            float scale = format == "F0" ? 1.0f : format == "F1" ? 10.0f : format == "F2" ? 100.0f : 1000.0f;
            return Mathf.Round(rcs * scale) / scale;
        }

        private static string GetRcsFormat(float rcs)
        {
            if (rcs >= 10.0f) return "F0";
            if (rcs >= 1.0f) return "F1";
            if (rcs >= 0.1f) return "F2";
            return "F3";
        }

        private void OnDestroy()
        {
            if (_text != null) Destroy(_text.gameObject);
            if (_rcsText != null) Destroy(_rcsText.gameObject);
            if (_xmitText != null) Destroy(_xmitText.gameObject);
        }
    }
}
