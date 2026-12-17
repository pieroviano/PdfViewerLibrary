using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    /// <summary>
    /// Minimal JPEG writer for tests: every 8x8 block carries only a DC coefficient (a flat block), so the expected
    /// pixels are known exactly: sample = dc / 8 + 128 for a quantization step of 1. Supports baseline and progressive
    /// (DC scans only, optionally with a successive-approximation refinement scan), restart intervals, 1/3/4
    /// components, an Adobe APP14 marker and truncation.
    /// </summary>
    internal sealed class TestJpegBuilder
    {
        public int Width = 8;
        public int Height = 8;
        public int Components = 1;
        public bool Progressive;
        public int RestartInterval;
        public int[] ComponentIds = { 1, 2, 3, 4 };
        public int? AdobeTransform;
        public bool WriteEoi = true;
        public bool OmitDqt;

        /// <summary>Writes a JFIF APP0 segment holding only 'JFIF\0' and the version (length 9).</summary>
        public bool ShortJfif;

        /// <summary>Writes 0xFF fill bytes before the DQT marker.</summary>
        public bool FillBytes;

        /// <summary>Height written in the SOF (defaults to Height); 0 together with <see cref="WriteDnl"/> tests DNL.</summary>
        public int? DeclaredHeight;

        /// <summary>Writes a DNL segment with Height after the first scan.</summary>
        public bool WriteDnl;

        /// <summary>Replaces the entropy-coded data of the baseline scan.</summary>
        public byte[] ScanOverride;

        /// <summary>DC coefficient of a block: (component, blockRow, blockCol).</summary>
        public Func<int, int, int, int> Dc = (c, r, col) => 0;

        /// <summary>Number of leading bytes of the entropy-coded data to keep (-1 for all).</summary>
        public int KeepScanBytes = -1;

        /// <summary>For progressive images: 1 adds a refinement scan for the lowest DC bit.</summary>
        public int SuccessiveBit;

        private sealed class BitWriter
        {
            private readonly List<byte> _bytes = new List<byte>();
            private int _cur, _n;

            public void Write(int value, int bits)
            {
                for (int i = bits - 1; i >= 0; i--)
                {
                    _cur = (_cur << 1) | ((value >> i) & 1);
                    if (++_n == 8) Emit();
                }
            }

            private void Emit()
            {
                _bytes.Add((byte)_cur);
                if (_cur == 0xff) _bytes.Add(0);
                _cur = 0;
                _n = 0;
            }

            public void AlignWithOnes()
            {
                while (_n != 0) Write(1, 1);
            }

            public void Marker(int b)
            {
                AlignWithOnes();
                _bytes.Add(0xff);
                _bytes.Add((byte)b);
            }

            public byte[] ToArray() { return _bytes.ToArray(); }
        }

        private static void U16(List<byte> o, int v)
        {
            o.Add((byte)(v >> 8));
            o.Add((byte)v);
        }

        private static int Category(int diff)
        {
            int a = Math.Abs(diff), n = 0;
            while (a != 0)
            {
                n++;
                a >>= 1;
            }
            return n;
        }

        public byte[] Build()
        {
            var o = new List<byte> { 0xff, 0xd8 };
            if (AdobeTransform.HasValue)
            {
                o.AddRange(new byte[] { 0xff, 0xee, 0, 14, (byte)'A', (byte)'d', (byte)'o', (byte)'b', (byte)'e', 0, 100, 0, 0, 0, 0, (byte)AdobeTransform.Value });
            }
            if (ShortJfif) o.AddRange(new byte[] { 0xff, 0xe0, 0, 9, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1 });
            if (FillBytes) o.AddRange(new byte[] { 0xff, 0xff, 0xff });
            // DQT: table 0, all ones.
            if (!OmitDqt)
            {
                o.AddRange(new byte[] { 0xff, 0xdb, 0, 67, 0 });
                for (int i = 0; i < 64; i++) o.Add(1);
            }
            // SOF
            o.AddRange(new byte[] { 0xff, Progressive ? (byte)0xc2 : (byte)0xc0 });
            U16(o, 8 + 3 * Components);
            o.Add(8);
            U16(o, DeclaredHeight ?? Height);
            U16(o, Width);
            o.Add((byte)Components);
            for (int c = 0; c < Components; c++)
            {
                o.Add((byte)ComponentIds[c]);
                o.Add(0x11);
                o.Add(0);
            }
            // DHT: DC table with the categories 0..11 as 4-bit codes, AC table with only EOB as the 1-bit code 0.
            o.AddRange(new byte[] { 0xff, 0xc4 });
            U16(o, 2 + 17 + 12);
            o.Add(0x00);
            for (int i = 1; i <= 16; i++) o.Add((byte)(i == 4 ? 12 : 0));
            for (int i = 0; i < 12; i++) o.Add((byte)i);
            o.AddRange(new byte[] { 0xff, 0xc4 });
            U16(o, 2 + 17 + 1);
            o.Add(0x10);
            for (int i = 1; i <= 16; i++) o.Add((byte)(i == 1 ? 1 : 0));
            o.Add(0);
            if (RestartInterval > 0)
            {
                o.AddRange(new byte[] { 0xff, 0xdd, 0, 4 });
                U16(o, RestartInterval);
            }

            if (!Progressive)
            {
                WriteScan(o, 0, 63, 0, 0, false);
            }
            else
            {
                WriteScan(o, 0, 0, 0, SuccessiveBit, false);
                if (SuccessiveBit > 0) WriteScan(o, 0, 0, SuccessiveBit, SuccessiveBit - 1, true);
            }
            if (WriteDnl)
            {
                o.AddRange(new byte[] { 0xff, 0xdc, 0, 4 });
                U16(o, Height);
            }
            if (WriteEoi)
            {
                o.Add(0xff);
                o.Add(0xd9);
            }
            return o.ToArray();
        }

        private void WriteScan(List<byte> o, int ss, int se, int ah, int al, bool refine)
        {
            o.AddRange(new byte[] { 0xff, 0xda });
            U16(o, 6 + 2 * Components);
            o.Add((byte)Components);
            for (int c = 0; c < Components; c++)
            {
                o.Add((byte)ComponentIds[c]);
                o.Add(0x00);
            }
            o.Add((byte)ss);
            o.Add((byte)se);
            o.Add((byte)((ah << 4) | al));

            int blocksPerLine = (Width + 7) / 8, blocksPerColumn = (Height + 7) / 8;
            int total = blocksPerLine * blocksPerColumn;
            var w = new BitWriter();
            var pred = new int[Components];
            int rst = 0;
            for (int mcu = 0; mcu < total; mcu++)
            {
                if (RestartInterval > 0 && mcu > 0 && mcu % RestartInterval == 0)
                {
                    w.Marker(0xd0 + (rst++ & 7));
                    Array.Clear(pred, 0, pred.Length);
                }
                for (int c = 0; c < Components; c++)
                {
                    int dc = Dc(c, mcu / blocksPerLine, mcu % blocksPerLine);
                    if (refine)
                    {
                        w.Write((dc >> al) & 1, 1);
                        continue;
                    }
                    int value = Progressive ? dc >> al : dc;
                    int diff = value - pred[c];
                    pred[c] = value;
                    int cat = Category(diff);
                    w.Write(cat, 4);
                    if (cat > 0) w.Write(diff < 0 ? diff - 1 : diff, cat);
                    if (!Progressive) w.Write(0, 1); // EOB
                }
            }
            w.AlignWithOnes();
            byte[] scan = ScanOverride ?? w.ToArray();
            int keep = KeepScanBytes >= 0 && !refine ? Math.Min(KeepScanBytes, scan.Length) : scan.Length;
            for (int i = 0; i < keep; i++) o.Add(scan[i]);
        }
    }
}
