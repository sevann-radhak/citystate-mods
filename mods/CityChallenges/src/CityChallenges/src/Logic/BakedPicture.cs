using System;

namespace CityChallenges.Logic
{
    /// <summary>
    /// The baked pictures of a monument: compressed blocks of all the mip levels, largest first, rows bottom to top.
    /// The file is gzip with no header. The length of the unpacked data is fixed by the size and the format.
    /// No Unity types.
    /// </summary>
    public static class BakedPicture
    {
        /// <summary>The size of the albedo picture (DXT1, sRGB).</summary>
        public const int AlbedoSize = 2048;
        /// <summary>The size of the mask picture (DXT5, linear).</summary>
        public const int MaskSize = 1024;
        /// <summary>The size of the foot picture (DXT1, sRGB, repeats).</summary>
        public const int FootSize = 512;

        /// <summary>Bytes of one 4 x 4 block.</summary>
        public const int Dxt1Block = 8;
        public const int Dxt5Block = 16;

        /// <summary>
        /// The unpacked length of a picture with all its mip levels: each level has one block for each 4 x 4 part of it
        /// (at least one), down to 1 x 1.
        /// </summary>
        public static long ExpectedBytes(int size, bool dxt5)
        {
            if (size < 1) throw new ArgumentOutOfRangeException("size");
            long total = 0;
            int level = size;
            while (true)
            {
                long side = Math.Max(1, (level + 3) / 4);
                total += side * side * (dxt5 ? Dxt5Block : Dxt1Block);
                if (level == 1) break;
                level /= 2;
            }
            return total;
        }
    }
}
