using System.Collections.Generic;
using FireDepartment.Core;
using FireDepartment.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FireDepartment.UI
{
    /// <summary>A flame above each burning building, at any distance. Red: the building will be lost. Amber: the crew arrives in time.</summary>
    internal sealed class FireIcons
    {
        private static readonly Color OutlineColor = new Color(0f, 0f, 0f, 0.8f);

        private readonly OverlayCanvas canvas;
        private readonly Vector2 size = MainInterface._.alertIconPrefab.rectTransform.rect.size;
        private readonly List<Icon> icons = new List<Icon>();

        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        /// <summary>True when the first screen part under the pointer is a fire icon: no window or button is above it.</summary>
        internal static bool UnderPointer()
        {
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, Hits);
            return Hits.Count > 0 && Hits[0].gameObject.GetComponent<Mark>() != null;
        }

        internal FireIcons(OverlayCanvas canvas)
        {
            this.canvas = canvas;
        }

        /// <summary>Each frame, after the camera has moved.</summary>
        internal void Update(List<ActiveFire> fires)
        {
            Camera camera = Metropolis_Camera.cam;
            int frame = Time.frameCount;
            for (int i = 0; i < fires.Count; i++)
            {
                if (fires[i].Level == FireLevel.Small) continue; // smoke is enough
                Icon icon = IconOf(fires[i]);
                icon.Frame = frame;
                Place(icon, camera);
            }
            foreach (Icon icon in icons)
            {
                if (icon.Fire != null && icon.Frame != frame) icon.Release();
            }
        }

        private Icon IconOf(ActiveFire fire)
        {
            Icon free = null;
            foreach (Icon icon in icons)
            {
                if (icon.Fire == fire) return icon;
                if (free == null && icon.Fire == null) free = icon;
            }
            free ??= Add();
            free.Take(fire);
            return free;
        }

        private Icon Add()
        {
            var host = new GameObject("Fire icon", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Mark));
            host.transform.SetParent(canvas.Root, false);

            Image image = host.GetComponent<Image>();
            image.sprite = Sprites.Fire;
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = size;
            host.GetComponent<Outline>().effectColor = OutlineColor;
            Button button = host.GetComponent<Button>();
            button.transition = Selectable.Transition.None;

            var icon = new Icon(image);
            button.onClick.AddListener(() => CameraJump.To(icon.Fire.X, icon.Fire.Z));
            icons.Add(icon);
            return icon;
        }

        private void Place(Icon icon, Camera camera)
        {
            ActiveFire fire = icon.Fire;
            LotUnit lot = City.Lot(fire.LotIndex);
            if (lot != null && VPIGBuildingManager.TryGetBuildingBounds(lot, out Bounds building)) icon.Roof = building.max.y;
            else if (float.IsNaN(icon.Roof)) icon.Roof = SGModEdit.GroundHeight(new Vector3(fire.X, 0f, fire.Z)); // the building is gone, or never seen

            Vector3 screen = camera.WorldToScreenPoint(new Vector3(fire.X, icon.Roof + MainInterface._.alertHeight, fire.Z));
            bool visible = screen.z > 0f;
            if (icon.Image.enabled != visible) icon.Image.enabled = visible;
            if (visible) icon.Image.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
        }

        /// <summary>Says that an object is a fire icon.</summary>
        private sealed class Mark : MonoBehaviour
        {
        }

        private sealed class Icon
        {
            internal Icon(Image image)
            {
                Image = image;
            }

            internal Image Image { get; }

            internal ActiveFire Fire { get; private set; }

            /// <summary>Height of the roof. The last known one, because the building can be gone.</summary>
            internal float Roof { get; set; } = float.NaN;

            internal int Frame { get; set; }

            internal void Take(ActiveFire fire)
            {
                Fire = fire;
                Roof = float.NaN;
                Image.color = fire.WillBeSaved ? ColorManager._.lightGoldSG : ColorManager._.lightRedSG;
            }

            internal void Release()
            {
                Fire = null;
                Image.enabled = false;
            }
        }
    }
}
