using UnityEngine;

// Hello World mod for Citystate Metropolis.
// Own namespace: the game's types are global, a same-named type would confuse error reports.
namespace HelloSevann
{
    // The game finds this class (the only public class deriving from SGCodeMod) and creates it at launch.
    public class HelloSevannMod : SGCodeMod
    {
        const string Message = "Hello World, I'm Sevann";

        // Once per launch, before any scene.
        public override void OnLoad()
        {
            Log(Message + " (OnLoad: mod loaded)");
        }

        // The city runs (new city or loaded save).
        public override void OnCityReady(bool loadedFromSave)
        {
            Log(Message + " (OnCityReady, loadedFromSave=" + loadedFromSave + ")");

            // 1) Short message at the cursor.
            SGModAPI.Notify(Message);

            // 2) A small game-style window (draggable, close button, Escape closes it).
            SGModUIResources kit = SGModUIResources._;
            kit.CreateWindow("Hello Sevann", 1000, 300, out RectTransform content);
            kit.CreateLabel(content, Message, 0, 0, 900, 64);
        }
    }
}
