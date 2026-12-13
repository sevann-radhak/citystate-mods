namespace ServiceFinder.src.Core.Localization
{
    /// <summary>Source of translated texts, looked up by key. The game implements it in the Game layer.</summary>
    public interface ITextSource
    {
        /// <summary>Returns true and the text when the key has a value.</summary>
        bool TryGet(string key, out string text);
    }
}
