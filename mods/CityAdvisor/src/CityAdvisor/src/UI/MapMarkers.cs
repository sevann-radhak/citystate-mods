using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Layout;
using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// Markers on a screen-space canvas: icon, status ring, name label and a pulse for problems.
    /// Markers are pooled and reused between rebuilds.
    /// </summary>
    public sealed class MapMarkers
    {
        private const float PulseSeconds = 1.6f;
        private const float LabelMaxDistance = 2500f;   // 2.0.0: from 4000; the selected building keeps its label at any distance
        private const float IconSize = 56f;   // The icon of a way pin: the largest square inside its disc of 112
        private const float MarkerSize = 136f;   // 2.0.0: a building marker; its icon is 68 inside it
        private const float MarkerIconSize = 68f;
        private const float LabelHeight = 58f;
        private const float LabelY = -92f;
        private const int LabelFontSize = 34;
        private const int MouseRadius = 60;   // 2.0.0: from 50, for the larger marker
        private const float CoveredHalf = 68f;   // 2.0.0: half a marker, for the panel's cover test (from 65)

        private sealed class Marker
        {
            public RectTransform Root;
            public Image Pulse, Base, Ring, Arc, Icon, Pill;
            public GameObject Label;
            public TMPro.TextMeshProUGUI Text;
            public BuildingSnapshot Building;
            public BuildingReport Report;
            public Color StatusColor;
            public string LabelKey;   // The label's text and colours: the width is measured only when they change
            public float LabelWidth;
            public int LabelRank;   // 1.5.0 P4: 0 critical, 1 warning, 2 watch, 3 the rest (LabelLayout.Rank)
            public bool Pulsing;
            public string TipText;
        }

        private bool simpleMarkers;

        /// <summary>
        /// 2.0.0: the safe look (settings "simpleMarkers"): no arc, the ring in the state's colour, and a label only on a building with a
        /// problem. Set it and every marker takes the new look at once.
        /// </summary>
        public bool SimpleMarkers
        {
            get => simpleMarkers;
            set
            {
                if (simpleMarkers == value)
                {
                    return;
                }

                simpleMarkers = value;
                foreach (Marker m in pool)
                {
                    if (m.Report != null)
                    {
                        ApplyStyle(m);
                    }
                }
            }
        }

        private readonly List<Marker> pool = new();

        /// <summary>1.5.0 P4: the labels in view this frame, with their rank, depth and rectangle; placed by <see cref="PlaceLabels"/>.</summary>
        private readonly List<(GameObject Label, int Rank, float Depth, LabelBox Box)> labelCandidates = new();
        private GameObject host;
        private RectTransform canvasRect;

        // The plan pin has its own canvas, without a GraphicRaycaster, so the clicks go to the game: it stays on the map while a
        // game build tool is open and the rest of the mod is hidden.
        private GameObject planHost;
        private RectTransform planRect;
        private GameObject cardHost;   // 1.7.0 A6: the home card's own canvas, at the windows' order
        private GameObject vehicleCardHost;   // 1.8.1: the vehicle card's own canvas, over the alerts and the windows
        private TMPro.TMP_FontAsset font;
        private Action<int> onClick;
        private Func<Category, ServiceKind, Sprite> iconOf;
        private Func<int, Sprite> nativeOf;
        private int activeCount;
        private int selectedLot = -1;

        // Suggested place: a double ring with a label. One at a time.
        private RectTransform suggestRoot;
        private Image suggestRing, suggestOuter;
        private TMPro.TextMeshProUGUI suggestText;
        private Vector3 suggestAt;
        private bool suggestOn;
        private bool inspectorOpen;   // The game's info panel is open: our markers step aside

        // Focused homes ("Go to the home" / "Show homes"): a pulsing ring per home, a label on a single one.
        public const int MaxFocus = 200;
        private sealed class Focus
        {
            public RectTransform Root;
            public Image Pulse, Ring;
            public Vector3 At;
            public Color Colour;
        }
        private readonly List<Focus> focusPool = new();
        private int focusCount;
        private string focusKey;
        private RectTransform focusLabel;
        private TMPro.TextMeshProUGUI focusLabelText;

        // Suggested bus stops: a numbered blue pin per stop, and a violet pin "J" per job area (bus advice, "Show homes and stops").
        private sealed class StopPin
        {
            public RectTransform Root;
            public TMPro.TextMeshProUGUI Number;
            public Image Disc;
            public Vector3 At;
        }
        private readonly List<StopPin> stopPool = new();
        private int stopCount;
        private string stopKey;

        /// <summary>
        /// Pins of the stop proposals: a blue pin with the number of its proposal on each suggested stop, and a violet pin with the label
        /// of the job area ("J", "J1") on each job area. Null or empty clears them.
        /// </summary>
        public void SetStopPins(IReadOnlyList<(Vector3 At, string Label, bool Job)> places)
        {
            if (host == null)
            {
                return;
            }

            int count = places == null ? 0 : places.Count;
            var key = new System.Text.StringBuilder(count + ":");
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(places[i].At.x)).Append(',').Append(Mathf.RoundToInt(places[i].At.z))
                    .Append(places[i].Label).Append(places[i].Job ? "j" : "s");
            }
            if (key.ToString() == stopKey)
            {
                return;
            }

            stopKey = key.ToString();
            stopCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= stopPool.Count)
                {
                    stopPool.Add(NewStopPin());
                }
                stopPool[i].At = places[i].At;
                stopPool[i].Number.text = places[i].Label;
                stopPool[i].Number.fontSize = places[i].Label.Length > 1 ? 38f : 48f;
                stopPool[i].Disc.color = places[i].Job ? Palette.JobPin : Palette.StopPin;
            }
            for (int i = count; i < stopPool.Count; i++)
            {
                stopPool[i].Root.gameObject.SetActive(false);
            }
        }

        /// <summary>Raised when the stop pins are cleared: the host clears the guide lines that go with them.</summary>
        public event Action StopPinsCleared;

        public void ClearStopPins()
        {
            SetStopPins(null);
            StopPinsCleared?.Invoke();
        }

        private StopPin NewStopPin()
        {
            GameObject go = new("CA Stop Pin", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            go.transform.SetAsFirstSibling();
            var pin = new StopPin { Root = (RectTransform)go.transform };
            Center(pin.Root, 0f, 0f, 84f, 84f);
            _ = Img(pin.Root, UiSprites.Disc, Color.white, 84f, 84f);
            pin.Disc = Img(pin.Root, UiSprites.Disc, Palette.StopPin, 72f, 72f);
            pin.Number = MarkerText(pin.Root, 0f, 0f, 72f, 72f, 48, TMPro.TextAlignmentOptions.Center);
            pin.Number.fontStyle = TMPro.FontStyles.Bold;
            go.SetActive(false);
            return pin;
        }

        // ---------- 2.6.0 C: zone numbers 1 to 5, their own pool (not the bus guide's, which draws only with a guide open) ----------

        private readonly List<StopPin> zonePool = new();
        private int zoneCount;
        private string zoneKey;

        /// <summary>The zone numbers of the open class: a violet pin with its number on each place. Null or empty clears them.</summary>
        public void SetZonePins(IReadOnlyList<(Vector3 At, string Label)> pins)
        {
            if (host == null)
            {
                return;
            }
            int count = pins == null ? 0 : pins.Count;
            var key = new System.Text.StringBuilder(count + ":");
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(pins[i].At.x)).Append(',').Append(Mathf.RoundToInt(pins[i].At.z)).Append(pins[i].Label);
            }
            if (key.ToString() == zoneKey)
            {
                return;
            }
            zoneKey = key.ToString();
            zoneCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= zonePool.Count)
                {
                    zonePool.Add(NewStopPin());
                }
                zonePool[i].At = pins[i].At;
                zonePool[i].Number.text = pins[i].Label;
                zonePool[i].Number.fontSize = pins[i].Label.Length > 1 ? 38f : 48f;
                zonePool[i].Disc.color = Palette.JobPin;   // Violet: the zone numbers. The parks use their score colours.
            }
            for (int i = count; i < zonePool.Count; i++)
            {
                zonePool[i].Root.gameObject.SetActive(false);
            }
        }

        private void ProjectZonePins(Camera cam, Rect rect, Rect? under)
        {
            for (int i = 0; i < zoneCount; i++)
            {
                StopPin pin = zonePool[i];
                Vector3 screen = cam.WorldToScreenPoint(pin.At);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (pin.Root.gameObject.activeSelf != visible)
                {
                    pin.Root.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    pin.Root.anchoredPosition = local;
                    float scale = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(300f, 3000f, screen.z));
                    pin.Root.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        // ---------- 2.6.0 D: park pins, their own pool (the planning pins and the zone numbers are not touched) ----------

        private readonly List<StopPin> parkPool = new();
        private int parkCount;
        private string parkKey;

        /// <summary>The park pins of the Nature card: a score on each park (a gap pin is a "+"). Null or empty clears them.</summary>
        public void SetParkPins(IReadOnlyList<(Vector3 At, string Label, Color Colour)> pins)
        {
            if (host == null)
            {
                return;
            }
            int count = pins == null ? 0 : pins.Count;
            var key = new System.Text.StringBuilder(count + ":");
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(pins[i].At.x)).Append(',').Append(Mathf.RoundToInt(pins[i].At.z)).Append(pins[i].Label);
            }
            if (key.ToString() == parkKey)
            {
                return;
            }
            parkKey = key.ToString();
            parkCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= parkPool.Count)
                {
                    parkPool.Add(NewStopPin());
                }
                parkPool[i].At = pins[i].At;
                parkPool[i].Number.text = pins[i].Label;
                parkPool[i].Number.fontSize = pins[i].Label.Length > 1 ? 38f : 48f;
                parkPool[i].Disc.color = pins[i].Colour;
            }
            for (int i = count; i < parkPool.Count; i++)
            {
                parkPool[i].Root.gameObject.SetActive(false);
            }
        }

        private void ProjectParkPins(Camera cam, Rect rect, Rect? under)
        {
            for (int i = 0; i < parkCount; i++)
            {
                StopPin pin = parkPool[i];
                Vector3 screen = cam.WorldToScreenPoint(pin.At);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (pin.Root.gameObject.activeSelf != visible)
                {
                    pin.Root.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    pin.Root.anchoredPosition = local;
                    float scale = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(300f, 3000f, screen.z));
                    pin.Root.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        // ---------- 2.7.0 I2: private schools, their own pool (not the bus stops, the ways nor the parks) ----------

        private sealed class SchoolPin
        {
            public RectTransform Root;
            public Image Disc;
            public Image Ring;
            public Image Icon;
            public Vector3 At;
            public bool Built;
        }
        private readonly List<SchoolPin> schoolPool = new();
        private int schoolCount;
        private string schoolKey;

        /// <summary>
        /// The private schools on the map: the icon of their kind on a dark disc with a lilac ring. A school not built is faded.
        /// They are not buildings: no problem, no count, no network. Null or empty clears them.
        /// </summary>
        public void SetSchoolPins(IReadOnlyList<(Vector3 At, ServiceKind Kind, bool Built)> pins)
        {
            if (host == null)
            {
                return;
            }
            int count = pins == null ? 0 : pins.Count;
            var key = new System.Text.StringBuilder(count + ":");
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(pins[i].At.x)).Append(',').Append(Mathf.RoundToInt(pins[i].At.z))
                    .Append(',').Append((int)pins[i].Kind).Append(pins[i].Built ? 'b' : 'n');
            }
            if (key.ToString() == schoolKey)
            {
                return;
            }
            schoolKey = key.ToString();
            schoolCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= schoolPool.Count)
                {
                    schoolPool.Add(NewSchoolPin());
                }
                SchoolPin pin = schoolPool[i];
                ServiceKind kind = pins[i].Kind;
                pin.At = pins[i].At;
                pin.Built = pins[i].Built;
                Sprite glyph = iconOf != null ? iconOf(Category.Education, kind) : null;
                pin.Icon.sprite = glyph != null ? glyph : UiSprites.Disc;
                pin.Icon.color = Palette.Hex(KindColours.OnDark(Category.Education, kind));
                ApplyFade(pin);
            }
            for (int i = count; i < schoolPool.Count; i++)
            {
                schoolPool[i].Root.gameObject.SetActive(false);
            }
        }

        private SchoolPin NewSchoolPin()
        {
            GameObject go = new("CA School Pin", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);   // Not first: over the rings of the streets, under the game's own icons' clicks (no raycast)
            var pin = new SchoolPin { Root = (RectTransform)go.transform };
            Center(pin.Root, 0f, 0f, MarkerSize, MarkerSize);
            pin.Disc = Img(pin.Root, UiSprites.GaugeDisc, Palette.Hex(KindColours.DarkDisc), MarkerSize, MarkerSize);
            pin.Ring = Img(pin.Root, UiSprites.GaugeRing, Palette.PrivateRing, MarkerSize, MarkerSize);
            pin.Icon = Img(pin.Root, UiSprites.Disc, Palette.Grey, MarkerIconSize, MarkerIconSize);
            go.SetActive(false);
            return pin;
        }

        /// <summary>A school not built is drawn at 55 % opacity, the whole icon.</summary>
        private static void ApplyFade(SchoolPin pin)
        {
            float alpha = pin.Built ? 1f : 0.55f;
            pin.Disc.color = new Color(pin.Disc.color.r, pin.Disc.color.g, pin.Disc.color.b, alpha);
            pin.Ring.color = new Color(Palette.PrivateRing.r, Palette.PrivateRing.g, Palette.PrivateRing.b, alpha);
            pin.Icon.color = new Color(pin.Icon.color.r, pin.Icon.color.g, pin.Icon.color.b, alpha);
        }

        private void ProjectSchoolPins(Camera cam, Rect rect, Rect? under, float markerScale)
        {
            for (int i = 0; i < schoolCount; i++)
            {
                SchoolPin pin = schoolPool[i];
                Vector3 screen = cam.WorldToScreenPoint(pin.At);
                Vector2 local = default;
                bool visible = !inspectorOpen && screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (pin.Root.gameObject.activeSelf != visible)
                {
                    pin.Root.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    pin.Root.anchoredPosition = local;
                    float scale = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(300f, 3000f, screen.z)) * markerScale;   // As the other markers
                    pin.Root.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        // ---------- 2.3.0 §3.3: pins 1 and 2 of the lanes to connect, on their own canvas (no raycaster: the game's clicks pass) ----------

        private GameObject guideHost;
        private RectTransform guideRect;
        private readonly List<RectTransform> lanePinRoots = new();
        private readonly List<TMPro.TextMeshProUGUI> lanePinNumbers = new();
        private readonly List<Vector3> lanePinAt = new();
        private const float LanePinHeight = 90f;      // Canvas units over the lane, not metres: the game's icon on the lane stays free at any zoom
        private const float LanePinsTooClose = 60f;   // Canvas units
        private const float LanePinsFar = 300f;       // Canvas units: from here the lanes are around the ring, and its label would cover them
        private bool lanePinsFar;

        /// <summary>
        /// The pins 1 and 2 on the two lanes to connect: a near-black disc with a white disc and the number. Null clears them.
        /// They sit 90 canvas units above the lane, with a thin bar down to its exact point, so the game's own icon stays free to click.
        /// </summary>
        public void SetLanePins(CityAdvisor.src.Core.Transit.LaneLink lanes)
        {
            if (guideHost == null)
            {
                return;
            }
            lanePinAt.Clear();
            if (lanes != null)
            {
                lanePinAt.Add(new Vector3(lanes.From.X, lanes.From.Y, lanes.From.Z));
                lanePinAt.Add(new Vector3(lanes.To.X, lanes.To.Y, lanes.To.Z));
            }
            while (lanePinRoots.Count < lanePinAt.Count)
            {
                NewLanePin(lanePinRoots.Count + 1);
            }
            for (int i = 0; i < lanePinRoots.Count; i++)
            {
                bool on = i < lanePinAt.Count;
                if (lanePinRoots[i].gameObject.activeSelf != on)
                {
                    lanePinRoots[i].gameObject.SetActive(on);
                }
                if (on)
                {
                    lanePinNumbers[i].text = (i + 1).ToString();
                }
            }
        }

        private void NewLanePin(int number)
        {
            GameObject go = new("CA Lane Pin", typeof(RectTransform));
            go.transform.SetParent(guideRect, false);
            go.transform.SetAsFirstSibling();   // Under the step card
            RectTransform root = (RectTransform)go.transform;
            Center(root, 0f, 0f, 84f, 84f);
            // The bar goes from the lane (90 under the centre) to inside the disc. A white edge: it reads on dark ground too.
            _ = Img(root, null, Color.white, 12f, 60f, 0f, 30f - LanePinHeight);
            _ = Img(root, null, new Color(0.08f, 0.08f, 0.08f), 6f, 60f, 0f, 30f - LanePinHeight);
            _ = Img(root, UiSprites.Disc, new Color(0.08f, 0.08f, 0.08f), 84f, 84f);
            _ = Img(root, UiSprites.Disc, Color.white, 74f, 74f);
            TMPro.TextMeshProUGUI text = MarkerText(root, 0f, 0f, 74f, 74f, 48, TMPro.TextAlignmentOptions.Center);
            text.fontStyle = TMPro.FontStyles.Bold;
            text.color = new Color(0.08f, 0.08f, 0.08f);
            text.text = number.ToString();
            go.SetActive(false);
            lanePinRoots.Add(root);
            lanePinNumbers.Add(text);
        }

        // ---------- 2.3.0 §4.4: the step card of the bus guide, on guideHost (no raycaster: the game's clicks pass) ----------

        private RectTransform guideCardRoot;
        private RectTransform guideRingRoot;
        private readonly List<RectTransform> guideStopRoots = new();
        private readonly List<TMPro.TextMeshProUGUI> guideStopNumbers = new();
        private readonly List<Vector3> guideStopAt = new();
        // Canvas units from the stop to the centre of the pin. The game draws its own stop icon over this canvas, 130 units high (182 under
        // the mouse), with its tip on the stop: the pin (radius 42) must be over all of it.
        private const float GuideStopHeight = 226f;
        private TMPro.TextMeshProUGUI guideRingLabel;
        private GameObject guideRingPill;
        private Vector3? guideRingAt;
        private Image guideCardBack;
        private TMPro.TextMeshProUGUI guideCardText;
        private const float GuideCardMaxWidth = 900f;
        private const float GuideCardPadding = 22f;
        private const float GuideCardTop = 0.88f;   // The top border sits at 88 % of the map's height
        private const int GuideCardFont = 34;

        /// <summary>Shows the guide's step card: a bold title ("Line N") over the step text. Nothing on it can be clicked.</summary>
        public void ShowGuideCard(string title, string text)
        {
            if (guideHost == null || string.IsNullOrEmpty(text))
            {
                return;
            }
            if (guideCardRoot == null)
            {
                CreateGuideCard();
            }

            string body = string.IsNullOrEmpty(title) ? text : "<b>" + title + "</b>\n" + text;
            float inner = GuideCardMaxWidth - (2f * GuideCardPadding);
            guideCardText.text = body;
            Vector2 size = guideCardText.GetPreferredValues(body, inner, 0f);
            float w = Mathf.Min(size.x, inner);
            guideCardText.rectTransform.sizeDelta = new Vector2(w, size.y);
            guideCardText.rectTransform.anchoredPosition = new Vector2(0f, -GuideCardPadding);
            guideCardBack.rectTransform.sizeDelta = new Vector2(w + (2f * GuideCardPadding), size.y + (2f * GuideCardPadding));
            if (!guideCardRoot.gameObject.activeSelf)
            {
                guideCardRoot.gameObject.SetActive(true);
            }
            guideCardRoot.SetAsLastSibling();
        }

        /// <summary>
        /// 2.3.0 §4.4: the guide's ring around a point, with "Line N" under it, on guideHost. Null hides it. The ring is on the
        /// point itself, as the ring of a card.
        /// </summary>
        public void SetGuideRing(Vector3? at, string label)
        {
            if (guideHost == null)
            {
                return;
            }
            if (at == null)
            {
                guideRingAt = null;
                if (guideRingRoot != null && guideRingRoot.gameObject.activeSelf)
                {
                    guideRingRoot.gameObject.SetActive(false);
                }
                return;
            }
            if (guideRingRoot == null)
            {
                CreateGuideRing();
            }
            guideRingAt = at;
            guideRingLabel.text = label ?? string.Empty;
        }

        private void CreateGuideRing()
        {
            GameObject go = new("CA Guide Ring", typeof(RectTransform));
            go.transform.SetParent(guideRect, false);
            go.transform.SetAsFirstSibling();   // Under the step card
            guideRingRoot = (RectTransform)go.transform;
            Center(guideRingRoot, 0f, 0f, 120f, 120f);
            _ = Img(guideRingRoot, UiSprites.Ring, Color.white, 120f, 120f).raycastTarget = false;
            _ = Img(guideRingRoot, UiSprites.Ring, Palette.Dark, 104f, 104f).raycastTarget = false;   // Dark outline: the ring reads on light and dark ground
            Image pill = Img(guideRingRoot, null, Palette.Pill, 340f, 52f, 0f, -92f);
            guideRingPill = pill.gameObject;
            guideRingLabel = MarkerText(pill.transform, 0f, 0f, 320f, 52f, 36, TMPro.TextAlignmentOptions.Center);
            guideRingLabel.raycastTarget = false;
            guideRingRoot.gameObject.SetActive(false);
        }

        /// <summary>Puts the guide's ring on its point, and hides it when the point is off the map or behind a panel.</summary>
        private void ProjectGuideRing(Camera cam, Rect rect, Rect? under)
        {
            if (guideRingRoot == null)
            {
                return;
            }
            bool visible = false;
            Vector2 local = default;
            if (guideRingAt.HasValue)
            {
                Vector3 screen = cam.WorldToScreenPoint(guideRingAt.Value);
                visible = screen.z > 0f && ToGuide(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
            }
            if (guideRingRoot.gameObject.activeSelf != visible)
            {
                guideRingRoot.gameObject.SetActive(visible);
            }
            if (visible)
            {
                guideRingRoot.anchoredPosition = local;
                if (guideRingPill.activeSelf == lanePinsFar)
                {
                    guideRingPill.SetActive(!lanePinsFar);   // The step card has the line's name too
                }
            }
        }

        /// <summary>
        /// 2.3.0 §6.3: the two numbered stops of a detour on guideHost, for the bus list (the map's own pins are hidden with the map then).
        /// Null or empty clears them.
        /// </summary>
        public void SetGuideStopPins(IReadOnlyList<(Vector3 At, string Label)> pins)
        {
            if (guideHost == null)
            {
                return;
            }
            guideStopAt.Clear();
            int count = pins == null ? 0 : pins.Count;
            for (int i = 0; i < count; i++)
            {
                guideStopAt.Add(pins[i].At);
                while (guideStopRoots.Count <= i)
                {
                    NewGuideStopPin();
                }
                guideStopNumbers[i].text = pins[i].Label;
            }
            for (int i = 0; i < guideStopRoots.Count; i++)
            {
                bool on = i < count;
                if (guideStopRoots[i].gameObject.activeSelf != on)
                {
                    guideStopRoots[i].gameObject.SetActive(on);
                }
            }
        }

        private void NewGuideStopPin()
        {
            GameObject go = new("CA Guide Stop Pin", typeof(RectTransform));
            go.transform.SetParent(guideRect, false);
            go.transform.SetAsFirstSibling();   // Under the step card
            RectTransform root = (RectTransform)go.transform;
            Center(root, 0f, 0f, 84f, 84f);
            _ = Img(root, null, Color.white, 12f, 64f, 0f, -64f).raycastTarget = false;   // The bar ties the pin to the game's icon under it
            _ = Img(root, UiSprites.Disc, Color.white, 84f, 84f).raycastTarget = false;
            _ = Img(root, UiSprites.Disc, Palette.StopPin, 74f, 74f).raycastTarget = false;
            TMPro.TextMeshProUGUI text = MarkerText(root, 0f, 0f, 74f, 74f, 40, TMPro.TextAlignmentOptions.Center);
            text.fontStyle = TMPro.FontStyles.Bold;
            text.color = Color.white;
            text.raycastTarget = false;
            go.SetActive(false);
            guideStopRoots.Add(root);
            guideStopNumbers.Add(text);
        }

        /// <summary>Puts the guide's stop pins on their stops; a pin behind a panel or off the map is hidden.</summary>
        private void ProjectGuideStopPins(Camera cam, Rect rect, Rect? under)
        {
            for (int i = 0; i < guideStopAt.Count && i < guideStopRoots.Count; i++)
            {
                Vector3 screen = cam.WorldToScreenPoint(guideStopAt[i]);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToGuide(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local + new Vector2(0f, GuideStopHeight), under.Value));
                if (guideStopRoots[i].gameObject.activeSelf != visible)
                {
                    guideStopRoots[i].gameObject.SetActive(visible);
                }
                if (visible)
                {
                    guideStopRoots[i].anchoredPosition = local + new Vector2(0f, GuideStopHeight);
                }
            }
        }

        /// <summary>Hides the guide's step card. Safe to call when it was never shown.</summary>
        public void HideGuideCard()
        {
            if (guideCardRoot != null && guideCardRoot.gameObject.activeSelf)
            {
                guideCardRoot.gameObject.SetActive(false);
            }
        }

        private void CreateGuideCard()
        {
            GameObject go = new("CA Guide Card", typeof(RectTransform));
            go.transform.SetParent(guideRect, false);
            guideCardRoot = (RectTransform)go.transform;
            guideCardRoot.anchorMin = guideCardRoot.anchorMax = new Vector2(0.5f, GuideCardTop);
            guideCardRoot.pivot = new Vector2(0.5f, 1f);
            guideCardBack = Img(guideCardRoot, null, Palette.Pill, GuideCardMaxWidth, 100f);
            guideCardBack.rectTransform.pivot = new Vector2(0.5f, 1f);
            guideCardBack.rectTransform.anchoredPosition = Vector2.zero;
            guideCardText = MarkerText(guideCardRoot, 0f, 0f, GuideCardMaxWidth - (2f * GuideCardPadding), 100f, GuideCardFont, TMPro.TextAlignmentOptions.Top);
            guideCardText.rectTransform.pivot = new Vector2(0.5f, 1f);
            guideCardText.enableWordWrapping = true;
            guideCardText.overflowMode = TMPro.TextOverflowModes.Overflow;
            guideCardText.lineSpacing = 4f;
            guideCardText.raycastTarget = false;
            guideCardBack.raycastTarget = false;
            guideCardRoot.gameObject.SetActive(false);
        }

        /// <summary>A screen point on the guide's canvas. The markers' canvas cannot be used: it is off while a game tool is open, and its size is old then.</summary>
        private bool ToGuide(Vector3 screen, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(guideRect, new Vector2(screen.x, screen.y), null, out local);
        }

        private void ProjectLanePins(Camera cam, Rect rect, Rect? under)
        {
            lanePinsFar = false;
            if (lanePinAt.Count != 2 || lanePinRoots.Count < 2)
            {
                return;
            }
            // Both pins are hidden when they are too close on the screen: the ring of the junction is then enough.
            Vector3 a = cam.WorldToScreenPoint(lanePinAt[0]);
            Vector3 b = cam.WorldToScreenPoint(lanePinAt[1]);
            Vector2 localA = default;
            Vector2 localB = default;
            bool onA = a.z > 0f && ToGuide(a, out localA);
            bool onB = b.z > 0f && ToGuide(b, out localB);
            float apart = onA && onB ? Vector2.Distance(localA, localB) : float.MaxValue;
            bool close = apart < LanePinsTooClose;
            lanePinsFar = apart > LanePinsFar;
            PlaceLanePin(0, onA && !close, localA, rect, under);
            PlaceLanePin(1, onB && !close, localB, rect, under);
        }

        /// <summary>True when the lane pins are on the screen, close together: they are then over the ring of their junction.</summary>
        private bool LanePinsNear()
        {
            return !lanePinsFar && lanePinAt.Count == 2 && lanePinRoots.Exists(p => p.gameObject.activeSelf);
        }

        private void PlaceLanePin(int i, bool on, Vector2 lane, Rect rect, Rect? under)
        {
            Vector2 at = lane + new Vector2(0f, LanePinHeight);
            bool visible = on && InsideCanvas(lane, rect) && !(under.HasValue && Covered(at, under.Value));
            if (lanePinRoots[i].gameObject.activeSelf != visible)
            {
                lanePinRoots[i].gameObject.SetActive(visible);
            }
            if (visible)
            {
                lanePinRoots[i].anchoredPosition = at;
            }
        }

        private void ProjectStopPins(Camera cam, Rect rect, Rect? under)
        {
            for (int i = 0; i < stopCount; i++)
            {
                StopPin pin = stopPool[i];
                Vector3 screen = cam.WorldToScreenPoint(pin.At);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (pin.Root.gameObject.activeSelf != visible)
                {
                    pin.Root.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    pin.Root.anchoredPosition = local;
                    float scale = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(300f, 3000f, screen.z));
                    pin.Root.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        // ---------- 1.7.0 B6.1: public services in the way of the wider streets ----------

        public const int MaxWayPins = 60;

        private sealed class WayPin
        {
            public RectTransform Root;
            public Image Icon;
            public Vector3 At;
        }
        private readonly List<WayPin> wayPool = new();
        private int wayCount;
        private string wayKey;

        /// <summary>
        /// An orange ring with the icon of its category on each public service in the way of the focused streets. Category null: a
        /// service with no category (a park), with the game's own picture. Null or empty clears them.
        /// </summary>
        public void SetWayPins(IReadOnlyList<(Vector3 At, Category? Category, int NativeType)> places)
        {
            if (host == null)
            {
                return;
            }

            int count = places == null ? 0 : Mathf.Min(places.Count, MaxWayPins);
            var key = new System.Text.StringBuilder(count + ":");
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(places[i].At.x)).Append(',').Append(Mathf.RoundToInt(places[i].At.z))
                    .Append(',').Append(places[i].Category.HasValue ? (int)places[i].Category.Value : -1).Append(',').Append(places[i].NativeType);
            }
            if (key.ToString() == wayKey)
            {
                return;
            }

            wayKey = key.ToString();
            wayCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= wayPool.Count)
                {
                    wayPool.Add(NewWayPin());
                }

                WayPin pin = wayPool[i];
                pin.At = places[i].At;
                Category? category = places[i].Category;
                ServiceKind kind = CityAdvisor.src.Game.ServiceTypes.KindOf((ServiceType)places[i].NativeType) == ServiceKind.Fire
                    ? ServiceKind.Fire : ServiceKind.None;   // 1.7.1: only a fire station has its own look here
                Sprite glyph = category.HasValue && iconOf != null ? iconOf(category.Value, kind) : null;
                Sprite native = glyph == null && nativeOf != null ? nativeOf(places[i].NativeType) : null;
                pin.Icon.sprite = glyph != null ? glyph : native != null ? native : UiSprites.Disc;
                // 2.0.0: the icon on the dark disc takes the colour of its kind (the game's own picture stays white).
                pin.Icon.color = native != null ? Color.white : category.HasValue ? Palette.Hex(KindColours.OnDark(category.Value, kind)) : Palette.Grey;
            }
            for (int i = count; i < wayPool.Count; i++)
            {
                wayPool[i].Root.gameObject.SetActive(false);
            }
        }

        private WayPin NewWayPin()
        {
            GameObject go = new("CA Way Pin", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);   // Not first: over the rings of the streets
            var pin = new WayPin { Root = (RectTransform)go.transform };
            Center(pin.Root, 0f, 0f, 116f, 116f);
            // 2.0.0: a dark disc with a full orange ring, as the gauges of the panel; the icon takes the colour of its kind.
            _ = Img(pin.Root, UiSprites.GaugeDisc, Palette.Hex(KindColours.DarkDisc), 112f, 112f);
            _ = Img(pin.Root, UiSprites.GaugeRing, Palette.ChipWarning, 112f, 112f);
            pin.Icon = Img(pin.Root, UiSprites.Disc, Palette.Grey, IconSize, IconSize);
            go.SetActive(false);
            return pin;
        }

        private void ProjectWayPins(Camera cam, Rect rect, Rect? under)
        {
            for (int i = 0; i < wayCount; i++)
            {
                WayPin pin = wayPool[i];
                Vector3 screen = cam.WorldToScreenPoint(pin.At);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (pin.Root.gameObject.activeSelf != visible)
                {
                    pin.Root.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    pin.Root.anchoredPosition = local;
                    float scale = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(300f, 3000f, screen.z));
                    pin.Root.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        /// <summary>Tooltip text of a marker (hover). Null = no tooltip.</summary>
        public Func<BuildingReport, string> TooltipOf { get; set; }

        /// <summary>The overlay canvas: the vehicle markers share it, under the building markers.</summary>
        internal RectTransform CanvasRect => canvasRect;

        /// <summary>1.7.0 A6: the canvas of the home card. Same scale as the map, at the windows' order.</summary>
        internal RectTransform CardRect => cardHost != null ? (RectTransform)cardHost.transform : null;

        /// <summary>1.8.1: the canvas of the vehicle card. Same scale as the map, over the alerts and the windows.</summary>
        internal RectTransform VehicleCardRect => vehicleCardHost != null ? (RectTransform)vehicleCardHost.transform : null;

        /// <summary>1.7.0 A6: a rectangle in screen pixels (origin at the bottom left) as a rectangle of the map canvas.</summary>
        internal Rect ScreenToCanvas(Rect screen)
        {
            Rect c = canvasRect.rect;
            float sx = c.width / Screen.width;
            float sy = c.height / Screen.height;
            return Rect.MinMaxRect(c.xMin + (screen.xMin * sx), c.yMin + (screen.yMin * sy), c.xMin + (screen.xMax * sx), c.yMin + (screen.yMax * sy));
        }

        /// <summary>The font of the marker texts: the vehicle card uses it too.</summary>
        internal TMPro.TMP_FontAsset Font => font;

        /// <summary>Markers shown in the last rebuild.</summary>
        public int ActiveCount => activeCount;

        /// <summary>The game's info panel is open or closed. While open, the selected marker is hidden.</summary>
        public void SetInspectorOpen(bool open)
        {
            inspectorOpen = open;
        }

        /// <summary>Builds the overlay canvas. Clicks report the lot index of the building.</summary>
        public void Create(Action<int> clickHandler, Func<Category, ServiceKind, Sprite> iconLookup, Func<int, Sprite> nativeLookup)
        {
            onClick = clickHandler;
            iconOf = iconLookup;
            nativeOf = nativeLookup;
            host = NewCanvas("City Advisor Overlay", true);
            canvasRect = (RectTransform)host.transform;
            planHost = NewCanvas("City Advisor Plan Pin", false);
            planRect = (RectTransform)planHost.transform;
            guideHost = NewCanvas("City Advisor Guide", false);   // 2.3.0 §3.3: no raycaster, the game's clicks pass
            guideRect = (RectTransform)guideHost.transform;
            cardHost = NewCanvas("City Advisor Card", true, atWindows: true);   // 1.7.0 A6; S1: a raycaster, so the card's buttons answer
            vehicleCardHost = NewCanvas("City Advisor Vehicle Card", true);
            PutOnTop(vehicleCardHost.GetComponent<Canvas>());
            ApplyHidden();   // Made while the loading screen or the tour is up: starts hidden
            font = SGModUIResources._?.label.font;
            CreateSuggestion();
            CreateHover();
            CreateBuildingTip();
            CreateFocusLabel();
        }

        /// <summary>1.7.0 A4: the canvas of the mod's windows (the game's "UI" canvas that holds them), or null.</summary>
        private static Canvas WindowCanvas()
        {
            Transform parent = SGModUIResources._?.parent;
            return parent != null ? parent.GetComponentInParent<Canvas>() : null;
        }

        /// <summary>
        /// 1.7.0 A4 step 2: the map goes under the alerts and the windows (LayerOrder.MapOf). A canvas made with atWindows is placed at
        /// the windows' own layer and order (the home card, A6).
        /// </summary>
        private static GameObject NewCanvas(string name, bool raycaster, bool atWindows = false)
        {
            GameObject go = raycaster
                ? new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))
                : new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas alert = MainInterface._?.alertCanvas;
            Canvas windows = WindowCanvas();
            if (atWindows && windows != null)
            {
                canvas.sortingLayerID = windows.sortingLayerID;
                canvas.sortingOrder = windows.sortingOrder;
            }
            else if (windows != null)
            {
                (int layer, int order) = LayerOrder.MapOf(alert != null ? alert.sortingLayerID : windows.sortingLayerID,
                    alert != null ? alert.sortingOrder : int.MaxValue, windows.sortingLayerID, windows.sortingOrder);
                canvas.sortingLayerID = layer;
                canvas.sortingOrder = order;
            }
            else if (alert != null)
            {
                canvas.sortingLayerID = alert.sortingLayerID;
                canvas.sortingOrder = alert.sortingOrder;
            }
            else
            {
                canvas.sortingOrder = -10;
            }
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(3840f, 2160f);   // The first values, until the game's scaler is read (U-03)
            scaler.matchWidthOrHeight = 0.5f;
            GameCanvas.Follow(scaler);
            return go;
        }

        /// <summary>1.8.1: over the alerts and the windows (LayerOrder.CardsOf). Another mod draws its icons at the order of the alerts.</summary>
        private static void PutOnTop(Canvas canvas)
        {
            Canvas alert = MainInterface._?.alertCanvas;
            Canvas windows = WindowCanvas();
            Canvas low = windows != null ? windows : alert;
            if (low == null)
            {
                return;   // The game's UI is not ready: the order of NewCanvas stays
            }
            Canvas other = alert != null ? alert : low;
            (int layer, int order) = LayerOrder.CardsOf(other.sortingLayerID, other.sortingOrder, low.sortingLayerID, low.sortingOrder);
            canvas.sortingLayerID = layer;
            canvas.sortingOrder = order;
        }

        // The building hover card: a short text on what the building has (state, cause, fix). The mod draws it itself:
        // the markers move with the camera, so the game's tooltip (pointer enter/exit) does not fit them.
        private RectTransform tipRoot;
        private Image tipBack;
        private TMPro.TextMeshProUGUI tipText;
        private Marker tipMarker;
        private const float TipMaxWidth = 900f;
        private const float TipPadding = 22f;

        private void CreateBuildingTip()
        {
            GameObject go = new("CA Building Tip", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            tipRoot = (RectTransform)go.transform;
            tipRoot.anchorMin = tipRoot.anchorMax = new Vector2(0.5f, 0.5f);
            tipRoot.pivot = new Vector2(0f, 0f);
            tipBack = Img(tipRoot, null, Palette.Pill, TipMaxWidth, 100f);
            tipBack.rectTransform.pivot = new Vector2(0f, 0f);
            tipBack.rectTransform.anchoredPosition = Vector2.zero;
            tipText = MarkerText(tipRoot, 0f, 0f, TipMaxWidth - (2f * TipPadding), 100f, 32, TMPro.TextAlignmentOptions.TopLeft);
            tipText.rectTransform.pivot = new Vector2(0f, 0f);
            tipText.enableWordWrapping = true;
            tipText.overflowMode = TMPro.TextOverflowModes.Overflow;
            tipText.lineSpacing = 4f;
            tipRoot.gameObject.SetActive(false);
        }

        /// <summary>Shows the hover card of the marker under the mouse, or hides it.</summary>
        private void UpdateBuildingTip(Marker over, Rect rect)
        {
            if (tipRoot == null)
            {
                return;
            }
            bool show = over != null && !string.IsNullOrEmpty(over.TipText);
            if (tipRoot.gameObject.activeSelf != show)
            {
                tipRoot.gameObject.SetActive(show);
            }
            if (!show)
            {
                tipMarker = null;
                return;
            }

            if (over != tipMarker || tipText.text != over.TipText)
            {
                tipMarker = over;
                tipText.text = over.TipText;
                Vector2 size = tipText.GetPreferredValues(over.TipText, TipMaxWidth - (2f * TipPadding), 0f);
                float w = Mathf.Min(size.x, TipMaxWidth - (2f * TipPadding));
                tipText.rectTransform.sizeDelta = new Vector2(w, size.y);
                tipText.rectTransform.anchoredPosition = new Vector2(TipPadding, TipPadding);
                tipBack.rectTransform.sizeDelta = new Vector2(w + (2f * TipPadding), size.y + (2f * TipPadding));
            }

            // Above and to the right of the badge; kept inside the screen.
            Vector2 box = tipBack.rectTransform.sizeDelta;
            Vector2 at = over.Root.anchoredPosition + new Vector2(60f * over.Root.localScale.x, 40f * over.Root.localScale.y);
            at.x = Mathf.Clamp(at.x, rect.xMin + 8f, rect.xMax - box.x - 8f);
            at.y = Mathf.Clamp(at.y, rect.yMin + 8f, rect.yMax - box.y - 8f);
            tipRoot.anchoredPosition = at;
            tipRoot.SetAsLastSibling();
        }

        // A small card near the mouse for map layers without markers (nature of a home, a bus stop). One at a time.
        // It can have several lines: the pill follows the size of the text.
        private RectTransform hoverRoot;
        private Image hoverBack;
        private TMPro.TextMeshProUGUI hoverText;
        private const float HoverMaxWidth = 760f;
        private const float HoverPadding = 18f;

        private void CreateHover()
        {
            GameObject go = new("CA Hover", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            hoverRoot = (RectTransform)go.transform;
            hoverRoot.anchorMin = hoverRoot.anchorMax = new Vector2(0.5f, 0.5f);
            hoverRoot.pivot = new Vector2(0.5f, 0f);
            hoverRoot.sizeDelta = new Vector2(320f, 52f);
            hoverBack = Img(hoverRoot, null, Palette.Pill, 320f, 52f);
            hoverBack.rectTransform.pivot = new Vector2(0.5f, 0f);
            hoverBack.rectTransform.anchoredPosition = Vector2.zero;
            hoverText = MarkerText(hoverRoot, 0f, 0f, 300f, 52f, 32, TMPro.TextAlignmentOptions.TopLeft);
            hoverText.rectTransform.pivot = new Vector2(0.5f, 0f);
            hoverText.enableWordWrapping = true;
            hoverText.overflowMode = TMPro.TextOverflowModes.Overflow;
            hoverText.lineSpacing = 4f;
            hoverRoot.gameObject.SetActive(false);
        }

        /// <summary>Shows a text above a screen point, or hides it (null text).</summary>
        public void SetHover(string text, Vector2 screen)
        {
            if (hoverRoot == null)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text) && ToCanvas(new Vector3(screen.x, screen.y, 0f), out Vector2 local);
            if (hoverRoot.gameObject.activeSelf != show)
            {
                hoverRoot.gameObject.SetActive(show);
            }
            if (show)
            {
                _ = ToCanvas(new Vector3(screen.x, screen.y, 0f), out Vector2 at);
                hoverRoot.anchoredPosition = at + new Vector2(0f, 60f);
                if (hoverText.text != text)
                {
                    hoverText.text = text;
                    Vector2 size = hoverText.GetPreferredValues(text, HoverMaxWidth, 0f);
                    float w = Mathf.Min(size.x, HoverMaxWidth);
                    hoverText.rectTransform.sizeDelta = new Vector2(w, size.y);
                    hoverText.rectTransform.anchoredPosition = new Vector2(0f, HoverPadding);
                    hoverBack.rectTransform.sizeDelta = new Vector2(w + (2f * HoverPadding), size.y + (2f * HoverPadding));
                }
            }
        }

        /// <summary>Shows or hides the suggested place. The position is in world space; the label is the text.</summary>
        public void SetSuggestion(bool show, Vector3 world, string label, Color color)
        {
            suggestOn = show && suggestRoot != null;
            suggestAt = world;
            if (!suggestOn)
            {
                if (suggestRoot != null && suggestRoot.gameObject.activeSelf)
                {
                    suggestRoot.gameObject.SetActive(false);
                }
                return;
            }

            suggestText.text = label ?? string.Empty;
            suggestRing.color = color;
            suggestOuter.color = color;
        }

        /// <summary>
        /// Pulsing rings on the focused homes, in the colour of each home's level. The label is shown only with one
        /// home. At most <see cref="MaxFocus"/>. Rebuilt only when the homes or the label change.
        /// </summary>
        public void SetFocus(IReadOnlyList<(Vector3 At, Color Colour)> places, string label)
        {
            if (host == null)
            {
                return;
            }

            int count = places == null ? 0 : Mathf.Min(places.Count, MaxFocus);
            var key = new System.Text.StringBuilder(count + ":" + label);
            for (int i = 0; i < count; i++)
            {
                _ = key.Append('|').Append(Mathf.RoundToInt(places[i].At.x)).Append(',').Append(Mathf.RoundToInt(places[i].At.z))
                    .Append(',').Append(places[i].Colour.GetHashCode());
            }
            if (key.ToString() == focusKey)
            {
                return;
            }

            focusKey = key.ToString();
            focusCount = count;
            for (int i = 0; i < count; i++)
            {
                if (i >= focusPool.Count)
                {
                    focusPool.Add(NewFocus());
                }

                Focus f = focusPool[i];
                f.At = places[i].At;
                f.Colour = places[i].Colour;
                f.Ring.color = new Color(f.Colour.r, f.Colour.g, f.Colour.b, 1f);
            }
            for (int i = count; i < focusPool.Count; i++)
            {
                focusPool[i].Root.gameObject.SetActive(false);
            }

            bool withLabel = count == 1 && !string.IsNullOrEmpty(label);
            focusLabelText.text = withLabel ? label : string.Empty;
            if (!withLabel && focusLabel.gameObject.activeSelf)
            {
                focusLabel.gameObject.SetActive(false);
            }
        }

        public void ClearFocus()
        {
            SetFocus(null, null);
            ClearStopPins();
            SetWayPins(null);   // 1.7.0 B6.1
            SetLanePins(null);   // 2.3.0 §3.3
        }

        /// <summary>Number of focused homes now.</summary>
        public int FocusCount => focusCount;

        private Focus NewFocus()
        {
            GameObject go = new("CA Focus", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            go.transform.SetAsFirstSibling();   // Under the building markers
            var f = new Focus { Root = (RectTransform)go.transform };
            Center(f.Root, 0f, 0f, 120f, 120f);
            f.Pulse = Img(f.Root, UiSprites.Ring, Color.white, 120f, 120f);
            Img(f.Root, UiSprites.Ring, Palette.Dark, 104f, 104f);   // Dark outline: the ring reads on light and dark ground
            f.Ring = Img(f.Root, UiSprites.Ring, Color.white, 96f, 96f);
            go.SetActive(false);
            return f;
        }

        private void CreateFocusLabel()
        {
            GameObject go = new("CA Focus Label", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            focusLabel = (RectTransform)go.transform;
            Center(focusLabel, 0f, 0f, 340f, 52f);
            Image pill = Img(focusLabel, null, Palette.Pill, 340f, 52f);
            focusLabelText = MarkerText(pill.transform, 0f, 0f, 320f, 52f, 36, TMPro.TextAlignmentOptions.Center);
            focusLabel.gameObject.SetActive(false);
        }

        /// <summary>Puts the focus rings and the label on their homes and pulses them. Called from Project.</summary>
        private void ProjectFocus(Camera cam, Rect rect, Rect? under, float phase)
        {
            for (int i = 0; i < focusCount; i++)
            {
                Focus f = focusPool[i];
                Vector3 screen = cam.WorldToScreenPoint(f.At);
                Vector2 local = default;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !(under.HasValue && Covered(local, under.Value));
                if (f.Root.gameObject.activeSelf != visible)
                {
                    f.Root.gameObject.SetActive(visible);
                }
                if (i == 0 && focusLabelText.text.Length > 0)
                {
                    if (focusLabel.gameObject.activeSelf != visible)
                    {
                        focusLabel.gameObject.SetActive(visible);
                    }
                }
                if (!visible)
                {
                    continue;
                }

                f.Root.anchoredPosition = local;
                // Near: full size. Far: 70 %, so a home stays easy to find.
                float scale = Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(300f, 3000f, screen.z));
                f.Root.localScale = new Vector3(scale, scale, 1f);
                f.Pulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.8f, phase);
                f.Pulse.color = new Color(f.Colour.r, f.Colour.g, f.Colour.b, 1f - phase);
                if (i == 0 && focusLabelText.text.Length > 0)
                {
                    // 2.3.0: from far, the lane pins 1 and 2 are over the ring: the label goes under it.
                    focusLabel.anchoredPosition = local + new Vector2(0f, (LanePinsNear() ? -100f : 100f) * scale);
                }
            }
        }

        public void Destroy()
        {
            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
            }

            if (planHost != null)
            {
                UnityEngine.Object.Destroy(planHost);
            }

            if (cardHost != null)
            {
                UnityEngine.Object.Destroy(cardHost);
            }

            if (vehicleCardHost != null)
            {
                UnityEngine.Object.Destroy(vehicleCardHost);
            }

            if (guideHost != null)
            {
                UnityEngine.Object.Destroy(guideHost);
            }

            guideHost = null;
            guideCardRoot = null;   // 2.3.0 §4.4: the card went with guideHost
            guideRingRoot = null;
            guideRingLabel = null;
            guideRingPill = null;
            guideRingAt = null;
            guideStopRoots.Clear();
            guideStopNumbers.Clear();
            guideStopAt.Clear();
            guideCardBack = null;
            guideCardText = null;
            lanePinRoots.Clear();
            lanePinNumbers.Clear();
            lanePinAt.Clear();
            host = null;
            planHost = null;
            cardHost = null;
            vehicleCardHost = null;
            requestedHidden = false;
            requestedPlanHidden = false;
            pool.Clear();
            activeCount = 0;
            focusPool.Clear();
            focusCount = 0;
            focusKey = null;
            stopPool.Clear();
            stopCount = 0;
            stopKey = null;
            parkPool.Clear();
            parkCount = 0;
            parkKey = null;
            schoolPool.Clear();   // 2.7.0 I2
            schoolCount = 0;
            schoolKey = null;
            zonePool.Clear();
            zoneCount = 0;
            zoneKey = null;
            wayPool.Clear();
            wayCount = 0;
            wayKey = null;
        }

        /// <summary>
        /// Shows one marker per building that passes the category filter. The selected building ("Go") always has
        /// its marker: also with the markers off (F6) and when it does not pass the filter.
        /// </summary>
        public void Rebuild(IReadOnlyList<BuildingReport> buildings, ProblemTexts texts, ViewFilter view, bool show, int selected)
        {
            selectedLot = selected;
            activeCount = 0;
            if (host == null)
            {
                return;
            }
            UpdateBuildingTip(null, default);   // Shown again at the next frame if the mouse is still on a marker

            foreach (BuildingReport report in buildings)
            {
                bool isSelected = report.Snapshot.LotIndex == selected;
                if (!isSelected && (!show || (view != null && !view.PassesBuilding(report))))
                {
                    continue;
                }

                if (activeCount == pool.Count)
                {
                    pool.Add(NewMarker());
                }

                Marker marker = pool[activeCount];
                activeCount++;
                Bind(marker, report, texts);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < activeCount;
                if (pool[i].Root.gameObject.activeSelf != on)
                {
                    pool[i].Root.gameObject.SetActive(on);
                }
            }
        }

        /// <summary>Hides the whole marker layer (a game tool or menu is open). The markers keep their state.</summary>
        public void SetHidden(bool hidden)
        {
            requestedHidden = hidden;
            ApplyHidden();
        }

        /// <summary>Hides or shows the plan pin on its own canvas (it stays while a game build tool is open).</summary>
        public void SetPlanHidden(bool hidden)
        {
            requestedPlanHidden = hidden;
            ApplyHidden();
        }

        private bool requestedHidden;
        private bool requestedPlanHidden;
        private bool forceHidden;

        /// <summary>
        /// The welcome tour, the news window or the loading screen is up: the markers and the plan pin stay hidden whatever
        /// else asks to show them (a key, a tool closing). Set to false and the last request counts again.
        /// </summary>
        public bool ForceHidden
        {
            get => forceHidden;
            set
            {
                forceHidden = value;
                ApplyHidden();
            }
        }

        private void ApplyHidden()
        {
            bool markersOn = !requestedHidden && !forceHidden;
            if (host != null && host.activeSelf != markersOn)
            {
                host.SetActive(markersOn);
            }
            bool pinOn = !requestedPlanHidden && !forceHidden;
            if (planHost != null && planHost.activeSelf != pinOn)
            {
                planHost.SetActive(pinOn);
            }
            // 2.3.0 §4.4: the guide (ring, pins and step card) goes with the markers, like the plan pin.
            if (guideHost != null && guideHost.activeSelf != !forceHidden)
            {
                guideHost.SetActive(!forceHidden);
            }
            // S4: the home card goes with the markers: a hidden map must not leave it on the screen.
            if (cardHost != null && cardHost.activeSelf != markersOn)
            {
                cardHost.SetActive(markersOn);
            }
            if (vehicleCardHost != null && vehicleCardHost.activeSelf != markersOn)
            {
                vehicleCardHost.SetActive(markersOn);   // 1.8.1: the vehicle card goes with the markers, as before
            }
        }

        private readonly Vector3[] panelCorners = new Vector3[4];   // Reused by every frame (P-03)

        /// <summary>The panel's rectangle in canvas space, or null when no panel is open.</summary>
        internal Rect? PanelArea(RectTransform panel, RectTransform space = null)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy)
            {
                return null;
            }

            Vector3[] corners = panelCorners;
            panel.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector3 local = (space != null ? space : canvasRect).InverseTransformPoint(corner);
                minX = Mathf.Min(minX, local.x);
                minY = Mathf.Min(minY, local.y);
                maxX = Mathf.Max(maxX, local.x);
                maxY = Mathf.Max(maxY, local.y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>True when the marker's centre is inside the panel, with half a marker of margin.</summary>
        internal static bool Covered(Vector2 local, Rect area)
        {
            return local.x > area.xMin - CoveredHalf && local.x < area.xMax + CoveredHalf
                && local.y > area.yMin - CoveredHalf && local.y < area.yMax + CoveredHalf;
        }

        /// <summary>Called every frame after the camera has moved: puts each marker on its building.
        /// A marker under the open panel is hidden, so the panel is never covered.</summary>
        public void Project(bool showLabels, float markerScale, Camera cam, RectTransform panel)
        {
            if (host == null || cam == null)
            {
                return;
            }

            // U-03: the canvases follow the game's UI scale (its scaler changes with the player's UI scale setting).
            GameCanvas.Follow(host.GetComponent<CanvasScaler>());
            GameCanvas.Follow(planHost != null ? planHost.GetComponent<CanvasScaler>() : null);
            GameCanvas.Follow(cardHost != null ? cardHost.GetComponent<CanvasScaler>() : null);   // S3: the home card follows the UI scale too
            GameCanvas.Follow(vehicleCardHost != null ? vehicleCardHost.GetComponent<CanvasScaler>() : null);
            bool hostOn = host.activeInHierarchy;
            Rect rect = canvasRect.rect;
            Rect? under = hostOn ? PanelArea(panel) : null;
            float phase = Mathf.Repeat(Time.time, PulseSeconds) / PulseSeconds;
            if (hostOn)
            {
                ProjectFocus(cam, rect, under, phase);
                ProjectStopPins(cam, rect, under);
                ProjectParkPins(cam, rect, under);   // 2.6.0 D
                ProjectSchoolPins(cam, rect, under, markerScale);   // 2.7.0 I2
                ProjectZonePins(cam, rect, under);   // 2.6.0 C
                ProjectWayPins(cam, rect, under);   // 1.7.0 B6.1
            }
            // 2.3.0: the guide has its own canvas, which stays on while the game tool hides the markers (host is off then).
            if (guideHost != null && guideHost.activeInHierarchy)
            {
                GameCanvas.Follow(guideHost.GetComponent<CanvasScaler>());
                Rect guideArea = guideRect.rect;
                Rect? guideUnder = PanelArea(panel, guideRect);
                ProjectLanePins(cam, guideArea, guideUnder);   // 2.3.0 §3.3
                ProjectGuideRing(cam, guideArea, guideUnder);   // 2.3.0 §4.4
                ProjectGuideStopPins(cam, guideArea, guideUnder);   // 2.3.0 §6.3
            }

            if (suggestOn && planHost != null && planHost.activeInHierarchy)
            {
                // The pin has its own canvas: it is placed also while the rest of the overlay is hidden for a game tool.
                Rect planArea = planRect.rect;
                Vector3 at = new(suggestAt.x, suggestAt.y + 30f, suggestAt.z);
                Vector3 screenAt = cam.WorldToScreenPoint(at);
                Vector2 localAt = default;
                bool shown = screenAt.z > 0f
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(planRect, new Vector2(screenAt.x, screenAt.y), null, out localAt)
                    && InsideCanvas(localAt, planArea)
                    && !(under.HasValue && Covered(localAt, under.Value));
                if (suggestRoot.gameObject.activeSelf != shown)
                {
                    suggestRoot.gameObject.SetActive(shown);
                }
                if (shown)
                {
                    suggestRoot.anchoredPosition = localAt;
                }
            }

            if (!hostOn)
            {
                return;
            }

            bool mouseIn = ToCanvas(Input.mousePosition, out Vector2 mouse);
            Marker over = null;
            float overDistance = float.MaxValue;
            labelCandidates.Clear();
            for (int i = 0; i < activeCount; i++)
            {
                Marker m = pool[i];
                Vector3 world = new(m.Building.X, m.Building.Y + 30f, m.Building.Z);
                Vector3 screen = cam.WorldToScreenPoint(world);
                Vector2 local = default;
                // The game's own building panel wins over every marker, the selected one too: the panel and its
                // buttons (EXPAND, switch off) must stay free. The markers come back when it closes.
                bool hiddenForInspector = inspectorOpen;
                bool visible = screen.z > 0f && ToCanvas(screen, out local) && InsideCanvas(local, rect)
                    && !hiddenForInspector && !(under.HasValue && Covered(local, under.Value));
                if (!visible)
                {
                    if (m.Root.gameObject.activeSelf)
                    {
                        m.Root.gameObject.SetActive(false);
                    }

                    continue;
                }
                if (!m.Root.gameObject.activeSelf)
                {
                    m.Root.gameObject.SetActive(true);
                }

                m.Root.anchoredPosition = local;
                // Near: full size. Far: 60 %. The selected building is 25 % bigger.
                float scale = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(300f, 3000f, screen.z)) * markerScale;
                if (m.Building.LotIndex == selectedLot)
                {
                    scale *= 1.25f;
                }

                m.Root.localScale = new Vector3(scale, scale, 1f);

                // The marker under the mouse (radius 60 at full size). The nearest one wins.
                if (mouseIn)
                {
                    float d = (mouse - local).magnitude;
                    if (d < MouseRadius * scale && d < overDistance)
                    {
                        over = m;
                        overDistance = d;
                    }
                }

                // 1.5.0 P4: the label is a candidate for a place (PlaceLabels decides); a label out of range or with the labels off is hidden.
                // 2.0.0: the selected building always has its label; with the simple look, only the buildings with a problem.
                bool labelRule = m.Building.LotIndex == selectedLot
                    || (screen.z < LabelMaxDistance && (!simpleMarkers || m.Report.NeedsAttention));
                if (showLabels && labelRule)
                {
                    RectTransform labelRect = (RectTransform)m.Label.transform;
                    Vector2 centre = local + (labelRect.anchoredPosition * scale);
                    Vector2 size = labelRect.sizeDelta * scale;
                    labelCandidates.Add((m.Label, m.LabelRank, screen.z,
                        new LabelBox(centre.x - (size.x / 2f), centre.y - (size.y / 2f), size.x, size.y)));
                }
                else if (m.Label.activeSelf)
                {
                    m.Label.SetActive(false);
                }

                if (m.Pulsing)
                {
                    m.Pulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.6f, phase);
                    Color c = m.StatusColor;
                    m.Pulse.color = new Color(c.r, c.g, c.b, 1f - phase);
                }
            }
            PlaceLabels();
            UpdateBuildingTip(over, rect);
        }

        /// <summary>
        /// 1.5.0 P4: the labels by priority (critical, warning, watch, the rest; then the nearest to the camera). A label whose
        /// rectangle overlaps one already shown is hidden. The icons always stay (<see cref="LabelLayout"/>).
        /// </summary>
        private void PlaceLabels()
        {
            var items = new List<(int Rank, float Depth, LabelBox Box)>(labelCandidates.Count);
            foreach (var candidate in labelCandidates)
            {
                items.Add((candidate.Rank, candidate.Depth, candidate.Box));
            }

            bool[] shown = LabelLayout.Place(items);
            for (int i = 0; i < labelCandidates.Count; i++)
            {
                GameObject label = labelCandidates[i].Label;
                if (label.activeSelf != shown[i])
                {
                    label.SetActive(shown[i]);
                }
            }
        }

        private void CreateSuggestion()
        {
            GameObject go = new("SF Suggestion", typeof(RectTransform));
            go.transform.SetParent(planRect, false);
            suggestRoot = (RectTransform)go.transform;
            Center(suggestRoot, 0f, 0f, 140f, 140f);
            suggestOuter = Img(suggestRoot, UiSprites.Ring, Color.white, 140f, 140f);
            suggestRing = Img(suggestRoot, UiSprites.Ring, Color.white, 104f, 104f);
            Image pill = Img(suggestRoot, null, Palette.Pill, 420f, 52f, 0f, -92f);
            suggestText = MarkerText(pill.transform, 0f, 0f, 400f, 52f, 36, TMPro.TextAlignmentOptions.Center);
            suggestRoot.gameObject.SetActive(false);
        }

        internal bool ToCanvas(Vector3 screen, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screen.x, screen.y), null, out local);
        }

        internal static bool InsideCanvas(Vector2 local, Rect r)
        {
            const float margin = 150f;
            return local.x > r.xMin - margin && local.x < r.xMax + margin
                && local.y > r.yMin - margin && local.y < r.yMax + margin;
        }

        private void Bind(Marker m, BuildingReport report, ProblemTexts texts)
        {
            BuildingSnapshot b = report.Snapshot;
            m.Building = b;
            m.Report = report;
            m.StatusColor = StatusColorOf(report, FleetLevel);
            m.LabelRank = LabelLayout.Rank(report.Diagnosis.Severity);

            // The game's own picture of the building when it has one (white, as drawn); else the category glyph.
            // The game's category icon first (cross, cap, shield...). The building's own picture only when there is none.
            // 2.0.0: the glyph takes the colour of its kind on the dark disc.
            Color onDark = Palette.Hex(KindColours.OnDark(b.Category, b.Kind));
            Sprite category = iconOf != null ? iconOf(b.Category, b.Kind) : null;
            if (category != null)
            {
                m.Icon.sprite = category;
                m.Icon.color = onDark;
            }
            else
            {
                Sprite native = nativeOf != null ? nativeOf(b.NativeType) : null;
                m.Icon.sprite = native ?? UiSprites.Disc;
                m.Icon.color = native != null ? Color.white : onDark;
            }
            m.TipText = TooltipOf?.Invoke(report);
            SetLabel(m, texts.BuildingName(report), texts.Chip(report), m.StatusColor);
            ApplyStyle(m);

            // Pulse only on critical buildings: red ones, and grey ones without service.
            m.Pulsing = report.Diagnosis.Severity == Severity.Critical || !report.IsOpen;
            m.Pulse.gameObject.SetActive(m.Pulsing);
        }

        /// <summary>The arc, the base and the ring of a marker, for the current look (<see cref="SimpleMarkers"/>).</summary>
        private void ApplyStyle(Marker m)
        {
            if (simpleMarkers)
            {
                // The dark disc (the icon's colours are made for it), the full ring in the state's colour; no arc.
                m.Base.sprite = UiSprites.GaugeDisc;
                m.Base.color = Palette.Hex(KindColours.DarkDisc);
                m.Ring.color = m.StatusColor;
                m.Ring.gameObject.SetActive(true);
                m.Arc.gameObject.SetActive(false);
                return;
            }

            m.Base.sprite = UiSprites.MarkerBase;   // Its own colours: the dark disc with its empty line
            m.Base.color = Color.white;
            m.Ring.gameObject.SetActive(false);
            m.Arc.gameObject.SetActive(true);
            m.Arc.sprite = UiSprites.GaugeArc(MarkerGauge.ShareOf(m.Report));
            m.Arc.color = m.StatusColor;
        }

        /// <summary>
        /// The label: the name in ink, then the usage in bold in the state's colour. A long name is cut so the usage always shows.
        /// The width is measured only when the text changes.
        /// </summary>
        private void SetLabel(Marker m, string name, string chip, Color state)
        {
            string stateHex = "#" + ColorUtility.ToHtmlStringRGB(state);
            string inkTag = ThemeColors.TagHex(UiTheme.Dark, "#" + ColorUtility.ToHtmlStringRGB(Palette.MapLabelInk));
            string useTag = ThemeColors.TagHex(UiTheme.Dark, stateHex);
            string key = name + "\u0001" + chip + "\u0001" + stateHex;
            if (key == m.LabelKey)
            {
                return;
            }

            m.LabelKey = key;
            float maxText = MarkerGauge.LabelMaxWidth - MarkerGauge.LabelPadding;
            string fitted = MarkerGauge.FitName(name, n => m.Text.GetPreferredValues(LabelText(n, chip, inkTag, useTag)).x, maxText);
            string text = LabelText(fitted, chip, inkTag, useTag);
            float width = MarkerGauge.LabelWidth(m.Text.GetPreferredValues(text).x);
            m.Text.text = text;
            if (width != m.LabelWidth)
            {
                m.LabelWidth = width;
                SetWidth((RectTransform)m.Label.transform, width);
                SetWidth(m.Pill.rectTransform, width);
                SetWidth(m.Text.rectTransform, width);
            }
        }

        private static string LabelText(string name, string chip, string inkTag, string useTag)
        {
            return "<color=" + inkTag + ">" + name + "</color>  <b><color=" + useTag + ">" + chip + "</color></b>";
        }

        private static void SetWidth(RectTransform rt, float width)
        {
            rt.sizeDelta = new Vector2(width, LabelHeight);
        }

        /// <summary>Level of the city's bus fleet. A depot's colour comes from it, not from the depot's own usage.</summary>
        public Severity FleetLevel { get; set; } = Severity.Ok;

        internal static Color StatusColorOf(BuildingReport report, Severity fleetLevel)
        {
            if (!report.IsOpen)
            {
                return Palette.Grey;
            }

            // A depot with all its buses out works well (7/7): its colour comes from the fleet, not from its own usage.
            if (report.Snapshot.IsFleet)
            {
                return Palette.ForUsage(FleetColour.LevelOf(report.Snapshot, fleetLevel));
            }

            // 2.0.0: the same colour for a building with a critical problem, whatever its usage.
            return Palette.ForUsage(report.Diagnosis.Severity == Severity.Critical ? UsageLevel.Over : report.Level);
        }

        private Marker NewMarker()
        {
            Marker m = new();
            GameObject go = new("SF Marker", typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            m.Root = (RectTransform)go.transform;
            Center(m.Root, 0f, 0f, MarkerSize, MarkerSize);

            // Order: pulse, base (the dark disc, and the click), arc, icon, label. A normal marker has 5 active graphics.
            m.Pulse = Img(m.Root, UiSprites.Ring, Color.white, 130f, 130f);
            m.Base = Img(m.Root, UiSprites.MarkerBase, Color.white, MarkerSize, MarkerSize, 0f, 0f, true);
            m.Ring = Img(m.Root, UiSprites.GaugeRing, Color.white, MarkerSize, MarkerSize);   // Simple look only; off otherwise
            m.Ring.gameObject.SetActive(false);
            m.Arc = Img(m.Root, UiSprites.GaugeArc(0f), Color.white, MarkerSize, MarkerSize);
            m.Icon = Img(m.Root, UiSprites.Disc, Color.white, MarkerIconSize, MarkerIconSize);

            _ = m.Base.gameObject.AddComponent<WheelThrough>();   // 2.2.1: the wheel zooms over the icon, the click stays with it
            Button button = m.Base.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = m.Base;
            button.onClick.AddListener(() => { if (m.Building != null && onClick != null) { onClick(m.Building.LotIndex); } });

            // Label under the marker: one pill, one text (the name, the usage). Its width is set by SetLabel.
            GameObject labelGo = new("Label", typeof(RectTransform));
            labelGo.transform.SetParent(m.Root, false);
            RectTransform label = (RectTransform)labelGo.transform;
            Center(label, 0f, LabelY, MarkerGauge.LabelMinWidth, LabelHeight);
            m.Label = labelGo;
            m.Pill = Img(label, UiSprites.Rounded, Palette.Pill, MarkerGauge.LabelMinWidth, LabelHeight);
            m.Pill.type = Image.Type.Sliced;   // The rounded sprite has a border: its ends stay round at any width
            m.Text = MarkerText(m.Pill.transform, 0f, 0f, MarkerGauge.LabelMinWidth, LabelHeight, LabelFontSize, TMPro.TextAlignmentOptions.Center);
            m.LabelWidth = MarkerGauge.LabelMinWidth;
            return m;
        }

        private TMPro.TextMeshProUGUI MarkerText(Transform parent, float x, float y, float w, float h, int size, TMPro.TextAlignmentOptions align)
        {
            GameObject go = new("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, x, y, w, h);
            TextMeshProUGUI t = go.GetComponent<TMPro.TextMeshProUGUI>();
            if (font != null)
            {
                t.font = font;
            }

            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.richText = true;
            t.enableWordWrapping = false;
            t.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        private static Image Img(Transform parent, Sprite sprite, Color color, float w, float h, float x = 0f, float y = 0f, bool raycast = false)
        {
            GameObject go = new("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Center((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = raycast;
            return img;
        }

        private static void Center(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
