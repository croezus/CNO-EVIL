using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Components
{
    /// <summary>
    /// RADAR page: B-scope (azimuth across, range up) like the reference radar page. Contacts are what the ownship
    /// sensors hold: radar (and optical) detections at their live position, allied datalink reports dead-reckoned
    /// from the last report. Hostile symbol: orange triangle with a stem along the target track; friendly: blue ring.
    /// Numbers next to a symbol: altitude in thousands (ft for 'Aviation', km for 'Metric'). The selected target gets
    /// a lock line and the lock box (bearing, range, altitude, closure). Like the reference page, the scan line becomes
    /// a solid line on the azimuth of the selected target, and jamming of the ownship (Unit.onJam) puts short strobes
    /// at random ranges on the measured jammer azimuth (RWR bearing error), 4 tries per tick weighted by the jam amount, each shown for 1 s.
    /// </summary>
    public class PortalPageRadar : PortalPage
    {
        private const int MaxStrobes = 32;
        private const int StrobeTries = 4;
        private const float StrobeLife = 1f;
        private const float JamHold = 0.5f;
        private static readonly Color ScanColor = new Color(26f / 255f, 255f / 255f, 90f / 255f, 0.55f);
        private static readonly Color ScanGlowColor = new Color(26f / 255f, 255f / 255f, 90f / 255f, 0.11f);
        private static readonly Color HardLockColor = new Color(26f / 255f, 255f / 255f, 90f / 255f, 0.95f);
        private static readonly Color StrobeColor = new Color(1f, 0.72f, 0.18f, 0.9f);
        private static readonly Color LimitColor = new Color(36f / 255f, 232f / 255f, 184f / 255f, 0.85f);
        private static readonly Color OutsideScanColor = new Color(4f / 255f, 8f / 255f, 6f / 255f, 0.58f);

        private float ScopeW = 250f;
        private float ScopeH = 230f;
        private const float HalfAzimuth = 60f;
        private const int MaxContacts = 40;
        private const float Persistence = 3.5f;
        private const float DlzHeight = 136f;

        private static readonly float[] s_ranges = { 10f, 20f, 40f, 80f };
        private static readonly Color GridColor = new Color(22f / 255f, 70f / 255f, 40f / 255f, 0.75f);

        private class Contact
        {
            public Unit Unit;
            public float LastSeen;
            public float LastOwnSensor = -1000f;
            public GlobalPosition SensorPos;
            public Vector3 SensorVel;
            public DatalinkThreatEntry Report;
        }

        private class Symbol
        {
            public RectTransform Root;
            public Image Icon;
            public TextMeshProUGUI Alt;
        }

        private RectTransform _scope;
        private RectTransform _scan;
        private Image _scanGlow;
        private Image _lockLine;
        private GameObject _lockBox;
        private TextMeshProUGUI _lockValues;
        private TextMeshProUGUI _lockName;
        private PortalChip _aspectChip;
        private PortalChip _modeChip;
        private RectTransform _dlzRoot;
        private RectTransform _dlzRmaxBar;
        private RectTransform _dlzRneBar;
        private RectTransform _dlzRmaxTick;
        private RectTransform _dlzRneTick;
        private RectTransform _dlzRminTick;
        private RectTransform _dlzCaret;
        private Image _dlzCaretImg;
        private PortalChip _dlzCue;
        private TextMeshProUGUI _far;
        private TextMeshProUGUI _half;
        private TextMeshProUGUI _status;
        private float _rangeKm = 40f;
        private bool _rangeInitialized;
        private bool _scanning;
        private bool _scanLocked;
        private float _scanLockX;
        private readonly Dictionary<Unit, Contact> _contacts = new Dictionary<Unit, Contact>();
        private readonly List<Unit> _stale = new List<Unit>();
        private readonly List<Symbol> _symbols = new List<Symbol>();
        private TargetDetector _optical;
        private Image _scanImage;
        private readonly JamTracker _jams = new JamTracker("PortalPageRadar.OnJam", false);
        private readonly Image[] _strobes = new Image[MaxStrobes];
        private readonly float[] _strobeUntil = new float[MaxStrobes];
        private int _nextStrobe;
        private Image _dimLeft;
        private Image _dimRight;
        private Image _limitLeft;
        private Image _limitRight;
        // Scan sector of the own radar in scope units (x), clamped to the scope
        private float _sectorLeft = -1f;
        private float _sectorRight = 1f;

        protected override void Build()
        {
            Background(PortalMFDGraphics.Background);
            ScopeW = W - 92f;
            ScopeH = H - 64f;
            _scope = PortalMFDGraphics.At("Scope", Root, Mid, new Vector2(-2f, 4f), new Vector2(ScopeW, ScopeH));
            PortalMFDGraphics.AddImage(PortalMFDGraphics.Stretch("ScopeBg", _scope, 0f), PortalMFDGraphics.PanelBg, null);
            PortalMFDGraphics.AddImage(PortalMFDGraphics.Stretch("Border", _scope, 0f), PortalMFDGraphics.PanelBorder, PortalShape.Frame);

            for (int i = 1; i <= 3; i++)
            {
                float fx = (i / 4f - 0.5f) * ScopeW;
                float fy = (i / 4f - 0.5f) * ScopeH;
                PortalMFDGraphics.Line("GridV", _scope, new Vector2(fx, -ScopeH * 0.5f), new Vector2(fx, ScopeH * 0.5f), 0.75f, GridColor);
                PortalMFDGraphics.Line("GridH", _scope, new Vector2(-ScopeW * 0.5f, fy), new Vector2(ScopeW * 0.5f, fy), 0.75f, GridColor);
            }

            // Scan limits of the own radar: dim bands outside them and a line on each limit
            _dimLeft = PortalMFDGraphics.Box("DimLeft", _scope, Mid, Vector2.zero, Vector2.zero, OutsideScanColor);
            _dimRight = PortalMFDGraphics.Box("DimRight", _scope, Mid, Vector2.zero, Vector2.zero, OutsideScanColor);
            _limitLeft = PortalMFDGraphics.Line("LimitLeft", _scope, new Vector2(0f, -ScopeH * 0.5f), new Vector2(0f, ScopeH * 0.5f), 1.1f, LimitColor);
            _limitRight = PortalMFDGraphics.Line("LimitRight", _scope, new Vector2(0f, -ScopeH * 0.5f), new Vector2(0f, ScopeH * 0.5f), 1.1f, LimitColor);
            ShowLimits(false, false);

            _scanGlow = PortalMFDGraphics.Box("ScanGlow", _scope, Mid, new Vector2(0f, 0f), new Vector2(14f, ScopeH), ScanGlowColor);
            _scanImage = PortalMFDGraphics.Line("Scan", _scope, new Vector2(0f, -ScopeH * 0.5f), new Vector2(0f, ScopeH * 0.5f), 1.6f, ScanColor);
            _scan = _scanImage.rectTransform;
            for (int i = 0; i < MaxStrobes; i++)
            {
                _strobes[i] = PortalMFDGraphics.Box("Strobe", _scope, Mid, Vector2.zero, new Vector2(2f, 5f), StrobeColor);
                _strobes[i].gameObject.SetActive(false);
            }
            _lockLine = PortalMFDGraphics.Line("Lock", _scope, Vector2.zero, Vector2.up, 1.1f, PortalMFDGraphics.MidGreen);

            _far = Label(Root, new Vector2(-ScopeW * 0.5f - 18f, ScopeH * 0.5f + 0f), new Vector2(28f, 10f), string.Empty, 8f, PortalMFDGraphics.DimText, TextAlignmentOptions.Right);
            _half = Label(Root, new Vector2(-ScopeW * 0.5f - 18f, 4f), new Vector2(28f, 10f), string.Empty, 8f, PortalMFDGraphics.DimText, TextAlignmentOptions.Right);
            _status = Label(Root, new Vector2(-2f, 36f), new Vector2(160f, 14f), string.Empty, 11.5f, PortalMFDGraphics.Amber, TextAlignmentOptions.Center);

            // Top-center radar mode chip (SCAN / LOCK / STBY / JAM)
            _modeChip = PortalMFDGraphics.Chip("ModeChip", Root, Mid, new Vector2(-2f, H * 0.5f - 12f), new Vector2(56f, 14f),
                "STBY", 8.5f, PortalMFDGraphics.PanelBg, PortalMFDGraphics.PanelBorder, PortalMFDGraphics.DimText, Font);

            // Lock info card, bottom left
            Image box = PortalMFDGraphics.Card("LockInfo", Root, Mid, new Vector2(-W * 0.5f + 50f, -H * 0.5f + 33f), new Vector2(92f, 58f),
                PortalMFDGraphics.PanelBg, PortalMFDGraphics.PanelBorder);
            PortalMFDGraphics.Box("Bar", box.transform, Mid, new Vector2(-44.5f, 0f), new Vector2(2f, 54f), PortalMFDGraphics.PhosphorGreen);
            Label(box.transform, new Vector2(-26f, -3f), new Vector2(24f, 52f), "LOCK\nBRG\nRNG\nALT\nVC", 7f, PortalMFDGraphics.FaintGreen, TextAlignmentOptions.TopLeft);
            _lockName = Label(box.transform, new Vector2(2f, 22f), new Vector2(46f, 10f), string.Empty, 7.5f, PortalMFDGraphics.PhosphorGreen, TextAlignmentOptions.Left);
            _aspectChip = PortalMFDGraphics.Chip("Aspect", box.transform, Mid, new Vector2(31f, 22f), new Vector2(24f, 10f),
                string.Empty, 6.5f, PortalMFDGraphics.ChipNeutralBg, PortalMFDGraphics.PanelBorder, PortalMFDGraphics.DimText, Font);
            _lockValues = Label(box.transform, new Vector2(12f, -8f), new Vector2(60f, 44f), string.Empty, 7.5f, PortalMFDGraphics.TextWhite, TextAlignmentOptions.TopLeft);
            _lockBox = box.gameObject;

            // Vertical DLZ (Dynamic Launch Zone) ladder on the right side of the B-scope
            BuildDlz();

            // Range buttons (bottom right)
            Button(new Vector2(W * 0.5f - 14f, -H * 0.5f + 38f), new Vector2(20f, 16f), "+");
            Button(new Vector2(W * 0.5f - 14f, -H * 0.5f + 18f), new Vector2(20f, 16f), "-");
        }

        private void BuildDlz()
        {
            float dlzX = W * 0.5f - 20f;
            float dlzY = 26f;
            _dlzRoot = PortalMFDGraphics.At("Dlz", Root, Mid, new Vector2(dlzX, dlzY), new Vector2(30f, DlzHeight + 24f));
            // Rail
            PortalMFDGraphics.Box("Rail", _dlzRoot, Mid, new Vector2(4f, 0f), new Vector2(1.5f, DlzHeight), PortalMFDGraphics.GridGreen);
            // Rmax bracket (vertical bar from Rmin to Rmax)
            _dlzRmaxBar = PortalMFDGraphics.Box("RmaxBar", _dlzRoot, Mid, new Vector2(7f, 0f), new Vector2(3f, 20f), PortalMFDGraphics.MidGreen).rectTransform;
            // Rne bar (solid phosphor bar from Rmin to Rne)
            _dlzRneBar = PortalMFDGraphics.Box("RneBar", _dlzRoot, Mid, new Vector2(4f, 0f), new Vector2(4f, 10f), PortalMFDGraphics.PhosphorGreen).rectTransform;
            // Horizontal ticks
            _dlzRmaxTick = PortalMFDGraphics.Box("RmaxTick", _dlzRoot, Mid, new Vector2(5f, 0f), new Vector2(9f, 1.5f), PortalMFDGraphics.MidGreen).rectTransform;
            _dlzRneTick = PortalMFDGraphics.Box("RneTick", _dlzRoot, Mid, new Vector2(5f, 0f), new Vector2(9f, 1.5f), PortalMFDGraphics.PhosphorGreen).rectTransform;
            _dlzRminTick = PortalMFDGraphics.Box("RminTick", _dlzRoot, Mid, new Vector2(5f, 0f), new Vector2(9f, 1.5f), PortalMFDGraphics.Amber).rectTransform;
            // Target range caret (points right into the rail)
            _dlzCaretImg = PortalMFDGraphics.Shape("Caret", _dlzRoot, Mid, new Vector2(-4f, 0f), 7f, PortalShape.TriangleFilled, PortalMFDGraphics.TextWhite);
            _dlzCaret = _dlzCaretImg.rectTransform;
            _dlzCaret.localEulerAngles = new Vector3(0f, 0f, -90f);
            // Fire cue chip above the ladder
            _dlzCue = PortalMFDGraphics.Chip("Cue", _dlzRoot, Mid, new Vector2(0f, DlzHeight * 0.5f + 12f), new Vector2(32f, 12f),
                string.Empty, 6.5f, PortalMFDGraphics.ChipNeutralBg, PortalMFDGraphics.PanelBorder, PortalMFDGraphics.DimText, Font);
            _dlzRoot.gameObject.SetActive(false);
        }

        public override void OnShow()
        {
            Aircraft own = Aircraft;
            if (own == null) return;
            _jams.Attach(own);
            if (own.radar == null && _optical == null) _optical = own.GetComponentInChildren<TargetDetector>();
            if (own.radar != null && !_rangeInitialized)
            {
                _rangeInitialized = true;
                float maxKm = own.radar.GetRadarRange() * 0.001f;
                _rangeKm = s_ranges[s_ranges.Length - 1];
                for (int i = 0; i < s_ranges.Length; i++)
                {
                    if (s_ranges[i] >= maxKm * 0.75f) { _rangeKm = s_ranges[i]; break; }
                }
            }
            UpdateRangeTexts();
        }

        public override void TakeState(PortalPage from)
        {
            PortalPageRadar radar = from as PortalPageRadar;
            if (radar == null) return;
            // The contact memory fills again within one scan
            _rangeKm = radar._rangeKm;
            _rangeInitialized = radar._rangeInitialized;
            UpdateRangeTexts();
        }

        public override float RangeState { get { return _rangeKm; } }

        public override void CycleRange()
        {
            SetRange(s_ranges[(NearestRange(s_ranges, _rangeKm) + 1) % s_ranges.Length]);
        }

        private void SetRange(float km)
        {
            _rangeKm = km;
            UpdateRangeTexts();
            Tick(Time.time);
        }

        private void UpdateRangeTexts()
        {
            SetText(_far, _rangeKm.ToString("0"));
            SetText(_half, (_rangeKm * 0.5f).ToString("0"));
        }

        private Symbol GetSymbol(int index)
        {
            while (_symbols.Count <= index)
            {
                Symbol s = new Symbol();
                s.Root = PortalMFDGraphics.At("Contact", _scope, Mid, Vector2.zero, new Vector2(1f, 1f));
                s.Icon = PortalMFDGraphics.Shape("Icon", s.Root, Mid, Vector2.zero, 11f, PortalShape.RadarEnemy, PortalMFDGraphics.Hostile);
                s.Alt = Label(s.Root, new Vector2(0f, -11f), new Vector2(24f, 9f), string.Empty, 7.5f, new Color(0.95f, 0.37f, 0f, 1f), TextAlignmentOptions.Center);
                s.Root.gameObject.SetActive(false);
                _symbols.Add(s);
            }
            Symbol sym = _symbols[index];
            Show(sym.Root, true);
            return sym;
        }

        public override void Tick(float now)
        {
            Aircraft own = Aircraft;
            if (own == null) return;
            TargetDetector radar = own.radar;
            bool radarOn = radar != null && radar.activated;
            SetText(_status, radar == null ? (_optical != null ? "OPTICAL" : "NO RADAR") : string.Empty);
            bool scanning = radarOn || (radar == null && _optical != null);
            _scanning = scanning;
            Show(_scan, scanning);
            Show(_scanGlow, scanning);

            Gather(own, radar, now);
            TickStrobes(own, radarOn, now);

            Unit primary = PrimaryTarget();
            Vector3 ownPos = own.transform.position;
            Vector3 ownVel = own.rb != null ? own.rb.linearVelocity : own.transform.forward * own.speed;
            float heading = HeadingDeg(own.transform);
            TickLimits(radar, heading);
            bool aviation = PlayerSettings.unitSystem == PlayerSettings.UnitSystem.Imperial;
            float rangeM = _rangeKm * 1000f;
            bool lockShown = false;
            bool dlzShown = false;
            int n = 0;

            foreach (KeyValuePair<Unit, Contact> kv in _contacts)
            {
                if (n >= MaxContacts) break;
                Contact c = kv.Value;
                Vector3 pos, vel;
                KnownState(c, now, out pos, out vel);
                Vector3 d = pos - ownPos;
                float range = new Vector2(d.x, d.z).magnitude;
                float az = Mathf.DeltaAngle(heading, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(az) > HalfAzimuth || range > rangeM) continue;

                Vector2 p = new Vector2(az / HalfAzimuth * ScopeW * 0.5f, range / rangeM * ScopeH - ScopeH * 0.5f);
                Symbol s = GetSymbol(n++);
                s.Root.anchoredPosition = p;
                bool friend = own.NetworkHQ != null && c.Unit.NetworkHQ == own.NetworkHQ;
                Sprite sprite = PortalMFDGraphics.Get(friend ? PortalShape.RadarFriendly : PortalShape.RadarEnemy);
                if (s.Icon.sprite != sprite) s.Icon.sprite = sprite;
                Color col = friend ? PortalMFDGraphics.Friendly : PortalMFDGraphics.Hostile;
                col.a = Mathf.Lerp(0.35f, 1f, 1f - (now - c.LastSeen) / Persistence);
                s.Icon.color = col;
                float track = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg - heading;
                s.Icon.rectTransform.localEulerAngles = new Vector3(0f, 0f, -track);

                float alt = pos.y - Datum.LocalSeaY;
                int altK = Mathf.RoundToInt(aviation ? alt * 3.28084f / 1000f : alt / 1000f);
                SetText(s.Alt, altK.ToString());
                s.Alt.color = col;

                if (c.Unit == primary)
                {
                    lockShown = true;
                    PortalMFDGraphics.SetLine(_lockLine.rectTransform, new Vector2(0f, -ScopeH * 0.5f), p, 1.1f);
                    // The scan line holds on the target azimuth (reference hardlockLine)
                    _scanLockX = p.x;
                    Vector3 losDir = d.sqrMagnitude > 1f ? d.normalized : own.transform.forward;
                    float closure = Vector3.Dot(ownVel - vel, losDir);
                    IdentTier tier = LockIdentTier(c, now);
                    SetText(_lockName, friend ? "FRIEND" : TargetIdentification.GetLabel(c.Unit, tier));
                    SetText(_lockValues, string.Format("{0:000}\n{1:0.0}\n{2}\n{3:+0;-0}",
                        Mathf.Repeat(heading + az, 360f), range * 0.001f, altK, closure));

                    // Aspect badge (HOT / FLK / CLD)
                    Vector3 tDir = vel.sqrMagnitude > 1f ? vel.normalized : c.Unit.transform.forward;
                    float aspectDot = Vector3.Dot(tDir, -losDir);
                    if (aspectDot > 0.5f) _aspectChip.Set("HOT", PortalMFDGraphics.ChipRedBg, PortalMFDGraphics.Missile, PortalMFDGraphics.Missile);
                    else if (aspectDot < -0.5f) _aspectChip.Set("CLD", PortalMFDGraphics.ChipNeutralBg, PortalMFDGraphics.FaintGreen, PortalMFDGraphics.DimText);
                    else _aspectChip.Set("FLK", PortalMFDGraphics.ChipAmberBg, PortalMFDGraphics.Amber, PortalMFDGraphics.Amber);

                    if (!friend)
                    {
                        dlzShown = TickDlz(own, d.magnitude, aspectDot, closure);
                    }
                }
            }
            for (int i = n; i < _symbols.Count; i++) Show(_symbols[i].Root, false);
            _scanLocked = lockShown;
            Show(_lockLine, lockShown);
            Show(_lockBox.transform, lockShown);
            Show(_dlzRoot, dlzShown);

            // Top radar mode chip
            bool jammed = radarOn && _jams.Sources.Count > 0;
            if (jammed) _modeChip.Set("JAM", PortalMFDGraphics.ChipAmberBg, PortalMFDGraphics.Amber, PortalMFDGraphics.Amber);
            else if (lockShown) _modeChip.Set("LOCK", PortalMFDGraphics.ChipGreenBg, PortalMFDGraphics.PhosphorGreen, PortalMFDGraphics.PhosphorGreen);
            else if (scanning) _modeChip.Set(radar == null ? "OPT" : "SCAN", PortalMFDGraphics.ChipGreenBg, PortalMFDGraphics.MidGreen, PortalMFDGraphics.MidGreen);
            else _modeChip.Set("STBY", PortalMFDGraphics.PanelBg, PortalMFDGraphics.PanelBorder, PortalMFDGraphics.FaintGreen);
        }

        private bool TickDlz(Aircraft own, float distM, float aspectDot, float closureMps)
        {
            WeaponManager wm = own.weaponManager;
            WeaponStation wst = wm != null ? wm.currentWeaponStation : null;
            WeaponInfo wi = wst != null ? wst.WeaponInfo : null;
            if (wi == null || wi.gun) return false;
            TargetRequirements tr = wi.targetRequirements;
            if (tr.maxRange <= 0f) return false;

            float rMin = Mathf.Max(0f, tr.minRange);
            float rMax = Mathf.Max(tr.maxRange, rMin + 1000f);
            float aspFact = Mathf.Clamp01((aspectDot + 1f) * 0.5f);
            float vcFact = Mathf.Clamp01(closureMps / 600f);
            float kin = Mathf.Clamp01(0.6f * aspFact + 0.4f * vcFact);
            float rNe = Mathf.Clamp(rMax * Mathf.Lerp(0.32f, 0.72f, kin), rMin, rMax);

            float scaleMax = Mathf.Max(5000f, Mathf.Max(rMax * 1.15f, distM * 1.1f));
            float halfH = DlzHeight * 0.5f;
            float yMax = Mathf.Clamp01(rMax / scaleMax) * DlzHeight - halfH;
            float yNe = Mathf.Clamp01(rNe / scaleMax) * DlzHeight - halfH;
            float yMin = Mathf.Clamp01(rMin / scaleMax) * DlzHeight - halfH;
            float yTgt = Mathf.Clamp01(distM / scaleMax) * DlzHeight - halfH;

            _dlzRmaxTick.anchoredPosition = new Vector2(_dlzRmaxTick.anchoredPosition.x, yMax);
            _dlzRneTick.anchoredPosition = new Vector2(_dlzRneTick.anchoredPosition.x, yNe);
            _dlzRminTick.anchoredPosition = new Vector2(_dlzRminTick.anchoredPosition.x, yMin);
            _dlzRmaxBar.anchoredPosition = new Vector2(_dlzRmaxBar.anchoredPosition.x, (yMax + yMin) * 0.5f);
            _dlzRmaxBar.sizeDelta = new Vector2(_dlzRmaxBar.sizeDelta.x, Mathf.Max(1f, yMax - yMin));
            _dlzRneBar.anchoredPosition = new Vector2(_dlzRneBar.anchoredPosition.x, (yNe + yMin) * 0.5f);
            _dlzRneBar.sizeDelta = new Vector2(_dlzRneBar.sizeDelta.x, Mathf.Max(1f, yNe - yMin));
            _dlzCaret.anchoredPosition = new Vector2(_dlzCaret.anchoredPosition.x, yTgt);

            bool safe = wst.SafetyIsOn(own);
            if (safe)
            {
                _dlzCue.Set("SAFE", PortalMFDGraphics.ChipNeutralBg, PortalMFDGraphics.FaintGreen, PortalMFDGraphics.DimText);
                _dlzCaretImg.color = PortalMFDGraphics.DimText;
            }
            else if (distM >= rMin && distM <= rNe)
            {
                _dlzCue.Set("SHOOT", PortalMFDGraphics.ChipGreenBg, PortalMFDGraphics.PhosphorGreen, PortalMFDGraphics.PhosphorGreen);
                _dlzCaretImg.color = PortalMFDGraphics.PhosphorGreen;
            }
            else if (distM >= rMin && distM <= rMax)
            {
                _dlzCue.Set("IN RNG", PortalMFDGraphics.ChipAmberBg, PortalMFDGraphics.Amber, PortalMFDGraphics.Amber);
                _dlzCaretImg.color = PortalMFDGraphics.Amber;
            }
            else
            {
                _dlzCue.Set("OUT", PortalMFDGraphics.PanelBg, PortalMFDGraphics.PanelBorder, PortalMFDGraphics.FaintGreen);
                _dlzCaretImg.color = PortalMFDGraphics.DimText;
            }
            return true;
        }

        /// <summary>Every frame: the scan line sweeps, or holds on the azimuth of the selected target.</summary>
        public override void FrameTick()
        {
            if (!_scanning) return;
            // The sweep stays inside the scan limits of the radar
            float center = (_sectorLeft + _sectorRight) * 0.5f;
            float halfWidth = (_sectorRight - _sectorLeft) * 0.5f;
            float x = _scanLocked ? _scanLockX : (center + Mathf.Sin(Time.timeSinceLevelLoad * 0.5f * Mathf.PI) * halfWidth);
            _scan.anchoredPosition = new Vector2(x, -ScopeH * 0.5f);
            _scanImage.color = _scanLocked ? HardLockColor : ScanColor;
            if (_scanGlow != null)
            {
                _scanGlow.rectTransform.anchoredPosition = new Vector2(x, 0f);
                Show(_scanGlow, !_scanLocked);
            }
        }

        /// <summary>
        /// Scan limits of the own radar (vanilla radarCone, a half-angle around the scanner axis) on the +-60 deg
        /// scope. A radar without a limit (radome) or the optical sensor uses the full scope width.
        /// </summary>
        private void TickLimits(TargetDetector radar, float heading)
        {
            float left = -HalfAzimuth;
            float right = HalfAzimuth;
            if (radar != null)
            {
                float half = RadarPhysics.ScanHalfAngleDeg(radar);
                if (half < 180f)
                {
                    float bore = RadarPhysics.ScanBoresightDeg(radar, heading);
                    left = Mathf.Clamp(bore - half, -HalfAzimuth, HalfAzimuth);
                    right = Mathf.Clamp(bore + half, -HalfAzimuth, HalfAzimuth);
                }
            }
            float w = ScopeW * 0.5f;
            _sectorLeft = left / HalfAzimuth * w;
            _sectorRight = right / HalfAzimuth * w;

            bool showLeft = left > -HalfAzimuth + 0.5f;
            bool showRight = right < HalfAzimuth - 0.5f;
            ShowLimits(showLeft, showRight);
            if (showLeft)
            {
                _limitLeft.rectTransform.anchoredPosition = new Vector2(_sectorLeft, _limitLeft.rectTransform.anchoredPosition.y);
                _dimLeft.rectTransform.anchoredPosition = new Vector2((_sectorLeft - w) * 0.5f, 0f);
                _dimLeft.rectTransform.sizeDelta = new Vector2(_sectorLeft + w, ScopeH);
            }
            if (showRight)
            {
                _limitRight.rectTransform.anchoredPosition = new Vector2(_sectorRight, _limitRight.rectTransform.anchoredPosition.y);
                _dimRight.rectTransform.anchoredPosition = new Vector2((_sectorRight + w) * 0.5f, 0f);
                _dimRight.rectTransform.sizeDelta = new Vector2(w - _sectorRight, ScopeH);
            }
        }

        private void ShowLimits(bool left, bool right)
        {
            Show(_dimLeft, left);
            Show(_limitLeft, left);
            Show(_dimRight, right);
            Show(_limitRight, right);
        }

        private void Gather(Aircraft own, TargetDetector radar, float now)
        {
            if (radar != null && radar.detectedTargets != null) Paint(radar.detectedTargets, own, now);
            if (_optical != null && _optical.detectedTargets != null) Paint(_optical.detectedTargets, own, now);

            PhysRWRReceiver rwr = PhysRWRReceiver.Get(own);
            if (rwr != null)
            {
                foreach (DatalinkThreatEntry d in rwr.ActiveDatalinkThreats)
                {
                    if (d == null || d.IsMissile || d.ThreatUnit == null || d.ThreatUnit.disabled) continue;
                    if (!(d.ThreatUnit is Aircraft)) continue;
                    Contact c = GetContact(d.ThreatUnit, now);
                    c.Report = d;
                }
            }

            _stale.Clear();
            foreach (KeyValuePair<Unit, Contact> kv in _contacts)
            {
                if (kv.Key == null || kv.Key.disabled || now - kv.Value.LastSeen > Persistence) _stale.Add(kv.Key);
            }
            for (int i = 0; i < _stale.Count; i++) _contacts.Remove(_stale[i]);
        }

        private void Paint(List<Unit> units, Aircraft own, float now)
        {
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                if (u == null || u == own || u.disabled || !(u is Aircraft)) continue;
                Contact c = GetContact(u, now);
                c.LastOwnSensor = now;
                c.SensorPos = u.GlobalPosition();
                c.SensorVel = (u.rb != null && u.rb.linearVelocity.sqrMagnitude > 1f) ? u.rb.linearVelocity : u.transform.forward * u.speed;
            }
        }

        private Contact GetContact(Unit u, float now)
        {
            Contact c;
            if (!_contacts.TryGetValue(u, out c))
            {
                c = new Contact();
                c.Unit = u;
                _contacts[u] = c;
            }
            c.LastSeen = now;
            return c;
        }

        #region Jamming strobes

        public override void Dispose()
        {
            _jams.Detach();
        }

        /// <summary>
        /// Jammers in the scan sector put strobes on their azimuth while the radar transmits: the direction the own
        /// receiver measures, with its bearing error. A jammer in a blind cone of the receiver gives no strobe.
        /// </summary>
        private void TickStrobes(Aircraft own, bool radarOn, float now)
        {
            _jams.Prune(now, JamHold);

            if (radarOn)
            {
                PhysRWRReceiver rwr = PhysRWRReceiver.Get(own);
                float jitter = rwr != null ? rwr.EffectiveBearingJitterDegrees : 0f;
                float heading = HeadingDeg(own.transform);
                for (int i = 0; rwr != null && i < _jams.Sources.Count; i++)
                {
                    JamTracker.Source j = _jams.Sources[i];
                    Vector3 d;
                    if (!rwr.CanHearJammer(j.Jammer, out d)) continue;
                    float az = Mathf.DeltaAngle(heading, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                    // jamAmount is the pod falloff times its power fraction (0..1)
                    float chance = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(j.Amount));
                    for (int k = 0; k < StrobeTries; k++)
                    {
                        if (Random.value > chance) continue;
                        float measuredAz = az + Random.Range(-jitter, jitter);
                        if (Mathf.Abs(measuredAz) > HalfAzimuth) continue;
                        float x = measuredAz / HalfAzimuth * ScopeW * 0.5f;
                        int s = _nextStrobe;
                        _nextStrobe = (_nextStrobe + 1) % MaxStrobes;
                        _strobes[s].rectTransform.anchoredPosition = new Vector2(x + Random.Range(-1.5f, 1.5f), Random.Range(-0.5f, 0.5f) * ScopeH);
                        _strobeUntil[s] = now + StrobeLife;
                    }
                }
            }

            for (int i = 0; i < MaxStrobes; i++) Show(_strobes[i], radarOn && now < _strobeUntil[i]);
        }

        #endregion

        /// <summary>
        /// Identification of the locked contact: what the faction track Q allows (TargetIdentification, the same rule
        /// as the HMD and map target info).
        /// </summary>
        private static IdentTier LockIdentTier(Contact c, float now)
        {
            if (!CnoEvilConfig.EnableHMDTargetIdentDegradation.Value) return IdentTier.High;
            FactionHQ hq = RWRTriangulationProcessor.GetPlayerFactionHQ();
            TriangulationTrack track;
            RWRTriangulationProcessor.TryPeekTrack(hq, c.Unit, out track);
            return TargetIdentification.GetTier(track);
        }

        /// <summary>
        /// Own sensor contact: the position of the last detection. Without one in the last 0.5 s: the newest of the
        /// datalink report and the last detection, dead-reckoned to now (DisplayLogic.KnownState).
        /// </summary>
        private static void KnownState(Contact c, float now, out Vector3 position, out Vector3 velocity)
        {
            DatalinkThreatEntry r = c.Report;
            bool hasReport = r != null && r.ThreatUnit == c.Unit;
            GlobalPosition known;
            DisplayLogic.KnownState(c.SensorPos, c.SensorVel, c.LastOwnSensor,
                hasReport, hasReport ? r.EstimatedPosition : default(GlobalPosition), hasReport ? r.EstimatedVelocity : Vector3.zero,
                hasReport ? r.LastPingTime : 0f, now, out known, out velocity);
            position = known.ToLocalPosition();
        }
    }
}
