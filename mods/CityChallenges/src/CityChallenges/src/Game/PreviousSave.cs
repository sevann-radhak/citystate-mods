using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// Finds the medal file of the previous save, the one the game copies from when it saves the city.
    /// Never throws.
    /// </summary>
    internal static class PreviousSave
    {
        private const string DataManagerType = "DataManager, Assembly-CSharp";
        private const string ActiveFolderField = "activeSaveFolder";

        /// <summary>The mod folder given to the last OnLoadData. Used only when the game's save folder cannot be read.</summary>
        private static string loadedModFolder;

        /// <summary>True when the medal file of the loaded city could not be opened.</summary>
        private static bool loadFailed;

        /// <summary>Remembers the mod folder of the city that was loaded. Called from OnLoadData.</summary>
        /// <param name="couldNotOpen">True when the medal file in that folder could not be opened.</param>
        internal static void Remember(string modFolder, bool couldNotOpen)
        {
            loadedModFolder = modFolder;
            loadFailed = couldNotOpen;
        }

        /// <summary>
        /// The medal file of the loaded city when it could not be opened at load, else null.
        /// Every save of the session may copy it, also after a save that got no file.
        /// </summary>
        internal static string LoadedFileAfterFailedLoad()
        {
            if (!loadFailed || string.IsNullOrEmpty(loadedModFolder)) return null;
            return Path.Combine(loadedModFolder, CitySave.FileName);
        }

        /// <summary>Forgets the remembered folder. Called when the scene unloads.</summary>
        internal static void Forget()
        {
            loadedModFolder = null;
            loadFailed = false;
        }

        /// <summary>
        /// The path of the previous medal file, or null when there is none.
        /// The game's save folder is read at save time. If that read fails, the folder of the last load is used.
        /// </summary>
        /// <param name="modId">The mod id, the name of the mod's folder in the save.</param>
        /// <param name="problem">Why the game's save folder could not be read. Null when it was read.</param>
        internal static string FindFile(string modId, out string problem)
        {
            problem = null;
            try
            {
                string file;
                string activeFolder;
                string readError;
                if (TryReadActiveFolder(out activeFolder, out readError))
                {
                    // The game read the same folder it copies from. Nothing there means no previous file: no fallback.
                    if (string.IsNullOrEmpty(activeFolder)) return null;
                    file = Path.Combine(activeFolder, "core", "mods", modId, CitySave.FileName);
                }
                else
                {
                    problem = "the game's save folder could not be read (" + readError + ")";
                    if (string.IsNullOrEmpty(loadedModFolder)) return null;
                    // OnLoadData gives the mod folder itself: the medal file is directly inside it.
                    file = Path.Combine(loadedModFolder, CitySave.FileName);
                }
                return File.Exists(file) ? file : null;
            }
            catch (Exception error)
            {
                problem = "the previous medal file could not be looked up (" + error.GetType().Name + ")";
                return null;
            }
        }

        /// <summary>
        /// Reads the private save folder field of the game's data manager. Returns false when the read fails.
        /// Kept apart and not inlined, so a missing game member only fails this read.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryReadActiveFolder(out string folder, out string problem)
        {
            folder = null;
            problem = null;
            try
            {
                Type dataManagerType = Type.GetType(DataManagerType);
                if (dataManagerType == null)
                {
                    problem = "the type " + DataManagerType + " is missing";
                    return false;
                }

                FieldInfo instanceField = dataManagerType.GetField("_", BindingFlags.Public | BindingFlags.Static);
                object manager = instanceField == null ? null : instanceField.GetValue(null);
                if (manager == null)
                {
                    problem = "there is no data manager";
                    return false;
                }

                FieldInfo field = dataManagerType.GetField(ActiveFolderField, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null)
                {
                    problem = "the field " + ActiveFolderField + " is missing";
                    return false;
                }

                folder = field.GetValue(manager) as string;
                return true;
            }
            catch (Exception error)
            {
                folder = null;
                problem = error.GetType().Name;
                return false;
            }
        }
    }
}
