namespace CityChallenges.Tests
{
    /// <summary>
    /// The values of the Great Pyramid that the owner has not approved yet. They live in one place only: the catalog row
    /// in Challenges/wonders.json. Tests read them from here, so a change of a value is made in two files, not in every test.
    /// </summary>
    internal static class PyramidValues
    {
        /// <summary>Months of tax income that the Pyramid costs (the price rule's months).</summary>
        public const int PriceMonths = 6;

        /// <summary>The least price of the Pyramid.</summary>
        public const int MinPrice = 250000;

        /// <summary>The months from the start to the start of stages 2 to 5.</summary>
        public static readonly int[] StageMonths = { 2, 5, 8, 12 };
    }
}
