using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Spike: BGRA/BGRx engine buffer (DibBitmap layout) -> Gtk.Drawing Bitmap -> Graphics.DrawImage.
internal static class Program
{
    // A4 at 72 dpi is 595x842; 200 percent zoom at 96 dpi => 1587x2245.
    const int W = 1587, H = 2245;

    static byte[] MakeBgra()
    {
        var b = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 4;
                b[i] = (byte)(x * 255 / W);      // B
                b[i + 1] = (byte)(y * 255 / H);  // G
                b[i + 2] = (byte)((x ^ y) & 255); // R
                b[i + 3] = 255;                  // A / unused
            }
        return b;
    }

    static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;

    // Zero-conversion path: Cairo's native Rgb24/Argb32 is B,G,R,A bytes on little-endian = the engine's layout.
    static void CairoBaseline(byte[] bgra)
    {
        for (int k = 0; k < 4; k++)
        {
            var sw = Stopwatch.StartNew();
            // The surface keeps a raw pointer: the buffer must stay pinned for the surface's lifetime.
            var pin = System.Runtime.InteropServices.GCHandle.Alloc(bgra, System.Runtime.InteropServices.GCHandleType.Pinned);
            using var src = new Cairo.ImageSurface(pin.AddrOfPinnedObject(), Cairo.Format.Rgb24, W, H, W * 4);
            double tWrap = Ms(sw); sw.Restart();
            using var dst = new Cairo.ImageSurface(Cairo.Format.Argb32, 800, 1000);
            using var cr = new Cairo.Context(dst);
            cr.Scale(800.0 / W, 1000.0 / H);
            cr.SetSourceSurface(src, 0, 0);
            if (k >= 2) ((Cairo.SurfacePattern)cr.GetSource()).Filter = Cairo.Filter.Fast;
            cr.Paint();
            dst.Flush();
            src.Dispose(); pin.Free();
            Console.WriteLine($"[cairo direct {k}] wrap={tWrap:F2}ms paint scaled to 800x1000={Ms(sw):F1}ms");
        }
    }

    static unsafe void Swizzle(byte[] bgra, IntPtr dst, int stride, bool forceOpaque)
    {
        fixed (byte* s0 = bgra)
        {
            for (int y = 0; y < H; y++)
            {
                byte* s = s0 + y * W * 4;
                byte* d = (byte*)dst + y * stride;
                for (int x = 0; x < W; x++, s += 4, d += 4)
                {
                    d[0] = s[2]; d[1] = s[1]; d[2] = s[0]; d[3] = forceOpaque ? (byte)255 : s[3];
                }
            }
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.WriteLine($"OS {RuntimeInformation.OSDescription}, A4@200%: {W}x{H}");
        var bgra = MakeBgra();
        CairoBaseline(bgra);
        for (int round = 0; round < 3; round++)
        {
            var sw = Stopwatch.StartNew();
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            double tCtor = Ms(sw); sw.Restart();
            var data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            double tLock = Ms(sw); sw.Restart();
            Swizzle(bgra, data.Scan0, data.Stride, true);
            double tCopy = Ms(sw); sw.Restart();
            bmp.UnlockBits(data);
            double tUnlock = Ms(sw);
            Console.WriteLine($"[convert {round}] stride={data.Stride} new Bitmap={tCtor:F1}ms LockBits={tLock:F1}ms swizzle={tCopy:F1}ms Unlock={tUnlock:F1}ms");

            // Draw onto another Bitmap 1:1 (first call encodes PixbufData, later calls reuse it).
            var target = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            for (int k = 0; k < 3; k++)
            {
                sw.Restart();
                using (var g = Graphics.FromImage(target))
                    g.DrawImage(bmp, new Rectangle(0, 0, W, H));
                Console.WriteLine($"[draw 1:1 to Bitmap {round}.{k}] {Ms(sw):F1}ms");
            }
            // Draw scaled (fit 100%): half size.
            sw.Restart();
            using (var g = Graphics.FromImage(target))
                g.DrawImage(bmp, new Rectangle(0, 0, W / 2, H / 2));
            Console.WriteLine($"[draw scaled 50% to Bitmap {round}] {Ms(sw):F1}ms");
            // Verify pixel (R,G,B swizzle correct)
            var p = target.GetPixel(100, 50);
            var expect = Color.FromArgb(255, (100 ^ 50) & 255, 50 * 255 / H, 100 * 255 / W);
            Console.WriteLine($"[verify] pixel(100,50)={p} expected(no scale region) ~{expect} (target overwritten by scaled draw at top-left; check at 1000,1000: {target.GetPixel(1000, 1000)})");
        }

        if (args.Length > 0 && args[0] == "form") return RunForm(bgra);
        return 0;
    }

    sealed class PageControl : Panel
    {
        public Bitmap Page; public int Paints; public double Total; public Form Host; public int Max = 6;
        public PageControl() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var sw = Stopwatch.StartNew();
            e.Graphics.DrawImage(Page, new Rectangle(0, 0, Width, Height));
            double t = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            // Realistic scrolled paint: 1:1 crop of the page at the viewport size.
            e.Graphics.DrawImage(Page, new Rectangle(0, 0, Width, Height), new Rectangle(100, 100, Width, Height), GraphicsUnit.Pixel);
            double t2 = sw.Elapsed.TotalMilliseconds;
            Console.WriteLine($"[OnPaint {Paints}] DrawImage scaled-to-fit {t:F1}ms, 1:1 crop {t2:F1}ms ({Width}x{Height})");
            Paints++;
            if (Paints >= Max) Host.Close(); else BeginInvoke(new Action(Invalidate));
            base.OnPaint(e);
        }
    }

    static int RunForm(byte[] bgra)
    {
        try
        {
            Application.EnableVisualStyles();
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            var d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Swizzle(bgra, d.Scan0, d.Stride, true);
            bmp.UnlockBits(d);
            var form = new Form { Text = "Spike", ClientSize = new Size(800, 1000) };
            var ctl = new PageControl { Page = bmp, Dock = DockStyle.Fill, Host = form };
            form.Controls.Add(ctl);
            var guard = new Timer { Interval = 20000 };
            guard.Tick += (s, e) => { Console.WriteLine("guard timeout"); form.Close(); };
            guard.Start();
            Application.Run(form);
            Console.WriteLine($"form closed after {ctl.Paints} paints");
            return ctl.Paints > 0 ? 0 : 2;
        }
        catch (Exception ex) { Console.WriteLine("FORM FAILED: " + ex); return 3; }
    }
}
