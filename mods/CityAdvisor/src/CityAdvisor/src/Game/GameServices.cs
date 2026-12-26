using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.UI;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    /// <summary>Game actions and game icons used by the mod. Every access is null-checked.</summary>
    public static class GameServices
    {
        private static readonly Dictionary<int, Sprite> nativeIcons = new();
        private static readonly HashSet<int> nativeMissing = new();
        private static readonly string[] PictureNames = { "thumbnail", "Thumbnail", "icon", "Icon", "sprite", "Sprite" };
        private static bool loggedPicture;

        /// <summary>
        /// The game's own picture of a building type: the thumbnail of its service type in EstateUtils.serviceTypeData.
        /// Read by reference, never drawn again. Null when the game does not have one, so the caller uses the category glyph.
        /// </summary>
        public static Sprite BuildingIcon(int nativeType)
        {
            if (nativeType < 0)
            {
                return null;
            }

            if (nativeIcons.TryGetValue(nativeType, out Sprite cached))
            {
                return cached;
            }

            if (nativeMissing.Contains(nativeType))
            {
                return null;
            }

            Sprite found = null;
            try
            {
                Array data = EstateUtils.serviceTypeData;
                if (data != null && nativeType < data.Length)
                {
                    found = PictureOf(data.GetValue(nativeType));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("City Advisor: building picture not read: " + e.Message);
            }

            if (found != null)
            {
                nativeIcons[nativeType] = found;
            }
            else
            {
                _ = nativeMissing.Add(nativeType);
            }
            return found;
        }

        private static Sprite PictureOf(object entry)
        {
            if (entry == null)
            {
                return null;
            }

            Type type = entry.GetType();
            foreach (string name in PictureNames)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null && field.FieldType == typeof(Sprite) && field.GetValue(entry) is Sprite fieldSprite)
                {
                    LogPicture(type.Name + "." + name);
                    return fieldSprite;
                }

                PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property != null && property.PropertyType == typeof(Sprite) && property.GetValue(entry) is Sprite propSprite)
                {
                    LogPicture(type.Name + "." + name);
                    return propSprite;
                }
            }
            return null;
        }

        private static void LogPicture(string source)
        {
            if (!loggedPicture)
            {
                loggedPicture = true;
                Debug.Log("City Advisor: building pictures read from " + source + " (EstateUtils.serviceTypeData).");
            }
        }

        /// <summary>Finds the lot of a snapshot again by its index. Null when the index is no longer valid.</summary>
        public static LotUnit LotAt(int index)
        {
            LotUnit[] lots = LotManager.lots;
            return lots != null && index >= 0 && index < lots.Length ? lots[index] : null;
        }

        /// <summary>Moves the game camera to the building. The game's own info panel is not opened.</summary>
        public static void GoTo(BuildingSnapshot building, Rect? panel = null)
        {
            GoTo(building.X, building.Y, building.Z, panel);
        }

        /// <summary>1.8.0: the ground under the middle of the screen (the camera's target). Null when there is no ground.</summary>
        public static Vector3? GroundAtCentre(float groundY)
        {
            Camera cam = Metropolis_Camera.cam;
            if (cam == null)
            {
                return null;
            }

            Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));
            // A plane, not a physics ray: a ray jumps between roofs and ground, and that is not a move of the camera.
            Plane ground = new(Vector3.up, new Vector3(0f, groundY, 0f));
            return ground.Raycast(ray, out float distance) ? ray.GetPoint(distance) : (Vector3?)null;
        }

        private static readonly List<UnityEngine.EventSystems.RaycastResult> uiHits = new();   // Reused

        /// <summary>1.8.0: true when the pointer is over a game or other-mod button, not over City Advisor's own UI (own(point)).</summary>
        public static bool OverForeignButton(Vector2 mouse, Func<Vector2, bool> own)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !events.IsPointerOverGameObject())
            {
                return false;
            }

            if (own != null && own(mouse))
            {
                return false;
            }

            // Only the element on top, and only a button: a panel or a text of the game does not move the camera.
            uiHits.Clear();
            events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = mouse }, uiHits);
            return uiHits.Count > 0 && uiHits[0].gameObject != null
                && uiHits[0].gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null;
        }

        /// <summary>
        /// Moves the game camera to a point (e.g. a home), in the free map area beside the panel. Returns the target of the camera:
        /// the point that goes to the middle of the screen.
        /// </summary>
        public static Vector3 GoTo(float x, float y, float z, Rect? panel)
        {
            Vector3 position = new(x, y, z);
            Vector3 target = position + FreeAreaOffset(position.y, panel);
            Metropolis_Camera._?.MoveCameraTo(target, keepZoom: true);
            return target;
        }

        private static Vector3[] framePoints;
        private static float frameCheckAt;

        /// <summary>Diagnostics: 2 s after Frame, logs the screen box of the framed points (pixels, origin bottom left).</summary>
        public static void FrameCheck(float now)
        {
            Camera cam = Metropolis_Camera.cam;
            if (framePoints == null || now < frameCheckAt || cam == null)
            {
                return;
            }

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector3 c in framePoints)
            {
                Vector3 s = cam.WorldToScreenPoint(c);
                minX = Mathf.Min(minX, s.x);
                maxX = Mathf.Max(maxX, s.x);
                minY = Mathf.Min(minY, s.y);
                maxY = Mathf.Max(maxY, s.y);
            }

            UnityEngine.Debug.Log($"[Code Mod: City Advisor] Frame check: points on screen x {minX:0}..{maxX:0}, y {minY:0}..{maxY:0}, screen {Screen.width}x{Screen.height}, "
                + "camera distance " + (Metropolis_Camera._ != null ? Metropolis_Camera._.CurrentDistance.ToString("0") : "?"));
            framePoints = null;
        }

        /// <summary>
        /// 1.5.0: frames a set of map points (a whole bus line): the camera zooms out or in so all points fit the free map beside
        /// the panel, with a margin, and puts them in the middle of that free area. The extent is measured along the camera's own
        /// screen axes on the ground (the camera is turned), so the frame is tight. Uses the game's MoveCameraTo(position,
        /// keepZoom: false, distance); the game eases the zoom.
        /// </summary>
        public static void Frame(IReadOnlyList<Vector3> points, Rect? panel)
        {
            Metropolis_Camera camera = Metropolis_Camera._;
            Camera cam = Metropolis_Camera.cam;
            if (camera == null || cam == null || points == null || points.Count == 0)
            {
                return;
            }

            Vector3 side = cam.transform.right;
            side.y = 0f;
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
            Vector3 ahead = new(-side.z, 0f, side.x);   // On the ground, 90 degrees from the screen's right: the screen's up
            float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue, y = 0f;
            foreach (Vector3 p in points)
            {
                float u = Vector3.Dot(p, side);
                float v = Vector3.Dot(p, ahead);
                minU = Mathf.Min(minU, u);
                maxU = Mathf.Max(maxU, u);
                minV = Mathf.Min(minV, v);
                maxV = Mathf.Max(maxV, v);
                y += p.y;
            }

            y /= points.Count;
            framePoints = points.ToArray();
            frameCheckAt = Time.unscaledTime + 2f;

            float width = Mathf.Max(maxU - minU, 50f);
            float depth = Mathf.Max(maxV - minV, 50f);
            float freeShare = 1f;
            if (panel.HasValue)
            {
                Rect r = panel.Value;
                float free = Mathf.Max(Mathf.Max(0f, r.xMin), Mathf.Max(0f, Screen.width - r.xMax));
                if (free >= 200f)
                {
                    freeShare = Mathf.Clamp(free / Mathf.Max(Screen.width, 1f), 0.2f, 1f);
                }
            }

            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * cam.aspect;
            const float Margin = 1.15f;   // A thin border around the line
            float byWidth = (width / 2f) / (tanH * freeShare);
            float byDepth = (depth / 2f) / tanV;
            float distance = Mathf.Clamp(Mathf.Max(byWidth, byDepth) * Margin, 150f, camera.maxZoomDistance);

            // First the camera looks at the centre with the new zoom. The game eases the zoom, so the camera still stands at
            // its current distance: the offset to the free map area is measured there (ground rays) and scaled to the new
            // distance (on flat ground the offset grows with the distance). Then the camera looks at the moved point.
            Vector3 centre = side * ((minU + maxU) / 2f) + ahead * ((minV + maxV) / 2f);
            centre.y = y;
            camera.MoveCameraTo(centre, keepZoom: false, distance: distance);
            float now = Mathf.Max(camera.CurrentDistance, 1f);
            Vector3 offset = FreeAreaOffset(y, panel) * (distance / now);
            camera.MoveCameraTo(centre + offset, keepZoom: true);
            UnityEngine.Debug.Log($"[Code Mod: City Advisor] Frame: area {width:0}x{depth:0} m on screen axes, free {freeShare:0.00}, distance {distance:0} (now {now:0}), offset {offset.magnitude:0} m");
        }

        /// <summary>
        /// The camera puts its target in the screen centre. With our panel open the centre is often under it, and a
        /// marker under the panel is hidden. This offset (on the ground) puts the target in the centre of the free map
        /// area instead: the part of the screen left or right of the panel, whichever is wider. Zero without a panel.
        /// </summary>
        private static Vector3 FreeAreaOffset(float groundY, Rect? panel)
        {
            Camera cam = Metropolis_Camera.cam;
            if (cam == null || !panel.HasValue)
            {
                return Vector3.zero;
            }

            Rect p = panel.Value;
            float left = Mathf.Max(0f, p.xMin);
            float right = Mathf.Max(0f, Screen.width - p.xMax);
            Vector2 centre = new(Screen.width / 2f, Screen.height / 2f);
            Vector2 free = left >= right ? new Vector2(left / 2f, centre.y) : new Vector2(p.xMax + (right / 2f), centre.y);
            if (Mathf.Max(left, right) < 200f || !GroundAt(cam, centre, groundY, out Vector3 a) || !GroundAt(cam, free, groundY, out Vector3 b))
            {
                return Vector3.zero;
            }

            Vector3 offset = a - b;
            offset.y = 0f;
            return offset;
        }

        private static bool GroundAt(Camera cam, Vector2 screen, float groundY, out Vector3 point)
        {
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            Plane ground = new(Vector3.up, new Vector3(0f, groundY, 0f));
            if (ground.Raycast(ray, out float distance))
            {
                point = ray.GetPoint(distance);
                return true;
            }

            point = default;
            return false;
        }

        /// <summary>Opens the game's own info panel of a building. Only used when the player clicks our marker.</summary>
        public static void OpenInspector(BuildingSnapshot building)
        {
            LotUnit lot = LotAt(building.LotIndex);
            if (Census._ != null && lot != null)
            {
                Census._.ShowLotData(lot);
            }
        }

        /// <summary>Opens the game's info panel of a lot by index (homes too). Nothing when the lot is not found.</summary>
        public static void OpenInspector(int lotIndex)
        {
            LotUnit lot = LotAt(lotIndex);
            if (Census._ != null && lot != null)
            {
                Census._.ShowLotData(lot);
            }
        }

        private static LotUnit censusLot;   // The last lot of the info panel and its index: the array is searched once per lot
        private static int censusIndex = -1;

        /// <summary>The lot index of the building in the game's info panel, or -1.</summary>
        public static int CensusLotIndex()
        {
            try
            {
                LotUnit open = Census._ != null ? Census._.GetCurrentCensusLot() : null;
                LotUnit[] lots = LotManager.lots;
                if (open == null || lots == null)
                {
                    return -1;
                }
                if (!ReferenceEquals(open, censusLot) || censusIndex < 0 || censusIndex >= lots.Length || !ReferenceEquals(lots[censusIndex], open))
                {
                    censusLot = open;
                    censusIndex = Array.IndexOf(lots, open);
                }
                return censusIndex;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static FieldInfo censusPanel;
        private static readonly Vector3[] censusCorners = new Vector3[4];

        /// <summary>The screen rectangle (pixels, origin bottom left) of the game's info panel, or null when unknown.</summary>
        public static Rect? CensusScreenRect()
        {
            try
            {
                if (Census._ == null)
                {
                    return null;
                }

                // The game's own reference to its panel; without it, the object of the Census.
                censusPanel ??= typeof(Census).GetField("panelRectTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                RectTransform rect = censusPanel?.GetValue(Census._) as RectTransform;
                if (rect == null)
                {
                    rect = Census._.transform as RectTransform;
                }
                if (rect == null)
                {
                    return null;
                }

                Canvas root = rect.GetComponentInParent<Canvas>()?.rootCanvas;
                Camera cam = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
                rect.GetWorldCorners(censusCorners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, censusCorners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, censusCorners[2]);
                float width = max.x - min.x;
                return width < 1f || width > Screen.width * 0.6f ? (Rect?)null : Rect.MinMaxRect(min.x, min.y, max.x, max.y);   // Wider: a container, not the panel
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// For the end of a city. When an object with a tooltip is disabled, the game hides its tooltip (ToolTipTrigger.OnDisable) with no check,
        /// and at the end of the scene the CanvasGroup of the tooltip can be gone already: a NullReferenceException in the log. Unity writes it
        /// there itself, so a try/catch around our Destroy does not stop it. A tooltip without its group gets one on our canvas, which goes with it.
        /// </summary>
        public static void KeepTooltipAlive(RectTransform host)
        {
            try
            {
                GiveTooltipAGroup(host);
            }
            catch (Exception)
            {
                // Another version of the game: the line in the log at the exit does no harm
            }
        }

        private static void GiveTooltipAGroup(RectTransform host)
        {
            ToolTip tip = ToolTip._;
            if (host == null || ReferenceEquals(tip, null))   // A destroyed tooltip still answers: the game calls it too
            {
                return;
            }

            tooltipGroup ??= typeof(ToolTip).GetField("canvasGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (tooltipGroup == null || (tooltipGroup.GetValue(tip) as CanvasGroup) != null)
            {
                return;
            }

            CanvasGroup group = host.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = host.gameObject.AddComponent<CanvasGroup>();
            }
            tooltipGroup.SetValue(tip, group);
        }

        private static FieldInfo tooltipGroup;

        /// <summary>Moves the game camera to a point in the world, keeping the zoom.</summary>
        public static void MoveTo(float x, float y, float z)
        {
            Metropolis_Camera._?.MoveCameraTo(new Vector3(x, y, z), keepZoom: true);
        }

        /// <summary>The mod's language when the player chose one; null = the game's language. Game names (building
        /// types, services) follow it, so the map and the panel do not mix two languages.</summary>
        public static string NameLanguage;

        private static readonly Dictionary<string, LocData> locData = new();

        /// <summary>
        /// A game text in the mod's language: the game ships every language as a LocData resource with the same key
        /// index (Loc.GetIndexForKey). Falls back to the game's current language. Null when the key has no text.
        /// </summary>
        public static string GameText(string key)
        {
            if (Loc._ == null || string.IsNullOrEmpty(key))
            {
                return null;
            }

            try
            {
                string language = NameLanguage;
                if (!string.IsNullOrEmpty(language) && language != Loc._.Language)
                {
                    if (!locData.TryGetValue(language, out LocData data))
                    {
                        data = Resources.Load<LocData>(language);   // Null for an unknown language: cached too
                        locData[language] = data;
                    }
                    int index = Loc._.GetIndexForKey(key);
                    if (data != null && data.translations != null && index >= 0 && index < data.translations.Length
                        && !string.IsNullOrEmpty(data.translations[index]))
                    {
                        return data.translations[index];
                    }
                }
            }
            catch (Exception)
            {
                // The game's language data changed: the current language is used below.
            }

            string text = Loc._.Text(key);
            return string.IsNullOrEmpty(text) || text == "'" + key + "'" ? null : text;
        }

        /// <summary>The game's own name of a coverage service, e.g. "Elementary School". Falls back to the enum name.</summary>
        public static string NameOf(CoverageService service)
        {
            string fallback = service.ToString();
            ServiceType type = ServiceTypes.ToServiceType(service);
            if (Loc._ == null || EstateUtils.serviceTypeData == null || (int)type >= EstateUtils.serviceTypeData.Length)
            {
                return fallback;
            }

            string key = EstateUtils.serviceTypeData[(int)type].locKey;
            if (string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            return GameText(key) ?? fallback;
        }

        /// <summary>The game's own name of a sub-type chip, e.g. "Recycling Center". Falls back to the enum name.</summary>
        public static string NameOfKind(CityAdvisor.src.Core.Domain.ServiceKind kind)
        {
            ServiceType? type = ServiceTypes.TypeOf(kind);
            if (!type.HasValue)
            {
                return kind.ToString();
            }

            if (Loc._ == null || EstateUtils.serviceTypeData == null || (int)type.Value >= EstateUtils.serviceTypeData.Length)
            {
                return kind.ToString();
            }

            string key = EstateUtils.serviceTypeData[(int)type.Value].locKey;
            if (string.IsNullOrEmpty(key))
            {
                return kind.ToString();
            }

            return GameText(key) ?? kind.ToString();
        }

        /// <summary>The game's budget funding of the estate of a category, 0 to 100. 100 when unknown.</summary>
        public static float FundingOf(Category category)
        {
            try
            {
                EstateType? estate = EstateOf(category);
                return estate.HasValue && Budget._ != null ? Budget._.GetGlobalFunding(estate.Value) : 100f;
            }
            catch (System.Exception)
            {
                return 100f;
            }
        }

        /// <summary>The game's own colour of a category. Null when the game data is not ready.</summary>
        public static Color? ColorOf(Category category)
        {
            EstateType? estate = EstateOf(category);
            if (!estate.HasValue || LotManager._ == null || LotManager._.estateData == null
                || (int)estate.Value >= LotManager._.estateData.Length)
            {
                return null;
            }

            Color color = EstateUtils.GetEstateColor(estate.Value);
            color.a = 1f;
            return color;
        }

        private static EstateType? EstateOf(Category category)
        {
            return category switch
            {
                Category.Education => EstateType.EDU,
                Category.Health => EstateType.HOS,
                Category.Security => EstateType.POL,
                Category.Energy => EstateType.POW,
                Category.Water => EstateType.WAT,
                Category.Waste => EstateType.WAS,
                Category.Nature => EstateType.LEI,
                Category.Transport => EstateType.TRA,
                _ => null,
            };
        }

        /// <summary>True when the game's label font has the three trend arrows, searching its fallbacks too.</summary>
        public static bool HasArrowGlyphs()
        {
            try
            {
                TMPro.TMP_FontAsset font = SGModUIResources._?.label?.font;
                return font != null && font.HasCharacter('↑', true) && font.HasCharacter('↓', true) && font.HasCharacter('→', true);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>The game's money text with cents, e.g. "₼0.50". Falls back to two decimals when the game has none.</summary>
        public static string MoneyCents(float value)
        {
            try
            {
                string text = SG.MetroCents(value);
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
            }
            catch (System.Exception)
            {
                // Fall through to the plain number.
            }
            return value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The game's money text, e.g. "₼1,200". Falls back to a plain number when the game has none.</summary>
        public static string Money(float value)
        {
            try
            {
                string text = SG.MetroDollar(value);
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
            }
            catch (System.Exception)
            {
                // Fall through to the plain number.
            }
            return Mathf.RoundToInt(value).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The game icon of a category. Nature uses the mod's own tree icon.</summary>
        private static bool loggedCategoryIcons;
        private static readonly Dictionary<Sprite, Sprite> glyphs = new();

        /// <summary>
        /// The light figure of a game button sprite, without its dark background: brightness becomes alpha and
        /// the colour is white, so the panel's tint and the marker colour apply as for the other category icons.
        /// Read through a render texture, so the game's texture does not need to be readable. Null-safe; falls back to the source.
        /// </summary>
        public static Sprite GlyphOf(Sprite source)
        {
            if (source == null)
            {
                return null;
            }

            if (glyphs.TryGetValue(source, out Sprite cached))
            {
                return cached;
            }

            Sprite result = source;
            try
            {
                Texture2D src = source.texture;
                Rect r = source.textureRect;
                int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src, rt);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
                copy.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);

                Color32[] pixels = copy.GetPixels32();

                // The plate around the figure: the average colour of the border. Pixels close to it become transparent.
                float br = 0f, bgr = 0f, bb = 0f;
                int border = 0;
                for (int x = 0; x < w; x++)
                {
                    foreach (int y in new[] { 0, h - 1 })
                    {
                        Color32 c = pixels[y * w + x];
                        br += c.r; bgr += c.g; bb += c.b; border++;
                    }
                }
                for (int y = 0; y < h; y++)
                {
                    foreach (int x in new[] { 0, w - 1 })
                    {
                        Color32 c = pixels[y * w + x];
                        br += c.r; bgr += c.g; bb += c.b; border++;
                    }
                }
                Color plate = new Color(br / border / 255f, bgr / border / 255f, bb / border / 255f);

                // Alpha from the distance to the plate; the figure keeps its own alpha and is drawn white (the tint colours it).
                var alpha = new float[pixels.Length];
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        Color32 c = pixels[i];
                        float d = Mathf.Max(Mathf.Abs(c.r / 255f - plate.r), Mathf.Max(Mathf.Abs(c.g / 255f - plate.g), Mathf.Abs(c.b / 255f - plate.b)));
                        alpha[i] = Mathf.SmoothStep(0.10f, 0.28f, d) * (c.a / 255f);
                        if (alpha[i] > 0.25f)
                        {
                            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                        }
                    }
                }

                // Crop to the figure, so it fills its box and is as large as the other icons.
                if (maxX >= 0)
                {
                    int cw = maxX - minX + 1, ch = maxY - minY + 1;
                    var figure = new Color32[cw * ch];
                    for (int y = 0; y < ch; y++)
                    {
                        for (int x = 0; x < cw; x++)
                        {
                            int srcIndex = (y + minY) * w + (x + minX);
                            float a = alpha[srcIndex];
                            // The figure keeps its own strong colour (as energy and water do); only the plate is removed.
                            Color32 own = pixels[srcIndex];
                            figure[y * cw + x] = new Color32(own.r, own.g, own.b, (byte)Mathf.RoundToInt(a * 255f));
                        }
                    }
                    var cropped = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                    cropped.SetPixels32(figure);
                    cropped.Apply();
                    result = Sprite.Create(cropped, new Rect(0, 0, cw, ch), new Vector2(0.5f, 0.5f), source.pixelsPerUnit);
                }

            }
            catch (Exception e)
            {
                Debug.LogWarning("City Advisor: icon figure not read, the game icon is used: " + e.Message);
            }

            glyphs[source] = result;
            return result;
        }

        /// <summary>Folder of the mod's Icons (set by the mod at start). The solid category icons are read from it.</summary>
        public static string IconsFolder;

        private static readonly Dictionary<string, Sprite> solidIcons = new();

        /// <summary>
        /// A solid category icon from the mod's Icons folder (PNG, with mipmaps). Loaded once and cached.
        /// Returns null when the file is missing; the reason is logged once.
        /// </summary>
        private static Sprite SolidIcon(string file)
        {
            if (solidIcons.TryGetValue(file, out Sprite cached))
            {
                return cached;
            }

            string path = IconsFolder == null ? null : Path.Combine(IconsFolder, file);
            Sprite result = null;
            try
            {
                result = path != null && File.Exists(path) ? LoadSmoothSprite(path) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("City Advisor: icon " + file + " not loaded: " + CityAdvisor.src.Core.Robustness.PathScrub.Clean(e.Message, HomeFolder));
            }

            // Only file names in the log (never the player's folders), and only with the developer log on.
            if (Diagnostics)
            {
                Debug.Log("City Advisor: icon source = " + (result != null ? Path.GetFileName(path) : "missing (" + file + ")"));
            }
            solidIcons[file] = result;
            return result;
        }

        /// <summary>
        /// 2.0.0: a sprite with mipmaps. SGModAPI.LoadSprite makes none, so a 128 px icon drawn at 11 to 25 px lost parts of its figure
        /// (the book of the secondary school looked like "89" in the panel).
        /// </summary>
        internal static Sprite LoadSmoothSprite(string path)
        {
            Texture2D texture = SGModAPI.LoadTexture(path);
            if (texture == null)
            {
                return null;
            }

            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.mipMapBias = -0.5f;   // Half a level sharper: without it the small icons look faded
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>The developer log is on ("diagnostics" in settings.json): set by the mod.</summary>
        public static bool Diagnostics { get; set; }

        private static string HomeFolder
        {
            get
            {
                try { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
                catch (Exception) { return null; }
            }
        }

        /// <summary>
        /// The icon of one building (2.0.0): its own PNG by kind (primary, secondary, university, police, fire...),
        /// then the reserve PNG of its category, then the game's icon. A missing file never leaves the marker empty.
        /// </summary>
        public static Sprite IconFor(Category category, ServiceKind kind)
        {
            MainInterface ui = MainInterface._;
            if (!loggedCategoryIcons && ui != null)
            {
                loggedCategoryIcons = true;
                Debug.Log("City Advisor: service icons: one PNG per kind in Icons; a missing file uses the reserve PNG of its category, then the game icon (Energy=powerIcon, Water=waterIcon, Waste=wasteIcon, Nature=UiSprites.Tree, Transport=Census.spriteBus).");
            }
            Sprite own = SolidIcon(IconNames.For(category, kind));
            if (own != null)
            {
                return own;
            }
            string reserve = IconNames.Fallback(category);
            Sprite older = reserve != null ? SolidIcon(reserve) : null;
            return older != null ? older : GameIconOf(category, ui);
        }

        /// <summary>The icon of a category, without a kind (the category's own file, then the reserve, then the game's icon).</summary>
        public static Sprite IconFor(Category category)
        {
            return IconFor(category, ServiceKind.None);
        }

        /// <summary>
        /// The icon of a vehicle on the map and in its card. A fire truck: the fire icon. An ambulance: its own PNG.
        /// The other vehicles: the icon of their category.
        /// </summary>
        public static Sprite VehicleIcon(FleetKind kind)
        {
            if (kind == FleetKind.Fire)
            {
                return IconFor(Category.Security, ServiceKind.Fire);
            }
            if (kind == FleetKind.Ambulance)
            {
                Sprite ambulance = SolidIcon(IconNames.Ambulance);
                if (ambulance != null)
                {
                    return ambulance;
                }
            }
            return IconFor(FleetKinds.CategoryOf(kind));
        }

        /// <summary>The game's own icon of a category: the last choice when the mod's files are missing.</summary>
        private static Sprite GameIconOf(Category category, MainInterface ui)
        {
            return category switch
            {
                Category.Energy => ui?.powerIcon,
                Category.Water => ui?.waterIcon,
                Category.Waste => ui?.wasteIcon,
                Category.Nature => UiSprites.Tree,
                Category.Transport => Census._?.spriteBus,
                _ => null,
            };
        }
    }
}
