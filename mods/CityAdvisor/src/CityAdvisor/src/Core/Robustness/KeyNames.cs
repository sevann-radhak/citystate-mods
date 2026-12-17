namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>Short names of keys for texts: "Alpha6" is "6".</summary>
    public static class KeyNames
    {
        public static string Short(string keyCode)
        {
            if (string.IsNullOrEmpty(keyCode) || keyCode == "None")
            {
                return "—";
            }
            if (keyCode.Length == 6 && keyCode.StartsWith("Alpha") && char.IsDigit(keyCode[5]))
            {
                return keyCode.Substring(5);
            }
            if (keyCode.Length == 7 && keyCode.StartsWith("Keypad") && char.IsDigit(keyCode[6]))
            {
                return "Num " + keyCode[6];
            }
            return keyCode;
        }
    }
}
