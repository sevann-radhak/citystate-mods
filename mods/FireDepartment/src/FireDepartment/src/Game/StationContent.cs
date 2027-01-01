using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FireDepartment.Game
{
    /// <summary>
    /// The game has a fire service without buildings. This class adds what is missing: building styles, presets of the lot
    /// designer, a button in the Services menu and values of the estate. Each part is a copy from the police station.
    /// </summary>
    internal static class StationContent
    {
        /// <summary>
        /// Buildings that one worker protects. The game has 500: one worker is then enough for a small city, so staff, budget
        /// and the size of the station have no effect.
        /// </summary>
        private const float BuildingsPerWorker = 30f;

        private const float BadgeSize = 46f; // the button is 104 wide
        private const string ServicesMenu = "SubRight/Services/";
        private const string NameKey = "firsta"; // text of the game: "Fire Station"

        // They live for the whole session, because the next city uses them again.
        private static readonly List<Set> Styles = new List<Set>();
        private static Sprite badge, hover, picture; // of the menu button
        private const float PictureInset = 6f; // the frame of the button stays to be seen

        /// <summary>True when the fire stations come from the game or from another mod. This mod then adds no content.</summary>
        internal static bool Official { get; private set; }

        /// <summary>True when the game can build and load fire stations in this scene, see <see cref="GuardRules.GameStations"/>.</summary>
        internal static bool Ready { get; private set; }

        /// <summary>Why the stations are not ready in this scene, for the log. Null when they are ready or nothing was tried.</summary>
        internal static string NotReadyReason { get; private set; }

        // Why the last try to add our styles failed. Null after a good one.
        private static string familyError;

        /// <summary>True when the game has its own fire stations in this scene.</summary>
        internal static bool GameStations { get; private set; }

        /// <summary>True when the styles of the fire stations come from this mod.</summary>
        internal static bool StylesAreOurs => Family != null && Array.Exists(Family.lod0Sets, set => StationIds.IsOurs(set.contentID));

        /// <summary>Place of our own brick building in the list of styles, -1 when it cannot be used.</summary>
        internal static int BrickIndex { get; private set; } = -1;

        // The fire family that AddFamily made. Another source has its own family, which is not this one.
        private static BuildingSets ownFamily;

        /// <summary>Icon of the station on the maps of the game.</summary>
        internal static Sprite Icon { get; private set; }

        private static BuildingSets Family => FamilyOf(ServiceType.Fire, Assets._.allBuildingSets);

        private static BuildingSets FamilyOf(ServiceType service, BuildingSets[] families) => Array.Find(families, f => f != null && f.service == service);

        // ---------- styles ----------

        /// <summary>Adds the building styles. The game reads the list of families one time for each scene.</summary>
        internal static void AddFamily(Assets assets)
        {
            try
            {
                MakeFamily(assets);
                familyError = null;
            }
            catch (Exception ex)
            {
                familyError = StationReport.Short(ex); // the log writes the same error once: the warning of each later load needs it too
                throw;
            }
        }

        private static void MakeFamily(Assets assets)
        {
            BuildingSets[] families = assets.allBuildingSets;
            if (!Patches.SavesProtected || FamilyOf(ServiceType.Fire, families) != null) return;

            BuildingSets police = FamilyOf(ServiceType.Police, families)
                ?? throw new InvalidOperationException("the game has no style of a police station to copy");
            CopyStyles(Array.FindAll(police.lod0Sets, set => string.IsNullOrEmpty(set.contentID))); // no styles of other mods

            // The brick building is the last style: the others keep their places.
            var near = new List<Set>(Styles);
            Set[] far = police.lod1Sets; // same order as the styles
            BrickIndex = -1;
            if (Patches.OwnBuildingReady && StationBlocks.Load(Styles[0]))
            {
                BrickIndex = near.Count;
                near.Add(StationBlocks.Near);
                far = new Set[near.Count];
                if (police.lod1Sets != null) Array.Copy(police.lod1Sets, far, Math.Min(police.lod1Sets.Length, BrickIndex));
                if (assets.lod1Atlas != null) far[BrickIndex] = StationBlocks.Far; // the game stops at a far set without this material
            }

            ownFamily = new BuildingSets
            {
                estate = EstateType.FIR,
                service = ServiceType.Fire,
                height = police.height,
                lod0Sets = near.ToArray(),
                lod1Sets = far,
                weathering = police.weathering,
            };
            Array.Resize(ref families, families.Length + 1);
            families[families.Length - 1] = ownFamily;
            assets.allBuildingSets = families;
        }

        private static void CopyStyles(Set[] source)
        {
            if (Styles.Count == source.Length && !Styles.Exists(style => style == null)) return;
            Styles.Clear();
            for (int i = 0; i < source.Length; i++)
            {
                Set copy = Object.Instantiate(source[i]);
                copy.contentID = StationIds.StyleId(i);
                copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
                Styles.Add(copy);
            }
        }

        /// <summary>
        /// The style of a new station: our own building, or the first police copy when the player or an error turned it off.
        /// The game takes one at random. A station that is there keeps its style: the game chooses only for new buildings.
        /// </summary>
        internal static void PickStyle(LotData lot)
        {
            if (!StationIds.IsFireLot(lot.service, lot.estate) || !StylesAreOurs) return;
            int style = BrickIndex >= 0 && Settings.Current.brickStation ? BrickIndex : 0;
            lot.set[0] = (byte)style;
            lot.buildingSetID = SGModBuilding.GetID(Family, style);
        }

        // ---------- menu and values ----------

        /// <summary>The scene is ready and no city is loaded.</summary>
        internal static void SceneReady(string modFolder)
        {
            Ready = false;
            folder = modFolder;
            partsAdded = false;
            Prepare();
            AddParts();
        }

        private static string folder;
        private static bool partsAdded; // in this scene

        // The names, the icons, the presets and the button. Only when the stations are ready, so perhaps later than the start of the scene.
        private static void AddParts()
        {
            if (!Ready || Official || partsAdded) return;
            if (Icon == null) Icon = SGModAPI.LoadSprite(Path.Combine(folder, "Images", "station.png"));
            for (int i = 0; i < Styles.Count; i++) Styles[i].name = Loc._.Text(NameKey) + " " + (i + 1);
            if (BrickIndex >= 0) StationBlocks.Near.name = Loc._.Text(NameKey) + " " + (BrickIndex + 1);
            if (badge == null) badge = SGModAPI.LoadSprite(Path.Combine(folder, "Images", "badge.png"));
            if (hover == null) hover = SGModAPI.LoadSprite(Path.Combine(folder, "Images", "fire.png"));
            if (picture == null) picture = SGModAPI.LoadSprite(Path.Combine(folder, "Images", "button.png"));
            AddPresets();
            if (MenuButton(ServiceType.Fire) == null) AddButton(); // last: without a preset the lot designer uses the preset of another service
            partsAdded = true;
        }

        /// <summary>
        /// Makes the stations ready: our styles are in this scene and the fire service has its values. Called at the start of the
        /// scene, and again just before the lots of a save are built when the first try failed: some parts of the game can be late.
        /// An error is not thrown, it is the <see cref="NotReadyReason"/>.
        /// </summary>
        internal static void Prepare()
        {
            if (Ready) return;
            Official = false;
            GameStations = false;
            NotReadyReason = null;
            try
            {
                NotReadyReason = WhatIsMissing();
                if (NotReadyReason != null) return;
                Official = Family != ownFamily;
                GameStations = GuardRules.GameStations(Official, Array.Exists(Family.lod0Sets, set => set != null && string.IsNullOrEmpty(set.contentID)));
                if (!Official) CompleteEstate();
                Ready = true;
            }
            catch (Exception ex)
            {
                NotReadyReason = "the values of the fire service could not be set, " + StationReport.Short(ex);
                ModLog.Error("Values of the fire service", ex);
            }
        }

        // Null: nothing is missing. Styles that are not there cannot come later in the same scene: the game has read its list.
        private static string WhatIsMissing()
        {
            if (!Patches.NumbersRight) return "the game has other numbers for police and fire"; // the family may be of another service
            if (Assets._ == null) return "the game has no building styles in this scene";
            if (Family != null) return null;
            if (!Patches.SavesProtected) return "the protection of the saves is off, one of its changes in the game failed";
            return "the styles of the fire stations are not in this scene, " + (familyError ?? "the game did not ask for them");
        }

        /// <summary>A city is loaded: its save has its own list of estates.</summary>
        internal static void CityReady()
        {
            Prepare(); // a new city has no save: this is its second try
            if (!Ready) return;
            World._.estateManager.Get(EstateType.FIR).rci = RCI.S;
            AddParts();
        }

        // Empty values come from the police.
        private static void CompleteEstate()
        {
            if (FailuresForTest > 0)
            {
                FailuresForTest--;
                throw new InvalidOperationException("a failure for a test");
            }
            // A part that is not there yet gets its name in the log: the next report of a player then says which one.
            Need(LotManager._ != null && LotManager._.estateData != null, "the building types");
            Need(EstateUtils.serviceTypeData != null, "the service types");
            Need(PropsLibrary._ != null, "the signs");
            EstateData police = LotManager._.estateData[(int)EstateType.POL];
            EstateData fire = LotManager._.estateData[(int)EstateType.FIR];
            foreach (FieldInfo field in typeof(EstateData).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object empty = field.FieldType.IsValueType ? Activator.CreateInstance(field.FieldType) : null;
                if (Equals(field.GetValue(fire), empty)) field.SetValue(fire, field.GetValue(police));
            }
            fire.Type = EstateType.FIR;
            fire.rci = RCI.S;
            EstateUtils.serviceTypeData[(int)ServiceType.Fire].capacityPerWorker = BuildingsPerWorker;

            PropsLibrary signs = PropsLibrary._;
            if (signs.Fire == null) signs.Fire = signs.Police; // the game cannot build a station without a sign
        }

        private static void Need(bool there, string part)
        {
            if (!there) throw new InvalidOperationException("the game does not have " + part + " yet");
        }

        /// <summary>For tests only: how many of the next tries to get ready fail. 1: the start of the scene. 3: the whole load of a city.</summary>
        internal static int FailuresForTest;

        private static void AddPresets()
        {
            List<LotDesignerPreset> presets = Object.FindObjectOfType<LotDesigner>(true).servicePresets;
            string fire = ServiceType.Fire.ToString(), police = ServiceType.Police.ToString();
            if (presets.Exists(preset => preset.presetName == fire)) return;
            foreach (LotDesignerPreset preset in presets.FindAll(preset => preset.presetName == police))
            {
                LotDesignerPreset copy = Object.Instantiate(preset);
                copy.name = copy.presetName = fire;
                presets.Add(copy);
            }
        }

        private static void AddButton()
        {
            Transform police = MenuButton(ServiceType.Police);
            Transform button = Object.Instantiate(police, police.parent);
            button.name = ServiceType.Fire.ToString(); // the lot designer reads the service from the name
            button.SetSiblingIndex(police.GetSiblingIndex() + 1);
            foreach (SelectorFrame frame in button.GetComponentsInChildren<SelectorFrame>(true)) Object.Destroy(frame.gameObject);
            button.GetComponent<ToolTipTrigger>().locKey = NameKey;

            // The symbol that the game shows under the mouse: the copy has the shield of the police.
            HoverIcon symbol = button.GetComponentInChildren<HoverIcon>(true);
            if (symbol != null && symbol.icon is Image image) image.sprite = hover;

            // The menu has no layout: the buttons at the right of the police make room.
            float step = MenuButton(ServiceType.HighSchool).localPosition.x - MenuButton(ServiceType.Elementary).localPosition.x;
            float left = police.localPosition.x;
            foreach (Button other in police.parent.GetComponentsInChildren<Button>(true))
            {
                if (other.transform.localPosition.x > left || other.transform == button) other.transform.localPosition += Vector3.right * step;
            }

            // The buttons show buildings: ours covers the one of the police. The badge stays, also when the picture is missing.
            Rect size = ((RectTransform)button).rect;
            float width = size.width;
            if (picture != null)
            {
                Image own = SGModUIResources._.CreateImage(button, picture, PictureInset, PictureInset, width - 2f * PictureInset, size.height - 2f * PictureInset);
                // Below the symbol that the game shows under the mouse.
                Transform over = symbol == null || symbol.icon == null ? null : symbol.icon.transform;
                while (over != null && over.parent != button) over = over.parent;
                if (over != null) own.transform.SetSiblingIndex(over.GetSiblingIndex());
            }
            SGModUIResources._.CreateImage(button, badge, width - BadgeSize, 0f, BadgeSize, BadgeSize);
        }

        private static Transform MenuButton(ServiceType service) => Tutorial._.transform.Find(ServicesMenu + service);

        /// <summary>True when our fire button is in the Services menu.</summary>
        internal static bool HasOwnButton => MenuButton(ServiceType.Fire) != null;

        /// <summary>
        /// Each time the Services menu opens: when another mod put a button where ours is, ours moves to the right end of the row.
        /// The step is the one that AddButton used. A button of another mod is never moved.
        /// </summary>
        internal static void CheckMenuPlaces()
        {
            Transform ours = MenuButton(ServiceType.Fire);
            Transform police = MenuButton(ServiceType.Police);
            if (ours == null || police == null || !Ready) return;
            float step = MenuButton(ServiceType.HighSchool).localPosition.x - MenuButton(ServiceType.Elementary).localPosition.x;
            var others = new List<Transform>();
            var places = new List<float>();
            for (int i = 0; i < ours.parent.childCount; i++)
            {
                Transform child = ours.parent.GetChild(i);
                if (child == ours || child.GetComponent<Button>() == null) continue;
                others.Add(child);
                places.Add(child.localPosition.x);
            }
            Transform shared = others.Find(other => ServiceMenu.Overlaps(other.localPosition.x, other.localPosition.y,
                ours.localPosition.x, ours.localPosition.y, step));
            if (shared == null) return;
            float x = ServiceMenu.FreePlaceRight(places, step);
            ours.localPosition = new Vector3(x, ours.localPosition.y, ours.localPosition.z);
            ModLog.Warning("The fire button shared its place with the button " + shared.name + " in the Services menu. The fire button moved to the right end of the row.");
        }
    }
}
