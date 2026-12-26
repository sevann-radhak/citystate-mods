using System.Collections.Generic;

namespace CityChallenges.Logic.Tests
{
    /// <summary>
    /// A fake statistics history: one array per variable index. A variable that is not set reads 0.
    /// A set array that is too short throws IndexOutOfRangeException, like the game's array read.
    /// </summary>
    internal sealed class FakeStats
    {
        private readonly Dictionary<int, float[]> _columns = new Dictionary<int, float[]>();

        public FakeStats Set(int variable, params float[] values)
        {
            _columns[variable] = values;
            return this;
        }

        public float Get(int variable, int i)
        {
            float[] column;
            if (!_columns.TryGetValue(variable, out column)) return 0f;
            return column[i];
        }
    }
}
