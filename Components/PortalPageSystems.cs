using UnityEngine;
using TMPro;
using CnoEvil.Core;

namespace CnoEvil.Components
{
    /// <summary>
    /// EOTS: the vanilla target camera and landing camera screens moved into the page (vanilla turns them on and off
    /// and its target info stays). CAM OFF while both are off.
    /// </summary>
    public class PortalPageEots : PortalPage
    {
        private TextMeshProUGUI _off;
        private TextMeshProUGUI _caption;

        protected override bool HostsVanilla { get { return true; } }

        protected override void Build()
        {
            Background(PortalMFDGraphics.Background);
            Vector2 center = new Vector2(0f, -10f);
            if (Host.TargetCamDisplay != null) Host.MoveVanilla(Host.TargetCamDisplay.transform as RectTransform, Root, center, CamBox());
            if (Host.LandingCamDisplay != null) Host.MoveVanilla(Host.LandingCamDisplay.transform as RectTransform, Root, center, CamBox());
            PortalChip offChip = PortalMFDGraphics.Chip("CamOff", Root, Mid, Vector2.zero, new Vector2(96f, 22f),
                "CAM OFF", 11.5f, PortalMFDGraphics.ChipAmberBg, PortalMFDGraphics.Amber, PortalMFDGraphics.Amber, Font);
            _off = offChip.Label;
            _caption = Label(Root, new Vector2(0f, H * 0.5f - 13f), new Vector2(100f, 12f), "EO TARGETING", 9f, PortalMFDGraphics.DimText, TextAlignmentOptions.Center);
        }

        private Vector2 CamBox()
        {
            return new Vector2(W - 6f, H - 34f);
        }

        /// <summary>
        /// The vanilla camera screens can be in one page only: the page takes the size of the new slot itself and
        /// fits the camera screens again (ADR-65, ADR-68).
        /// </summary>
        public override bool ResizeInPlace(float width, float height)
        {
            Width = width;
            Height = height;
            Root.sizeDelta = new Vector2(W, H);
            if (_caption != null) _caption.rectTransform.anchoredPosition = new Vector2(0f, H * 0.5f - 13f);
            Host.RefitVanilla(Root, CamBox());
            return true;
        }

        public override void Tick(float now)
        {
            bool on = (Host.TargetCamDisplay != null && Host.TargetCamDisplay.activeSelf) ||
                      (Host.LandingCamDisplay != null && Host.LandingCamDisplay.activeSelf);
            Show(_off.transform.parent, !on);
        }
    }
}
