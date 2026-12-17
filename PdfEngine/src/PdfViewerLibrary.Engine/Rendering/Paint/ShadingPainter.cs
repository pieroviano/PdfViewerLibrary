// Ported from pdf.js src/display/pattern_helper.js (RadialAxialShadingPattern, MeshShadingPattern, DummyShadingPattern)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Project: PdfViewerLibrary.Engine. See GradientRaster.cs and MeshRaster.cs for the per-type notes.
//
// Followed per type: axial, radial and the conic pre-pass: pdf.js (the IR's colour stops carry the extend/background
// handling); mesh types 4-7 and function based type 1: pdf.js drawTriangle on the mesh canvas. PDFium's
// cpdf_rendershading was not needed. Anti-aliasing: the bbox clip is coverage weighted when true, a pixel centre test
// otherwise, and the mesh canvas is sampled bilinearly when true, nearest when false (canvas imageSmoothing).
using System;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    /// <summary>An <see cref="IShadingPainter"/> that can also paint the mesh /Background (shading patterns).</summary>
    public interface IPatternShadingPainter : IShadingPainter
    {
        /// <summary>
        /// As <see cref="IShadingPainter.PaintShading"/>; with <paramref name="paintBackground"/> true (a shading
        /// pattern fill, not the "sh" operator) a mesh shading paints its /Background colour over its bounds. The
        /// axial/radial background is part of the colour stops and always applies.
        /// </summary>
        void PaintShading(DibBitmap target, ShadingIR shading, CfxMatrix userToDevice, AggClipRgn clip, double alpha,
            bool antiAlias, bool paintBackground);
    }

    /// <summary>Paints axial, radial and mesh shadings into a device bitmap.</summary>
    public sealed class ShadingPainter : IPatternShadingPainter
    {
        public void PaintShading(DibBitmap target, ShadingIR shading, CfxMatrix userToDevice, AggClipRgn clip, double alpha,
            bool antiAlias)
        {
            PaintShading(target, shading, userToDevice, clip, alpha, antiAlias, false);
        }

        public void PaintShading(DibBitmap target, ShadingIR shading, CfxMatrix userToDevice, AggClipRgn clip, double alpha,
            bool antiAlias, bool paintBackground)
        {
            if (target == null) throw new ArgumentNullException("target");
            if (shading == null) throw new ArgumentNullException("shading");
            if (clip == null) throw new ArgumentNullException("clip");
            if (shading is TilingPatternIR)
            {
                throw new ArgumentException("Tiling patterns are not painted by the shading painter.", "shading");
            }
            if (shading is DummyShadingIR)
            {
                return;
            }
            var ra = shading as RadialAxialShadingIR;
            var mesh = shading as MeshShadingIR;
            if (ra == null && mesh == null)
            {
                throw new ArgumentException("Unknown shading IR: " + shading.Kind, "shading");
            }
            if (target.Format != FxDibFormat.Bgra && target.Format != FxDibFormat.Bgrx && target.Format != FxDibFormat.Bgr)
            {
                throw new ArgumentException("The target must be an ARGB or RGB bitmap.", "target");
            }
            if (!(alpha > 0))
            {
                return;
            }
            if (alpha > 1)
            {
                alpha = 1;
            }

            double[] toDevice = PaintMath.ToArray(userToDevice);
            double[] inverse = PaintMath.Invert(toDevice);
            if (inverse == null)
            {
                return;
            }
            FxRect region = LayerCompositor.Region(target, clip);
            double[] bbox = ra != null ? ra.Bbox : mesh.Bbox;
            if (bbox != null)
            {
                FxRect b = PaintMath.DeviceBounds(toDevice, bbox[0], bbox[1], bbox[2], bbox[3]);
                region.Intersect(b);
            }
            if (region.IsEmpty)
            {
                return;
            }
            DibBitmap layer = LayerCompositor.CreateLayer(region.Width, region.Height);
            byte[] buf = layer.GetBuffer();
            int pitch = (int)layer.Pitch;
            if (ra != null)
            {
                GradientRaster.Fill(ra, inverse, region, buf, pitch, antiAlias);
            }
            else
            {
                FillMesh(mesh, toDevice, inverse, region, buf, pitch, antiAlias, paintBackground);
            }
            LayerCompositor.Composite(target, layer, region, clip, alpha);
        }

        private static void FillMesh(MeshShadingIR mesh, double[] toDevice, double[] inverse, FxRect region, byte[] buf,
            int pitch, bool antiAlias, bool paintBackground)
        {
            if (mesh.PosData == null || mesh.ColData == null || mesh.Bounds == null)
            {
                return;
            }
            double s0, s1;
            PaintMath.SingularScale(toDevice, out s0, out s1);
            MeshCanvas canvas = MeshCanvas.Create(mesh.PosData, mesh.ColData, mesh.VertexCount, mesh.Bounds, s0, s1,
                paintBackground ? mesh.Background : null);
            BoxClip clip = mesh.Bbox != null ? new BoxClip(inverse, mesh.Bbox, antiAlias) : null;
            for (int py = region.Top; py < region.Bottom; py++)
            {
                int rowOffset = (py - region.Top) * pitch;
                for (int px = region.Left; px < region.Right; px++)
                {
                    int r, g, b, a;
                    canvas.Sample(inverse, px, py, antiAlias, out r, out g, out b, out a);
                    if (a == 0)
                    {
                        continue;
                    }
                    if (clip != null)
                    {
                        double cover = clip.Coverage(px, py);
                        if (cover <= 0)
                        {
                            continue;
                        }
                        if (cover < 1)
                        {
                            a = (int)Math.Round(a * cover);
                        }
                    }
                    int o = rowOffset + (px - region.Left) * 4;
                    buf[o] = (byte)b;
                    buf[o + 1] = (byte)g;
                    buf[o + 2] = (byte)r;
                    buf[o + 3] = (byte)a;
                }
            }
        }
    }
}
