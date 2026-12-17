// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Section F, Discrete wavelet transformation. Float32Array arithmetic is done in double and rounded on every
// store, as JavaScript does.
using System;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>One resolution level of coefficients (the <c>{width, height, items}</c> objects of jpx.js).</summary>
    internal sealed class JpxSubbandLevel
    {
        public int Width, Height;
        public float[] Items;
    }

    internal abstract class JpxTransform
    {
        // ECMAScript ToInt32 of a number (used by the >> operators on non-integral values).
        internal static int ToInt32(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0;
            }
            if (value >= -2147483648.0 && value <= 2147483647.0)
            {
                return (int)value;
            }
            double m = Math.Truncate(value) % 4294967296.0;
            if (m < 0)
            {
                m += 4294967296.0;
            }
            return unchecked((int)(uint)m);
        }

        public JpxSubbandLevel Calculate(JpxSubbandLevel[] subbands, int u0, int v0)
        {
            JpxSubbandLevel ll = subbands[0];
            for (int i = 1; i < subbands.Length; i++)
            {
                ll = Iterate(ll, subbands[i], u0, v0);
            }
            return ll;
        }

        // Section F.3.7 extending... using max extension of 4
        internal static void Extend(float[] buffer, int offset, int size)
        {
            int i1 = offset - 1, j1 = offset + 1;
            int i2 = offset + size - 2, j2 = offset + size;
            buffer[i1--] = buffer[j1++];
            buffer[j2++] = buffer[i2--];
            buffer[i1--] = buffer[j1++];
            buffer[j2++] = buffer[i2--];
            buffer[i1--] = buffer[j1++];
            buffer[j2++] = buffer[i2--];
            buffer[i1] = buffer[j1];
            buffer[j2] = buffer[i2];
        }

        internal abstract void Filter(float[] x, int offset, int length);

        internal JpxSubbandLevel Iterate(JpxSubbandLevel ll, JpxSubbandLevel hlLhHh, int u0, int v0)
        {
            int llWidth = ll.Width, llHeight = ll.Height;
            float[] llItems = ll.Items;
            int width = hlLhHh.Width;
            int height = hlLhHh.Height;
            float[] items = hlLhHh.Items;
            int i, j, k, l, u, v;

            // Interleave LL according to Section F.3.3
            for (k = 0, i = 0; i < llHeight; i++)
            {
                l = i * 2 * width;
                for (j = 0; j < llWidth; j++, k++, l += 2)
                {
                    // Out-of-range writes are ignored, like on a typed array.
                    if (l >= 0 && l < items.Length)
                    {
                        items[l] = llItems[k];
                    }
                }
            }
            // The LL band is not needed anymore.
            ll.Items = null;

            const int bufferPadding = 4;
            var rowBuffer = new float[width + 2 * bufferPadding];

            // Section F.3.4 HOR_SR
            if (width == 1)
            {
                // if width = 1, when u0 even keep items as is, when odd divide by 2
                if ((u0 & 1) != 0)
                {
                    for (v = 0, k = 0; v < height; v++, k += width)
                    {
                        items[k] = (float)(items[k] * 0.5);
                    }
                }
            }
            else
            {
                for (v = 0, k = 0; v < height; v++, k += width)
                {
                    Array.Copy(items, k, rowBuffer, bufferPadding, width);

                    Extend(rowBuffer, bufferPadding, width);
                    Filter(rowBuffer, bufferPadding, width);

                    Array.Copy(rowBuffer, bufferPadding, items, k, width);
                }
            }

            // Accesses to the items array can take long, because it may not fit into
            // CPU cache and has to be fetched from main memory. Since subsequent
            // accesses to the items array are not local when reading columns, we
            // have a cache miss every time. To reduce cache misses, get up to
            // 'numBuffers' items at a time and store them into the individual
            // buffers. The colBuffers should be small enough to fit into CPU cache.
            int numBuffers = 16;
            var colBuffers = new float[numBuffers][];
            for (i = 0; i < numBuffers; i++)
            {
                colBuffers[i] = new float[height + 2 * bufferPadding];
            }
            int b, currentBuffer = 0;
            int llEnd = bufferPadding + height;

            // Section F.3.5 VER_SR
            if (height == 1)
            {
                // if height = 1, when v0 even keep items as is, when odd divide by 2
                if ((v0 & 1) != 0)
                {
                    for (u = 0; u < width; u++)
                    {
                        items[u] = (float)(items[u] * 0.5);
                    }
                }
            }
            else
            {
                for (u = 0; u < width; u++)
                {
                    // if we ran out of buffers, copy several image columns at once
                    if (currentBuffer == 0)
                    {
                        numBuffers = Math.Min(width - u, numBuffers);
                        for (k = u, l = bufferPadding; l < llEnd; k += width, l++)
                        {
                            for (b = 0; b < numBuffers; b++)
                            {
                                colBuffers[b][l] = items[k + b];
                            }
                        }
                        currentBuffer = numBuffers;
                    }

                    currentBuffer--;
                    float[] buffer = colBuffers[currentBuffer];
                    Extend(buffer, bufferPadding, height);
                    Filter(buffer, bufferPadding, height);

                    // If this is last buffer in this group of buffers, flush all buffers.
                    if (currentBuffer == 0)
                    {
                        k = u - numBuffers + 1;
                        for (l = bufferPadding; l < llEnd; k += width, l++)
                        {
                            for (b = 0; b < numBuffers; b++)
                            {
                                items[k + b] = colBuffers[b][l];
                            }
                        }
                    }
                }
            }

            return new JpxSubbandLevel { Width = width, Height = height, Items = items };
        }
    }

    // Section 3.8.2 Irreversible 9-7 filter
    internal sealed class JpxIrreversibleTransform : JpxTransform
    {
        internal override void Filter(float[] x, int offset, int length)
        {
            int len = length >> 1;
            int j, n;
            double current, next;

            const double alpha = -1.586134342059924;
            const double beta = -0.052980118572961;
            const double gamma = 0.882911075530934;
            const double delta = 0.443506852043971;
            const double K = 1.230174104914001;
            const double K_ = 1 / K;

            // step 1 is combined with step 3

            // step 2
            j = offset - 3;
            for (n = len + 4; n-- != 0; j += 2)
            {
                x[j] = (float)(x[j] * K_);
            }

            // step 1 & 3
            j = offset - 2;
            current = delta * x[j - 1];
            for (n = len + 3; n-- != 0; j += 2)
            {
                next = delta * x[j + 1];
                x[j] = (float)(K * x[j] - current - next);
                if (n-- != 0)
                {
                    j += 2;
                    current = delta * x[j + 1];
                    x[j] = (float)(K * x[j] - current - next);
                }
                else
                {
                    break;
                }
            }

            // step 4
            j = offset - 1;
            current = gamma * x[j - 1];
            for (n = len + 2; n-- != 0; j += 2)
            {
                next = gamma * x[j + 1];
                x[j] = (float)(x[j] - (current + next));
                if (n-- != 0)
                {
                    j += 2;
                    current = gamma * x[j + 1];
                    x[j] = (float)(x[j] - (current + next));
                }
                else
                {
                    break;
                }
            }

            // step 5
            j = offset;
            current = beta * x[j - 1];
            for (n = len + 1; n-- != 0; j += 2)
            {
                next = beta * x[j + 1];
                x[j] = (float)(x[j] - (current + next));
                if (n-- != 0)
                {
                    j += 2;
                    current = beta * x[j + 1];
                    x[j] = (float)(x[j] - (current + next));
                }
                else
                {
                    break;
                }
            }

            // step 6
            if (len != 0)
            {
                j = offset + 1;
                current = alpha * x[j - 1];
                for (n = len; n-- != 0; j += 2)
                {
                    next = alpha * x[j + 1];
                    x[j] = (float)(x[j] - (current + next));
                    if (n-- != 0)
                    {
                        j += 2;
                        current = alpha * x[j + 1];
                        x[j] = (float)(x[j] - (current + next));
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }
    }

    // Section 3.8.1 Reversible 5-3 filter
    internal sealed class JpxReversibleTransform : JpxTransform
    {
        internal override void Filter(float[] x, int offset, int length)
        {
            int len = length >> 1;
            int j, n;

            for (j = offset, n = len + 1; n-- != 0; j += 2)
            {
                x[j] = (float)(x[j] - (ToInt32((double)x[j - 1] + x[j + 1] + 2) >> 2));
            }

            for (j = offset + 1, n = len; n-- != 0; j += 2)
            {
                x[j] = (float)(x[j] + (ToInt32((double)x[j - 1] + x[j + 1]) >> 1));
            }
        }
    }
}
