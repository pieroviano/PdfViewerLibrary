// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code (not a port): draws glyphs from the FreeType 2.4.3
// port (hinted outlines, scan-converted bitmaps from a cache) instead of AGG outlines. Fill-only text is composited from
// glyph bitmaps like PDFium's DrawNormalText does with FreeType bitmaps; stroke, clip and pattern fills use the hinted
// outline as a path, so they agree with the filled glyphs.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Autofit;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    public sealed partial class CanvasGraphics
    {
        private sealed class FaceHolder
        {
            public FtFontFace Face;
        }

        private static readonly ConditionalWeakTable<Font, FaceHolder> EmbeddedFaces = new ConditionalWeakTable<Font, FaceHolder>();
        private static readonly ConditionalWeakTable<SubstituteFont, FaceHolder> SubstituteFaces = new ConditionalWeakTable<SubstituteFont, FaceHolder>();

        private GlyphHintingOptions HintingOptions
        {
            get
            {
                GlyphHintingOptions h = _services.GlyphHinting;
                return h != null && h.Enabled ? h : null;
            }
        }

        private static FtFontFace EmbeddedFace(Font font)
        {
            FaceHolder holder;
            lock (EmbeddedFaces)
            {
                if (EmbeddedFaces.TryGetValue(font, out holder)) return holder.Face;
                holder = new FaceHolder();
                EmbeddedFaces.Add(font, holder);
            }
            byte[] data = font.Data;
            if (data == null) return null;
            Func<IAfFace> af;
            if (font.DataFormat == FontDataFormat.Cff)
            {
                af = delegate
                {
                    var cff = new CFFFont(new Core.Stream(data), new FontProperties());
                    return EngineAfFace.FromCff(font.Renderer, cff.Cff);
                };
            }
            else
            {
                af = delegate { return EngineAfFace.FromSfnt(data); };
            }
            if (font.Type1Raw != null) holder.Face = FtFontFace.OpenType1(font.Type1Raw, font.Type1GlyphNames, af);
            if (holder.Face == null) holder.Face = FtFontFace.Open(data, font.DataFormat, af);
            return holder.Face;
        }

        private static FtFontFace SubstituteFace(SubstituteFont sub)
        {
            FaceHolder holder;
            lock (SubstituteFaces)
            {
                if (SubstituteFaces.TryGetValue(sub, out holder)) return holder.Face;
                holder = new FaceHolder();
                SubstituteFaces.Add(sub, holder);
            }
            if (sub.IsSystem)
            {
                holder.Face = FtFontFace.Open(sub.Data, FontDataFormat.TrueType, delegate { return sub.Sfnt; });
                return holder.Face;
            }
            holder.Face = FtFontFace.Open(sub.Data, FontDataFormat.Cff, delegate
            {
                var cff = new CFFFont(new Core.Stream(sub.Data), new FontProperties());
                return EngineAfFace.FromCff(sub.Renderer, cff.Cff);
            });
            return holder.Face;
        }

        private static FtHintMode HintModeOf(GlyphHintingOptions h, Font font)
        {
            switch (font.DataFormat)
            {
                case FontDataFormat.TrueType: return h.TrueType;
                case FontDataFormat.OpenTypeCff: return h.OpenTypeCff;
                default:
                    return font.Subtype == "Type1C" || font.Subtype == "CIDFontType0C" ? h.Cff : h.Type1;
            }
        }

        /// <summary>Quantises a pen coordinate: the whole pixel and the 26.6 fraction below it.</summary>
        private static void Quantize(double v, int steps, GlyphOriginMode mode, out int whole, out int frac26)
        {
            if (steps < 1) steps = 1;
            if (steps > 64) steps = 64;
            double s = v * steps;
            long q = (long)Math.Floor(mode == GlyphOriginMode.Round ? s + 0.5 : s + 1e-7);
            long w = q >= 0 ? q / steps : -((-q + steps - 1) / steps);
            whole = (int)w;
            frac26 = (int)Math.Round((q - w * steps) * 64.0 / steps);
        }

        /// <summary>
        /// Draws one glyph through the FreeType port. gm maps em units to device pixels (glyph matrix, origin included).
        /// Returns false when the glyph cannot be drawn this way (the caller draws the plain outline).
        /// </summary>
        private bool TryPaintHinted(FtFontFace face, FtHintMode hint, int glyphId, double[] gm, bool fill, bool stroke,
            bool addToPath, double lineWidth, double fontSize, bool substitute, bool system = false)
        {
            GlyphHintingOptions h = HintingOptions;
            if (h == null || face == null || glyphId < 0) return false;

            double a = gm[0], b = gm[1], c = gm[2], d = gm[3];
            // Size: the length of the x axis and the component of the y axis perpendicular to it (so a shear does not change it).
            double sx = Math.Sqrt(a * a + b * b), sy = sx > 0 ? Math.Abs(a * d - b * c) / sx : 0;
            double minPpem = Math.Max(1, h.MinPpem);
            if (!(sx >= minPpem) || !(sy >= minPpem) || sx > h.MaxPpem || sy > h.MaxPpem) return false;

            GlyphBitmapCache cache = GlyphBitmapCache.Shared;
            if (cache.Limit != h.CacheBytes) cache.Limit = h.CacheBytes;

            double penX = gm[4] + h.OffsetX;
            double penY = gm[5] + h.OffsetY;
            int ix, iy, fx, fy;
            double wpp = system ? h.SystemWholePixelPpem : h.WholePixelPpem;
            if (_antiAlias) Quantize(penX, wpp > 0 && Math.Max(sx, sy) >= wpp ? 1 : h.XSteps, h.XMode, out ix, out fx);
            else Quantize(penX, h.XStepsNoAa, h.XModeNoAa, out ix, out fx);
            Quantize(penY, h.YSteps, h.YMode, out iy, out fy);

            double hx = HintSize(sx, h.SizeMode), hy = HintSize(sy, h.SizeModeY);

            double rx = h.ScaleToSize ? hx : sx, ry = h.ScaleToSize ? hy : sy;

            // Residual transform in FreeType's y-up frame: x' = xx x + xy y, y' = yx x + yy y.
            var req = new GlyphRequest
            {
                Face = face,
                GlyphId = glyphId,
                Width26 = (int)Math.Round(hx * 64),
                Height26 = (int)Math.Round(hy * 64),
                Matrix = new FtMatrix(ToFixed(a / rx), ToFixed(c / ry), ToFixed(-b / rx), ToFixed(-d / ry)),
                Hint = hint,
                Target = system ? h.SystemTarget : substitute ? h.SubstituteTarget : _antiAlias ? h.TargetAa : h.TargetNoAa,
                MonoRaster = !_antiAlias && !h.NoAaThreshold,
                Threshold = !_antiAlias && h.NoAaThreshold,
                OriginX = fx,
                OriginY = -fy,
            };

            if (_antiAlias && h.WholePixelGlyph > 0 && fx != 0)
            {
                FtOutline hinted = GlyphRasterizer.GetOutline(cache, req);
                if (hinted != null && !GlyphRasterizer.IsFailure(hinted) && hinted.NPoints > 0)
                {
                    FtBBox box;
                    FtOutlineOps.FT_Outline_Get_CBox(hinted, out box);
                    if (Math.Max(box.XMax - box.XMin, box.YMax - box.YMin) / 64.0 >= h.WholePixelGlyph)
                    {
                        Quantize(penX, 1, h.XMode, out ix, out fx);
                        req.OriginX = fx;
                    }
                }
            }

            bool bitmapOnly = fill && !stroke && !addToPath && !_current.PatternFill;
            if (bitmapOnly)
            {
                uint color = FillArgb;
                if ((color >> 24) == 0) return true;
                GlyphBitmap bm = GlyphRasterizer.GetBitmap(cache, req);
                if (bm == null) return false;
                if (bm.Mask == null) return false; // hinting left nothing: the outline path draws it (blank glyphs draw nothing there either)
                int left = ix + bm.Left, top = iy - bm.Top;
                _drv.SetDIBits(bm.Mask, color, new FxRect(0, 0, bm.Width, bm.Height), left, top, BlendMode.Normal);
                return true;
            }

            // Stroke, clip, pattern: the hinted outline as a path in em units under the quantised matrix.
            FtOutline outline = GlyphRasterizer.GetOutline(cache, req);
            if (outline == null || GlyphRasterizer.IsFailure(outline)) return false;
            CfxPath path = GlyphRasterizer.ToPath(outline, hx, hy);
            if (path.Count == 0) return false;
            double[] q = { a, b, c, d, ix + fx / 64.0, iy + fy / 64.0 };
            PaintGlyphPathFinal(path, q, fill, stroke, addToPath, lineWidth, fontSize);
            return true;
        }

        /// <summary>The scaled, unhinted outline of a glyph, for sizes the hinted path does not take; false when it cannot be drawn.</summary>
        private bool TryPaintUnhinted(FtFontFace face, int glyphId, double[] gm, bool fill, bool stroke, bool addToPath,
            double lineWidth, double fontSize)
        {
            if (face == null || glyphId < 0) return false;
            double a = gm[0], b = gm[1], c = gm[2], d = gm[3];
            double sx = Math.Sqrt(a * a + b * b), sy = sx > 0 ? Math.Abs(a * d - b * c) / sx : 0;
            if (!(sx > 0) || !(sy > 0)) return false;
            const double Ppem = 256;
            var req = new GlyphRequest
            {
                Face = face,
                GlyphId = glyphId,
                Width26 = (int)(Ppem * 64),
                Height26 = (int)(Ppem * 64),
                Matrix = new FtMatrix(ToFixed(a / Ppem), ToFixed(c / Ppem), ToFixed(-b / Ppem), ToFixed(-d / Ppem)),
                Hint = FtHintMode.None,
                Target = HintingOptions.SystemTarget,
            };
            FtOutline outline = GlyphRasterizer.GetOutline(GlyphBitmapCache.Shared, req);
            if (outline == null || GlyphRasterizer.IsFailure(outline)) return false;
            CfxPath path = GlyphRasterizer.ToPath(outline, Ppem, Ppem);
            PaintGlyphPathFinal(path.Count == 0 ? null : path, gm, fill, stroke, addToPath, lineWidth, fontSize);
            return true;
        }

        private static double HintSize(double s, GlyphSizeMode mode)
        {
            double r;
            switch (mode)
            {
                case GlyphSizeMode.Round: r = Math.Floor(s + 0.5); break;
                case GlyphSizeMode.Floor: r = Math.Floor(s + 1e-9); break;
                case GlyphSizeMode.Ceil: r = Math.Ceiling(s - 1e-9); break;
                default: return Math.Round(s * 64) / 64;
            }
            return Math.Max(1, r);
        }

        private static int ToFixed(double v)
        {
            return (int)Math.Round(v * 65536.0);
        }
    }
}
