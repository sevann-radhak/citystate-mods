using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CityChallenges.Logic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace CityChallenges.Game
{
    /// <summary>
    /// The life sets: extra things around a finished monument or landmark (plants, stalls, flags, lamps, animals), in their
    /// own files on top of the model. All sets share the pictures of Wonders/Life. No files: no set, and nothing changes.
    /// </summary>
    internal static class WonderLife
    {
        internal const string Id = "life";
        internal const string Mid = "life.gz.txt";
        internal const string Close = "life_close.gz.txt";
        internal const string Birds = "life_birds.gz.txt";
        internal const string Glow = "life_glow.gz.txt";
        private const string GlowId = "life-glow";
        private const string NoLightsFile = "no-lights.txt";
        private const string PowerFile = "light-power.txt";
        private const float GlowStrength = 4f;
        private static readonly Color GlowColour = new Color(1f, 0.72f, 0.42f);
        private static bool glowMissing;
        private const string SpotsFile = "life_spots.txt";

        private static readonly Dictionary<string, LifeSpots> spots = new Dictionary<string, LifeSpots>();
        private static readonly LifeSpots none = new LifeSpots();

        /// <summary>The folder of the shared pictures, beside the folder of a monument.</summary>
        internal static string PicturesFolder(string folder)
        {
            return Path.Combine(Path.GetDirectoryName(folder), "Life");
        }

        /// <summary>
        /// The material of the lamp glow: unlit, with its own light. Made once for a city. Null when the game has no such
        /// shader: then there is no glow and one line is logged.
        /// </summary>
        internal static MonumentPictures GlowPictures()
        {
            MonumentPictures glow = WonderModel.PicturesOf(GlowId);
            if (glow.Stone != null) return glow;
            if (glowMissing) return null;
            ModLog.Try("Lamp glow", () =>
            {
                Shader shader = Shader.Find("HDRP/Unlit");
                if (shader == null) return;
                var material = new Material(shader) { name = "CC lamp glow" };
                material.SetColor("_UnlitColor", GlowColour);
                material.SetColor("_EmissiveColor", GlowColour * GlowStrength);
                material.SetFloat("_EmissiveExposureWeight", 0f);
                HDMaterial.ValidateMaterial(material);
                glow.Stone = material;
                glow.Owned.Add(material);
            });
            if (glow.Stone != null) return glow;
            glowMissing = true;
            ModLog.Warning("City Challenges: the lamp glow of the life sets is off in this version of the game.");
            return null;
        }

        private static float ReadPower(string file)
        {
            float power;
            if (!File.Exists(file)) return WonderFire.DefaultFloodPower;
            bool read = float.TryParse(File.ReadAllText(file).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out power);
            return read ? Mathf.Clamp(power, 0f, 20f) : WonderFire.DefaultFloodPower;
        }

        internal static bool Present(string folder)
        {
            if (folder == null) return false;
            string pictures = PicturesFolder(folder);
            return File.Exists(Path.Combine(folder, Mid)) && File.Exists(Path.Combine(folder, Close))
                && File.Exists(Path.Combine(pictures, BakedFiles.Albedo)) && File.Exists(Path.Combine(pictures, BakedFiles.Mask));
        }

        /// <summary>The lamps, fires and seats of a monument's set. Read once; empty without a set.</summary>
        internal static LifeSpots SpotsOf(string folder)
        {
            if (!Present(folder)) return none;
            LifeSpots found;
            WonderFire.NoLifeLights = File.Exists(Path.Combine(PicturesFolder(folder), NoLightsFile));
            if (spots.TryGetValue(folder, out found)) return found;
            ModLog.Try("Flood power", () => WonderFire.FloodPower = ReadPower(Path.Combine(PicturesFolder(folder), PowerFile)));
            found = none;
            ModLog.Try("Life spots", () =>
            {
                string file = Path.Combine(folder, SpotsFile);
                if (File.Exists(file)) found = LifeSpots.Parse(File.ReadAllText(file));
            });
            spots[folder] = found;
            return found;
        }
    }

    /// <summary>Shows the lamp glow in the evening and at night, when the lamps of the work are on.</summary>
    internal sealed class LampGlow : MonoBehaviour
    {
        private ShownModel model;
        private List<Renderer> parts;
        private bool shows;

        internal void Set(ShownModel of, List<Renderer> glow)
        {
            model = of;
            parts = glow;
        }

        private void Update()
        {
            if (parts == null || Sun._ == null) return;
            bool on = model.LampsOn && WonderDusk.Of(Sun._.hour, Sun._.maxHour) >= 0.01f;
            if (on == shows) return;
            shows = on;
            foreach (Renderer part in parts)
            {
                if (part != null) part.gameObject.SetActive(on);
            }
        }
    }

    /// <summary>Turns the birds of a life set around their point. It stands still when the game is paused.</summary>
    internal sealed class BirdFlight : MonoBehaviour
    {
        internal float Speed;

        private void Update()
        {
            transform.Rotate(0f, Speed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
