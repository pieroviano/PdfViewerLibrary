// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Tag trees (B.10.2) and the coefficient bit modeling of the tier-1 decoder (Section D).
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Filters
{
    internal static class JpxMath
    {
        // core_utils.js log2: ceil(log2(x)), 0 for x <= 0.
        public static int Log2(int x)
        {
            if (x <= 0)
            {
                return 0;
            }
            int n = 0;
            long p = 1;
            while (p < x)
            {
                p <<= 1;
                n++;
            }
            return n;
        }
    }

    // Section B.10.2 Tag trees
    internal sealed class JpxTagTree
    {
        private const int Undefined = -1;

        private sealed class Level
        {
            public int Width, Height;
            public int[] Items;
            public int Index;
        }

        private readonly List<Level> _levels = new List<Level>();
        private int _currentLevel;

        public JpxTagTree(int width, int height)
        {
            int levelsLength = JpxMath.Log2(Math.Max(width, height)) + 1;
            for (int i = 0; i < levelsLength; i++)
            {
                var items = new int[width * height];
                for (int k = 0; k < items.Length; k++)
                {
                    items[k] = Undefined;
                }
                _levels.Add(new Level { Width = width, Height = height, Items = items });
                width = (width + 1) / 2;
                height = (height + 1) / 2;
            }
        }

        public int Value { get; private set; }

        public void Reset(int i, int j)
        {
            int currentLevel = 0, value = 0;
            Level level;
            while (currentLevel < _levels.Count)
            {
                level = _levels[currentLevel];
                int index = i + j * level.Width;
                if (level.Items[index] != Undefined)
                {
                    value = level.Items[index];
                    break;
                }
                level.Index = index;
                i >>= 1;
                j >>= 1;
                currentLevel++;
            }
            currentLevel--;
            if (currentLevel < 0)
            {
                throw new JpxException("Invalid tag tree");
            }
            level = _levels[currentLevel];
            level.Items[level.Index] = value;
            _currentLevel = currentLevel;
        }

        public void IncrementValue()
        {
            Level level = _levels[_currentLevel];
            level.Items[level.Index]++;
        }

        public bool NextLevel()
        {
            int currentLevel = _currentLevel;
            Level level = _levels[currentLevel];
            int value = level.Items[level.Index];
            currentLevel--;
            if (currentLevel < 0)
            {
                Value = value;
                return false;
            }

            _currentLevel = currentLevel;
            level = _levels[currentLevel];
            level.Items[level.Index] = value;
            return true;
        }
    }

    internal sealed class JpxInclusionTree
    {
        private sealed class Level
        {
            public int Width, Height;
            public byte[] Items;
            public int Index;
        }

        private readonly List<Level> _levels = new List<Level>();
        private int _currentLevel;

        public JpxInclusionTree(int width, int height, int defaultValue)
        {
            int levelsLength = JpxMath.Log2(Math.Max(width, height)) + 1;
            for (int i = 0; i < levelsLength; i++)
            {
                var items = new byte[width * height];
                for (int j = 0; j < items.Length; j++)
                {
                    items[j] = unchecked((byte)defaultValue);
                }
                _levels.Add(new Level { Width = width, Height = height, Items = items });

                width = (width + 1) / 2;
                height = (height + 1) / 2;
            }
        }

        public bool Reset(int i, int j, int stopValue)
        {
            int currentLevel = 0;
            while (currentLevel < _levels.Count)
            {
                Level level = _levels[currentLevel];
                int index = i + j * level.Width;
                level.Index = index;
                int value = level.Items[index];

                if (value == 0xff)
                {
                    break;
                }

                if (value > stopValue)
                {
                    _currentLevel = currentLevel;
                    // already know about this one, propagating the value to top levels
                    PropagateValues();
                    return false;
                }

                i >>= 1;
                j >>= 1;
                currentLevel++;
            }
            _currentLevel = currentLevel - 1;
            return true;
        }

        public void IncrementValue(int stopValue)
        {
            Level level = _levels[_currentLevel];
            level.Items[level.Index] = unchecked((byte)(stopValue + 1));
            PropagateValues();
        }

        private void PropagateValues()
        {
            int levelIndex = _currentLevel;
            Level level = _levels[levelIndex];
            byte currentValue = level.Items[level.Index];
            while (--levelIndex >= 0)
            {
                level = _levels[levelIndex];
                level.Items[level.Index] = currentValue;
            }
        }

        public bool NextLevel()
        {
            int currentLevel = _currentLevel;
            Level level = _levels[currentLevel];
            byte value = level.Items[level.Index];
            level.Items[level.Index] = 0xff;
            currentLevel--;
            if (currentLevel < 0)
            {
                return false;
            }

            _currentLevel = currentLevel;
            level = _levels[currentLevel];
            level.Items[level.Index] = value;
            return true;
        }
    }

    // Section D. Coefficient bit modeling
    internal sealed class JpxBitModel
    {
        public const int UniformContext = 17;
        public const int RunlengthContext = 18;

        // Table D-1
        // The index is binary presentation: 0dddvvhh, ddd - sum of Di (0..4),
        // vv - sum of Vi (0..2), and hh - sum of Hi (0..2)
        private static readonly byte[] LLAndLHContextsLabel =
        {
            0, 5, 8, 0, 3, 7, 8, 0, 4, 7, 8, 0, 0, 0, 0, 0, 1, 6, 8, 0, 3, 7, 8, 0, 4,
            7, 8, 0, 0, 0, 0, 0, 2, 6, 8, 0, 3, 7, 8, 0, 4, 7, 8, 0, 0, 0, 0, 0, 2, 6,
            8, 0, 3, 7, 8, 0, 4, 7, 8, 0, 0, 0, 0, 0, 2, 6, 8, 0, 3, 7, 8, 0, 4, 7, 8,
        };

        private static readonly byte[] HLContextLabel =
        {
            0, 3, 4, 0, 5, 7, 7, 0, 8, 8, 8, 0, 0, 0, 0, 0, 1, 3, 4, 0, 6, 7, 7, 0, 8,
            8, 8, 0, 0, 0, 0, 0, 2, 3, 4, 0, 6, 7, 7, 0, 8, 8, 8, 0, 0, 0, 0, 0, 2, 3,
            4, 0, 6, 7, 7, 0, 8, 8, 8, 0, 0, 0, 0, 0, 2, 3, 4, 0, 6, 7, 7, 0, 8, 8, 8,
        };

        private static readonly byte[] HHContextLabel =
        {
            0, 1, 2, 0, 1, 2, 2, 0, 2, 2, 2, 0, 0, 0, 0, 0, 3, 4, 5, 0, 4, 5, 5, 0, 5,
            5, 5, 0, 0, 0, 0, 0, 6, 7, 7, 0, 7, 7, 7, 0, 7, 7, 7, 0, 0, 0, 0, 0, 8, 8,
            8, 0, 8, 8, 8, 0, 8, 8, 8, 0, 0, 0, 0, 0, 8, 8, 8, 0, 8, 8, 8, 0, 8, 8, 8,
        };

        private readonly int _width, _height;
        private readonly byte[] _contextLabelTable;
        private readonly byte[] _neighborsSignificance;
        private readonly byte[] _coefficentsSign;
        // Uint8Array/Uint16Array/Uint32Array in pdf.js depending on mb: the mask reproduces the wrap-around.
        private readonly uint[] _coefficentsMagnitude;
        private readonly uint _magnitudeMask;
        private readonly byte[] _processingFlags;
        private readonly byte[] _bitsDecoded;
        private byte[] _contexts;
        private ArithmeticDecoder _decoder;

        public JpxBitModel(int width, int height, string subband, int zeroBitPlanes, int mb)
        {
            _width = width;
            _height = height;

            if (subband == "HH")
            {
                _contextLabelTable = HHContextLabel;
            }
            else if (subband == "HL")
            {
                _contextLabelTable = HLContextLabel;
            }
            else
            {
                _contextLabelTable = LLAndLHContextsLabel;
            }

            int coefficientCount = width * height;

            // coefficients outside the encoding region treated as insignificant
            // add border state cells for significanceState
            _neighborsSignificance = new byte[coefficientCount];
            _coefficentsSign = new byte[coefficientCount];
            _coefficentsMagnitude = new uint[coefficientCount];
            _magnitudeMask = mb > 14 ? uint.MaxValue : mb > 6 ? 0xffffu : 0xffu;
            _processingFlags = new byte[coefficientCount];

            var bitsDecoded = new byte[coefficientCount];
            if (zeroBitPlanes != 0)
            {
                byte z = unchecked((byte)zeroBitPlanes);
                for (int i = 0; i < coefficientCount; i++)
                {
                    bitsDecoded[i] = z;
                }
            }
            _bitsDecoded = bitsDecoded;

            Reset();
        }

        public byte[] CoefficentsSign { get { return _coefficentsSign; } }
        public uint[] CoefficentsMagnitude { get { return _coefficentsMagnitude; } }
        public byte[] BitsDecoded { get { return _bitsDecoded; } }

        public void SetDecoder(ArithmeticDecoder decoder)
        {
            _decoder = decoder;
        }

        public void Reset()
        {
            // We have 17 contexts that are accessed via context labels,
            // plus the uniform and runlength context.
            _contexts = new byte[19];

            // Contexts are packed into 1 byte:
            // highest 7 bits carry the index, lowest bit carries mps
            _contexts[0] = (4 << 1) | 0;
            _contexts[UniformContext] = (46 << 1) | 0;
            _contexts[RunlengthContext] = (3 << 1) | 0;
        }

        private void SetNeighborsSignificance(int row, int column, int index)
        {
            byte[] neighborsSignificance = _neighborsSignificance;
            int width = _width, height = _height;
            bool left = column > 0;
            bool right = column + 1 < width;
            int i;

            unchecked
            {
                if (row > 0)
                {
                    i = index - width;
                    if (left)
                    {
                        neighborsSignificance[i - 1] += 0x10;
                    }
                    if (right)
                    {
                        neighborsSignificance[i + 1] += 0x10;
                    }
                    neighborsSignificance[i] += 0x04;
                }

                if (row + 1 < height)
                {
                    i = index + width;
                    if (left)
                    {
                        neighborsSignificance[i - 1] += 0x10;
                    }
                    if (right)
                    {
                        neighborsSignificance[i + 1] += 0x10;
                    }
                    neighborsSignificance[i] += 0x04;
                }

                if (left)
                {
                    neighborsSignificance[index - 1] += 0x01;
                }
                if (right)
                {
                    neighborsSignificance[index + 1] += 0x01;
                }
                neighborsSignificance[index] |= 0x80;
            }
        }

        public void RunSignificancePropagationPass()
        {
            ArithmeticDecoder decoder = _decoder;
            int width = _width, height = _height;
            uint[] coefficentsMagnitude = _coefficentsMagnitude;
            byte[] coefficentsSign = _coefficentsSign;
            byte[] neighborsSignificance = _neighborsSignificance;
            byte[] processingFlags = _processingFlags;
            byte[] contexts = _contexts;
            byte[] labels = _contextLabelTable;
            byte[] bitsDecoded = _bitsDecoded;
            const int processedInverseMask = ~1;
            const int processedMask = 1;
            const int firstMagnitudeBitMask = 2;

            unchecked
            {
                for (int i0 = 0; i0 < height; i0 += 4)
                {
                    for (int j = 0; j < width; j++)
                    {
                        int index = i0 * width + j;
                        for (int i1 = 0; i1 < 4; i1++, index += width)
                        {
                            int i = i0 + i1;
                            if (i >= height)
                            {
                                break;
                            }
                            // clear processed flag first
                            processingFlags[index] &= (byte)processedInverseMask;

                            if (coefficentsMagnitude[index] != 0 || neighborsSignificance[index] == 0)
                            {
                                continue;
                            }

                            // Corrupt data can make a neighbour count exceed the table (JS reads undefined there): use the zero label.
                            int neighbors = neighborsSignificance[index];
                            int contextLabel = neighbors < labels.Length ? labels[neighbors] : 0;
                            int decision = decoder.ReadBit(contexts, contextLabel);
                            if (decision != 0)
                            {
                                int sign = DecodeSignBit(i, j, index);
                                coefficentsSign[index] = (byte)sign;
                                coefficentsMagnitude[index] = 1;
                                SetNeighborsSignificance(i, j, index);
                                processingFlags[index] |= firstMagnitudeBitMask;
                            }
                            bitsDecoded[index]++;
                            processingFlags[index] |= processedMask;
                        }
                    }
                }
            }
        }

        private int DecodeSignBit(int row, int column, int index)
        {
            int width = _width, height = _height;
            uint[] coefficentsMagnitude = _coefficentsMagnitude;
            byte[] coefficentsSign = _coefficentsSign;
            int contribution, sign0, sign1;
            bool significance1;
            int contextLabel, decoded;

            // calculate horizontal contribution
            significance1 = column > 0 && coefficentsMagnitude[index - 1] != 0;
            if (column + 1 < width && coefficentsMagnitude[index + 1] != 0)
            {
                sign1 = coefficentsSign[index + 1];
                if (significance1)
                {
                    sign0 = coefficentsSign[index - 1];
                    contribution = 1 - sign1 - sign0;
                }
                else
                {
                    contribution = 1 - sign1 - sign1;
                }
            }
            else if (significance1)
            {
                sign0 = coefficentsSign[index - 1];
                contribution = 1 - sign0 - sign0;
            }
            else
            {
                contribution = 0;
            }
            int horizontalContribution = 3 * contribution;

            // calculate vertical contribution and combine with the horizontal
            significance1 = row > 0 && coefficentsMagnitude[index - width] != 0;
            if (row + 1 < height && coefficentsMagnitude[index + width] != 0)
            {
                sign1 = coefficentsSign[index + width];
                if (significance1)
                {
                    sign0 = coefficentsSign[index - width];
                    contribution = 1 - sign1 - sign0 + horizontalContribution;
                }
                else
                {
                    contribution = 1 - sign1 - sign1 + horizontalContribution;
                }
            }
            else if (significance1)
            {
                sign0 = coefficentsSign[index - width];
                contribution = 1 - sign0 - sign0 + horizontalContribution;
            }
            else
            {
                contribution = horizontalContribution;
            }

            if (contribution >= 0)
            {
                contextLabel = 9 + contribution;
                decoded = _decoder.ReadBit(_contexts, contextLabel);
            }
            else
            {
                contextLabel = 9 - contribution;
                decoded = _decoder.ReadBit(_contexts, contextLabel) ^ 1;
            }
            return decoded;
        }

        public void RunMagnitudeRefinementPass()
        {
            ArithmeticDecoder decoder = _decoder;
            int width = _width, height = _height;
            uint[] coefficentsMagnitude = _coefficentsMagnitude;
            byte[] neighborsSignificance = _neighborsSignificance;
            byte[] contexts = _contexts;
            byte[] bitsDecoded = _bitsDecoded;
            byte[] processingFlags = _processingFlags;
            uint magnitudeMask = _magnitudeMask;
            const int processedMask = 1;
            const int firstMagnitudeBitMask = 2;
            int length = width * height;
            int width4 = width * 4;

            unchecked
            {
                for (int index0 = 0, indexNext; index0 < length; index0 = indexNext)
                {
                    indexNext = Math.Min(length, index0 + width4);
                    for (int j = 0; j < width; j++)
                    {
                        for (int index = index0 + j; index < indexNext; index += width)
                        {
                            // significant but not those that have just become
                            if (coefficentsMagnitude[index] == 0 || (processingFlags[index] & processedMask) != 0)
                            {
                                continue;
                            }

                            int contextLabel = 16;
                            if ((processingFlags[index] & firstMagnitudeBitMask) != 0)
                            {
                                processingFlags[index] ^= firstMagnitudeBitMask;
                                // first refinement
                                int significance = neighborsSignificance[index] & 127;
                                contextLabel = significance == 0 ? 15 : 14;
                            }

                            int bit = decoder.ReadBit(contexts, contextLabel);
                            coefficentsMagnitude[index] = ((coefficentsMagnitude[index] << 1) | (uint)bit) & magnitudeMask;
                            bitsDecoded[index]++;
                            processingFlags[index] |= processedMask;
                        }
                    }
                }
            }
        }

        public void RunCleanupPass()
        {
            ArithmeticDecoder decoder = _decoder;
            int width = _width, height = _height;
            byte[] neighborsSignificance = _neighborsSignificance;
            uint[] coefficentsMagnitude = _coefficentsMagnitude;
            byte[] coefficentsSign = _coefficentsSign;
            byte[] contexts = _contexts;
            byte[] labels = _contextLabelTable;
            byte[] bitsDecoded = _bitsDecoded;
            byte[] processingFlags = _processingFlags;
            const int processedMask = 1;
            const int firstMagnitudeBitMask = 2;
            int oneRowDown = width;
            int twoRowsDown = width * 2;
            int threeRowsDown = width * 3;
            int iNext;
            unchecked
            {
                for (int i0 = 0; i0 < height; i0 = iNext)
                {
                    iNext = Math.Min(i0 + 4, height);
                    int indexBase = i0 * width;
                    bool checkAllEmpty = i0 + 3 < height;
                    for (int j = 0; j < width; j++)
                    {
                        int index0 = indexBase + j;
                        // using the property: labels[neighborsSignificance[index]] === 0
                        // when neighborsSignificance[index] === 0
                        bool allEmpty =
                            checkAllEmpty &&
                            processingFlags[index0] == 0 &&
                            processingFlags[index0 + oneRowDown] == 0 &&
                            processingFlags[index0 + twoRowsDown] == 0 &&
                            processingFlags[index0 + threeRowsDown] == 0 &&
                            neighborsSignificance[index0] == 0 &&
                            neighborsSignificance[index0 + oneRowDown] == 0 &&
                            neighborsSignificance[index0 + twoRowsDown] == 0 &&
                            neighborsSignificance[index0 + threeRowsDown] == 0;
                        int i1 = 0, index = index0;
                        int i = i0, sign;
                        if (allEmpty)
                        {
                            int hasSignificantCoefficent = decoder.ReadBit(contexts, RunlengthContext);
                            if (hasSignificantCoefficent == 0)
                            {
                                bitsDecoded[index0]++;
                                bitsDecoded[index0 + oneRowDown]++;
                                bitsDecoded[index0 + twoRowsDown]++;
                                bitsDecoded[index0 + threeRowsDown]++;
                                continue; // next column
                            }
                            i1 = (decoder.ReadBit(contexts, UniformContext) << 1) | decoder.ReadBit(contexts, UniformContext);
                            if (i1 != 0)
                            {
                                i = i0 + i1;
                                index += i1 * width;
                            }

                            sign = DecodeSignBit(i, j, index);
                            coefficentsSign[index] = (byte)sign;
                            coefficentsMagnitude[index] = 1;
                            SetNeighborsSignificance(i, j, index);
                            processingFlags[index] |= firstMagnitudeBitMask;

                            index = index0;
                            for (int i2 = i0; i2 <= i; i2++, index += width)
                            {
                                bitsDecoded[index]++;
                            }

                            i1++;
                        }
                        for (i = i0 + i1; i < iNext; i++, index += width)
                        {
                            if (coefficentsMagnitude[index] != 0 || (processingFlags[index] & processedMask) != 0)
                            {
                                continue;
                            }

                            // Corrupt data can make a neighbour count exceed the table (JS reads undefined there): use the zero label.
                            int neighbors = neighborsSignificance[index];
                            int contextLabel = neighbors < labels.Length ? labels[neighbors] : 0;
                            int decision = decoder.ReadBit(contexts, contextLabel);
                            if (decision == 1)
                            {
                                sign = DecodeSignBit(i, j, index);
                                coefficentsSign[index] = (byte)sign;
                                coefficentsMagnitude[index] = 1;
                                SetNeighborsSignificance(i, j, index);
                                processingFlags[index] |= firstMagnitudeBitMask;
                            }
                            bitsDecoded[index]++;
                        }
                    }
                }
            }
        }

        public void CheckSegmentationSymbol()
        {
            ArithmeticDecoder decoder = _decoder;
            byte[] contexts = _contexts;
            int symbol =
                (decoder.ReadBit(contexts, UniformContext) << 3) |
                (decoder.ReadBit(contexts, UniformContext) << 2) |
                (decoder.ReadBit(contexts, UniformContext) << 1) |
                decoder.ReadBit(contexts, UniformContext);
            if (symbol != 0xa)
            {
                throw new JpxException("Invalid segmentation symbol");
            }
        }
    }
}
