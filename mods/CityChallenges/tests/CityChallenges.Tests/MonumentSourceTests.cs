using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// The game calls the Unity messages of a MonoBehaviour by their names. A method with one of these names and parameters
    /// gives an error in the game, so the source of src/Game is checked for it.
    /// </summary>
    public class MonumentSourceTests
    {
        private static readonly string[] MessageNames = { "Start", "Update", "Awake", "OnEnable", "OnDisable", "OnDestroy", "LateUpdate" };

        [Fact]
        public void No_monobehaviour_of_the_game_folder_has_a_unity_message_with_parameters()
        {
            string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "..", "src", "CityChallenges", "src", "Game"));
            Assert.True(Directory.Exists(folder), "Source folder not found: " + folder);

            var problems = new System.Collections.Generic.List<string>();
            foreach (string file in Directory.GetFiles(folder, "*.cs"))
            {
                string text = File.ReadAllText(file);
                if (!text.Contains(": MonoBehaviour") && !text.Contains(": UnityEngine.MonoBehaviour")) continue;
                foreach (string line in File.ReadAllLines(file))
                {
                    string trimmed = line.Trim();
                    foreach (string name in MessageNames)
                    {
                        if (trimmed.Contains(" " + name + "(") && !trimmed.Contains(" " + name + "()") && !trimmed.StartsWith("//")
                            && !trimmed.Contains("StartCoroutine") && !trimmed.Contains("= ") && !trimmed.Contains("return "))
                        {
                            problems.Add(Path.GetFileName(file) + ": " + trimmed);
                        }
                    }
                }
            }
            Assert.True(problems.Count == 0, string.Join("; ", problems));
        }

        private static string ThisFile([CallerFilePath] string path = "")
        {
            return path;
        }
    }
}
