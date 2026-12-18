// Original code for PdfViewerLibrary.Engine, the C# PDF engine: the images of a page as the replaced engine's image extraction
// numbers them (see Export/EXPORTS.md): one entry per image drawing operation of the evaluated page, in content order, so an
// image drawn twice is listed twice and the images of form XObjects are included.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
#if !ENGINE_NO_GDI
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
#endif
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Images;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>The images drawn by a page: a snapshot taken from its operator list.</summary>
    public sealed class PageImageList
    {
        private sealed class Entry
        {
            public ImageData Image;
            public ImageMaskData Mask;
            public byte[] MaskData;
            public int Width, Height;
            public FxCrop Crop;
        }

        private struct FxCrop
        {
            public int X, Y, W, H;
            public bool Active;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        private PageImageList()
        {
        }

        /// <summary>The number of image drawings of the page.</summary>
        public int Count
        {
            get { return _entries.Count; }
        }

        /// <summary>The distinct image objects, by index of their first drawing (for writing each image once).</summary>
        public int[] DistinctIndexes()
        {
            List<int> result = new List<int>();
            HashSet<object> seen = new HashSet<object>(new ReferenceComparer());
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                object key = (object)e.Image ?? (object)e.Mask ?? e.MaskData;
                if (key == null || e.Crop.Active || seen.Add(key)) result.Add(i);
            }
            return result.ToArray();
        }

        /// <summary>The pixel size of an image, or an empty size when it could not be decoded.</summary>
        public Size GetSize(int index)
        {
            if (index < 0 || index >= _entries.Count) return Size.Empty;
            Entry e = _entries[index];
            if (e.Image == null && e.MaskData == null) return Size.Empty;
            return e.Crop.Active ? new Size(e.Crop.W, e.Crop.H) : new Size(e.Width, e.Height);
        }

#if !ENGINE_NO_GDI
        /// <summary>
        /// The image at the index as a bitmap of its own pixels: 8 bit gray (indexed) for a 1 bit gray image or a mask (a painted
        /// mask pixel is black), otherwise 24 bit RGB (alpha and soft masks are not applied). Null when the index is out of range or
        /// the image could not be decoded. The caller disposes the bitmap.
        /// </summary>
        public Bitmap GetImage(int index)
        {
            RawImageData raw = GetImageData(index);
            return raw == null ? null : ToBitmap(raw);
        }
#endif

        /// <summary>
        /// The image at the index as raw pixels of its own: Gray8 (255 for a set bit, as the bitmap of GetImage)
        /// for a 1 bit gray image or a mask, otherwise Rgb24 (alpha and soft masks are not applied). Null when the index is out of
        /// range or the image could not be decoded.
        /// </summary>
        public RawImageData GetImageData(int index)
        {
            if (index < 0 || index >= _entries.Count) return null;
            Entry e = _entries[index];
            if (e.Image != null) return Convert(e.Image, e.Crop);
            if (e.MaskData != null) return ConvertGray1(e.MaskData, e.Width, e.Height, e.Crop);
            return null;
        }

        /// <summary>Evaluates the page and lists its image drawings; the page's decoded objects are released afterwards.</summary>
        public static PageImageList Load(Page page)
        {
            if (page == null) throw new ArgumentNullException("page");
            PageImageList result = new PageImageList();
            try
            {
                OperatorList list = page.GetOperatorList();
                result.Collect(list, page.Objects);
            }
            finally
            {
                page.CleanupObjects();
            }
            return result;
        }

        private void Collect(OperatorList list, EvaluatorObjects objects)
        {
            int count = Math.Min(list.FnArray.Count, list.ArgsArray.Count);
            for (int i = 0; i < count; i++)
            {
                object[] a = list.ArgsArray[i] ?? new object[0];
                switch (list.FnArray[i])
                {
                    case Ops.PaintImageXObject:
                    {
                        ImageData image = null;
                        string id = a.Length > 0 ? a[0] as string : null;
                        if (id != null) objects.Images.TryGetValue(id, out image);
                        AddImage(image);
                        break;
                    }
                    case Ops.PaintInlineImageXObject:
                        AddImage(a.Length > 0 ? a[0] as ImageData : null);
                        break;
                    case Ops.PaintImageMaskXObject:
                        AddMask(a.Length > 0 ? a[0] as ImageMaskData : null);
                        break;
                    case Ops.PaintImageXObjectRepeat:
                    {
                        ImageData image = null;
                        string id = a.Length > 0 ? a[0] as string : null;
                        if (id != null) objects.Images.TryGetValue(id, out image);
                        int n = Positions(a, 3);
                        for (int k = 0; k < n; k++) AddImage(image);
                        break;
                    }
                    case Ops.PaintImageMaskXObjectRepeat:
                    {
                        ImageMaskData mask = a.Length > 0 ? a[0] as ImageMaskData : null;
                        int n = Positions(a, 5);
                        for (int k = 0; k < n; k++) AddMask(mask);
                        break;
                    }
                    case Ops.PaintInlineImageXObjectGroup:
                    {
                        ImageData atlas = a.Length > 0 ? a[0] as ImageData : null;
                        IList map = a.Length > 1 ? a[1] as IList : null;
                        if (map == null) break;
                        foreach (object o in map)
                        {
                            InlineImageGroupItem item = o as InlineImageGroupItem;
                            if (item == null) continue;
                            Entry e = NewEntry(atlas);
                            e.Crop = new FxCrop { X = item.X, Y = item.Y, W = item.W, H = item.H, Active = true };
                            _entries.Add(e);
                        }
                        break;
                    }
                    case Ops.PaintImageMaskXObjectGroup:
                    {
                        IList items = a.Length > 0 ? a[0] as IList : null;
                        if (items == null) break;
                        foreach (object o in items)
                        {
                            ImageMaskGroupItem item = o as ImageMaskGroupItem;
                            if (item == null) continue;
                            _entries.Add(new Entry { MaskData = item.Data, Width = item.Width, Height = item.Height });
                        }
                        break;
                    }
                    case Ops.PaintSolidColorImageMask:
                        _entries.Add(new Entry { MaskData = new byte[] { 0 }, Width = 1, Height = 1 });
                        break;
                }
            }
        }

        private static int Positions(object[] a, int index)
        {
            double[] positions = a.Length > index ? Rendering.Canvas.CanvasUtil.ToDoubles(a[index]) : null;
            return positions == null ? 0 : positions.Length / 2;
        }

        private static Entry NewEntry(ImageData image)
        {
            return new Entry { Image = image, Width = image != null ? image.Width : 0, Height = image != null ? image.Height : 0 };
        }

        private void AddImage(ImageData image)
        {
            _entries.Add(NewEntry(image));
        }

        private void AddMask(ImageMaskData mask)
        {
            if (mask == null)
            {
                _entries.Add(new Entry());
            }
            else if (mask.IsSingleOpaquePixel)
            {
                _entries.Add(new Entry { MaskData = new byte[] { 0 }, Width = 1, Height = 1, Mask = mask });
            }
            else
            {
                _entries.Add(new Entry { MaskData = mask.Data, Width = mask.Width, Height = mask.Height, Mask = mask });
            }
        }

        private static RawImageData Convert(ImageData image, FxCrop crop)
        {
            int w = image.Width, h = image.Height;
            if (w <= 0 || h <= 0 || image.Data == null) return null;
            if (image.Kind == ImageKind.Grayscale1Bpp) return ConvertGray1(image.Data, w, h, crop);
            int bytes = image.Kind == ImageKind.Rgba32Bpp ? 4 : image.Kind == ImageKind.Rgb24Bpp ? 3 : 0;
            if (bytes == 0 || image.Data.Length < (long)w * h * bytes) return null;
            int x0 = 0, y0 = 0, cw = w, ch = h;
            if (crop.Active)
            {
                x0 = Math.Max(0, crop.X);
                y0 = Math.Max(0, crop.Y);
                cw = Math.Min(w - x0, crop.W);
                ch = Math.Min(h - y0, crop.H);
                if (cw <= 0 || ch <= 0) return null;
            }
            byte[] result = new byte[cw * ch * 3];
            for (int y = 0; y < ch; y++)
            {
                int s = ((y0 + y) * w + x0) * bytes;
                int d = y * cw * 3;
                for (int x = 0; x < cw; x++, s += bytes, d += 3)
                {
                    result[d] = image.Data[s];
                    result[d + 1] = image.Data[s + 1];
                    result[d + 2] = image.Data[s + 2];
                }
            }
            return new RawImageData(cw, ch, cw * 3, RawImageFormat.Rgb24, result);
        }

        private static RawImageData ConvertGray1(byte[] data, int w, int h, FxCrop crop)
        {
            int rowBytes = (w + 7) >> 3;
            if (w <= 0 || h <= 0 || data == null || data.Length < (long)rowBytes * h) return null;
            int x0 = 0, y0 = 0, cw = w, ch = h;
            if (crop.Active)
            {
                x0 = Math.Max(0, crop.X);
                y0 = Math.Max(0, crop.Y);
                cw = Math.Min(w - x0, crop.W);
                ch = Math.Min(h - y0, crop.H);
                if (cw <= 0 || ch <= 0) return null;
            }
            byte[] result = new byte[cw * ch];
            for (int y = 0; y < ch; y++)
            {
                for (int x = 0; x < cw; x++)
                {
                    int sx = x0 + x;
                    result[y * cw + x] = (data[(y0 + y) * rowBytes + (sx >> 3)] & (0x80 >> (sx & 7))) != 0 ? (byte)255 : (byte)0;
                }
            }
            return new RawImageData(cw, ch, cw, RawImageFormat.Gray8, result);
        }

#if !ENGINE_NO_GDI
        private static Bitmap ToBitmap(RawImageData raw)
        {
            int cw = raw.Width, ch = raw.Height;
            if (raw.Format == RawImageFormat.Gray8)
            {
                Bitmap gray = new Bitmap(cw, ch, PixelFormat.Format8bppIndexed);
                ColorPalette palette = gray.Palette;
                for (int i = 0; i < palette.Entries.Length; i++) palette.Entries[i] = System.Drawing.Color.FromArgb(i, i, i);
                gray.Palette = palette;
                BitmapData bits = gray.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
                try
                {
                    byte[] row = new byte[cw];
                    for (int y = 0; y < ch; y++)
                    {
                        Buffer.BlockCopy(raw.Data, y * raw.Stride, row, 0, cw);
                        Marshal.Copy(row, 0, new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row.Length);
                    }
                }
                finally
                {
                    gray.UnlockBits(bits);
                }
                return gray;
            }
            Bitmap bitmap = new Bitmap(cw, ch, PixelFormat.Format24bppRgb);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] row = new byte[cw * 3];
                for (int y = 0; y < ch; y++)
                {
                    int s = y * raw.Stride;
                    for (int x = 0, d = 0; x < cw; x++, s += 3, d += 3)
                    {
                        row[d] = raw.Data[s + 2];
                        row[d + 1] = raw.Data[s + 1];
                        row[d + 2] = raw.Data[s];
                    }
                    Marshal.Copy(row, 0, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row.Length);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }
#endif

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }
    }
}
