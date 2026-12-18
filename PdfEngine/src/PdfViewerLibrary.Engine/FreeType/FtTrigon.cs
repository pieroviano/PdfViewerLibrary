// Ported from FreeType 2.4.3 src/base/fttrigon.c and the FT_ANGLE_* macros of include/freetype/fttrigon.h
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Angles are FT_Angle (16.16 degrees, 32-bit). ft_trig_downscale is the non-FT_CONFIG_HAS_INT64 variant (that macro is never defined by 2.4.3's
// own headers), which differs from the 64-bit one in the last bit. Arithmetic wraps at 32 bits.
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    public static class FtTrigon
    {
        public const int FT_ANGLE_PI = 180 << 16;
        public const int FT_ANGLE_2PI = FT_ANGLE_PI * 2;
        public const int FT_ANGLE_PI2 = FT_ANGLE_PI / 2;
        public const int FT_ANGLE_PI4 = FT_ANGLE_PI / 4;

        private const int FT_TRIG_MAX_ITERS = 23;
        private const uint FT_TRIG_COSCALE = 0x11616E8Eu;
        private const uint FT_TRIG_SCALE = 1166391785u; // 0x4585BA38, the CORDIC shrink factor times 2^32

        private static readonly int[] ArctanTable =
        {
            4157273, 2949120, 1740967, 919879, 466945, 234379, 117304,
            58666, 29335, 14668, 7334, 3667, 1833, 917, 458, 229, 115,
            57, 29, 14, 7, 4, 2, 1,
        };

        // FT_CONFIG_HAS_INT64 is not defined anywhere in FreeType 2.4.3's headers, so the 32-bit variant of
        // ft_trig_downscale is the one that is compiled (and the one ported here).
        private static int Downscale(int val)
        {
            unchecked
            {
                int s = val;
                val = val >= 0 ? val : -val;

                uint v1 = (uint)val >> 16;
                uint v2 = (uint)(val & 0xFFFF);
                uint k1 = FT_TRIG_SCALE >> 16;
                uint k2 = FT_TRIG_SCALE & 0xFFFFu;

                uint hi = k1 * v1;
                uint lo1 = k1 * v2 + k2 * v1; // can't overflow
                uint lo2 = (k2 * v2) >> 16;
                uint lo3 = (lo1 >= lo2) ? lo1 : lo2;

                lo1 += lo2;
                hi += lo1 >> 16;
                if (lo1 < lo3) hi += 0x10000u;

                val = (int)hi;
                return s >= 0 ? val : -val;
            }
        }

        private static int Prenorm(ref FtVector vec)
        {
            unchecked
            {
                int x = vec.X, y = vec.Y;
                int z = ((x >= 0) ? x : -x) | ((y >= 0) ? y : -y);
                int shift = 0;

                if (z >= (1 << 16)) { z >>= 16; shift += 16; }
                if (z >= (1 << 8)) { z >>= 8; shift += 8; }
                if (z >= (1 << 4)) { z >>= 4; shift += 4; }
                if (z >= (1 << 2)) { z >>= 2; shift += 2; }
                if (z >= (1 << 1)) { z >>= 1; shift += 1; }

                if (shift <= 27)
                {
                    shift = 27 - shift;
                    vec.X = x << shift;
                    vec.Y = y << shift;
                }
                else
                {
                    shift -= 27;
                    vec.X = x >> shift;
                    vec.Y = y >> shift;
                    shift = -shift;
                }
                return shift;
            }
        }

        private static void PseudoRotate(ref FtVector vec, int theta)
        {
            unchecked
            {
                int x = vec.X, y = vec.Y, xtemp;
                int arctan = 0;

                // Get angle between -90 and 90 degrees.
                while (theta <= -FT_ANGLE_PI2)
                {
                    x = -x; y = -y;
                    theta += FT_ANGLE_PI;
                }
                while (theta > FT_ANGLE_PI2)
                {
                    x = -x; y = -y;
                    theta -= FT_ANGLE_PI;
                }

                // Initial pseudorotation, with left shift.
                if (theta < 0)
                {
                    xtemp = x + (y << 1);
                    y = y - (x << 1);
                    x = xtemp;
                    theta += ArctanTable[arctan++];
                }
                else
                {
                    xtemp = x - (y << 1);
                    y = y + (x << 1);
                    x = xtemp;
                    theta -= ArctanTable[arctan++];
                }

                // Subsequent pseudorotations, with right shifts.
                int i = 0;
                do
                {
                    if (theta < 0)
                    {
                        xtemp = x + (y >> i);
                        y = y - (x >> i);
                        x = xtemp;
                        theta += ArctanTable[arctan++];
                    }
                    else
                    {
                        xtemp = x - (y >> i);
                        y = y + (x >> i);
                        x = xtemp;
                        theta -= ArctanTable[arctan++];
                    }
                } while (++i < FT_TRIG_MAX_ITERS);

                vec.X = x;
                vec.Y = y;
            }
        }

        private static void PseudoPolarize(ref FtVector vec)
        {
            unchecked
            {
                int theta, yi, i, x = vec.X, y = vec.Y;
                int arctan = 0;

                // Get the vector into the right half plane.
                theta = 0;
                if (x < 0)
                {
                    x = -x; y = -y;
                    theta = 2 * FT_ANGLE_PI2;
                }
                if (y > 0)
                    theta = -theta;

                if (y < 0)
                {
                    // Rotate positive.
                    yi = y + (x << 1);
                    x = x - (y << 1);
                    y = yi;
                    theta -= ArctanTable[arctan++];
                }
                else
                {
                    // Rotate negative.
                    yi = y - (x << 1);
                    x = x + (y << 1);
                    y = yi;
                    theta += ArctanTable[arctan++];
                }

                i = 0;
                do
                {
                    if (y < 0)
                    {
                        yi = y + (x >> i);
                        x = x - (y >> i);
                        y = yi;
                        theta -= ArctanTable[arctan++];
                    }
                    else
                    {
                        yi = y - (x >> i);
                        x = x + (y >> i);
                        y = yi;
                        theta += ArctanTable[arctan++];
                    }
                } while (++i < FT_TRIG_MAX_ITERS);

                // Round theta.
                if (theta >= 0)
                    theta = FtConst.PadRound(theta, 32);
                else
                    theta = -FtConst.PadRound(-theta, 32);

                vec.X = x;
                vec.Y = theta;
            }
        }

        /// <summary>FT_Cos: cosine of a 16.16 degree angle as 16.16.</summary>
        public static int FT_Cos(int angle)
        {
            unchecked
            {
                var v = new FtVector((int)(FT_TRIG_COSCALE >> 2), 0);
                PseudoRotate(ref v, angle);
                return v.X / (1 << 12);
            }
        }

        /// <summary>FT_Sin.</summary>
        public static int FT_Sin(int angle)
        {
            unchecked { return FT_Cos(FT_ANGLE_PI2 - angle); }
        }

        /// <summary>FT_Tan.</summary>
        public static int FT_Tan(int angle)
        {
            unchecked
            {
                var v = new FtVector((int)(FT_TRIG_COSCALE >> 2), 0);
                PseudoRotate(ref v, angle);
                return FtCalc.FT_DivFix(v.Y, v.X);
            }
        }

        /// <summary>FT_Atan2(dx, dy): angle of the vector, 16.16 degrees.</summary>
        public static int FT_Atan2(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return 0;
            var v = new FtVector(dx, dy);
            Prenorm(ref v);
            PseudoPolarize(ref v);
            return v.Y;
        }

        /// <summary>FT_Vector_Unit: unit vector (16.16) of an angle.</summary>
        public static void FT_Vector_Unit(out FtVector vec, int angle)
        {
            vec = new FtVector((int)(FT_TRIG_COSCALE >> 2), 0);
            PseudoRotate(ref vec, angle);
            vec.X >>= 12;
            vec.Y >>= 12;
        }

        /// <summary>FT_Vector_Rotate.</summary>
        public static void FT_Vector_Rotate(ref FtVector vec, int angle)
        {
            unchecked
            {
                var v = vec;
                if (angle != 0 && (v.X != 0 || v.Y != 0))
                {
                    int shift = Prenorm(ref v);
                    PseudoRotate(ref v, angle);
                    v.X = Downscale(v.X);
                    v.Y = Downscale(v.Y);

                    if (shift > 0)
                    {
                        int half = 1 << (shift - 1);
                        vec.X = (v.X + half + (v.X >> 31)) >> shift;
                        vec.Y = (v.Y + half + (v.Y >> 31)) >> shift;
                    }
                    else
                    {
                        shift = -shift;
                        vec.X = v.X << shift;
                        vec.Y = v.Y << shift;
                    }
                }
            }
        }

        /// <summary>FT_Vector_Length.</summary>
        public static int FT_Vector_Length(FtVector vec)
        {
            unchecked
            {
                var v = vec;
                if (v.X == 0) return (v.Y >= 0) ? v.Y : -v.Y;
                if (v.Y == 0) return (v.X >= 0) ? v.X : -v.X;

                int shift = Prenorm(ref v);
                PseudoPolarize(ref v);
                v.X = Downscale(v.X);

                if (shift > 0) return (v.X + (1 << (shift - 1))) >> shift;
                return v.X << -shift;
            }
        }

        /// <summary>FT_Vector_Polarize: length and angle; both unchanged for the zero vector.</summary>
        public static void FT_Vector_Polarize(FtVector vec, ref int length, ref int angle)
        {
            unchecked
            {
                var v = vec;
                if (v.X == 0 && v.Y == 0) return;

                int shift = Prenorm(ref v);
                PseudoPolarize(ref v);
                v.X = Downscale(v.X);

                length = (shift >= 0) ? (v.X >> shift) : (v.X << -shift);
                angle = v.Y;
            }
        }

        /// <summary>FT_Vector_From_Polar.</summary>
        public static void FT_Vector_From_Polar(out FtVector vec, int length, int angle)
        {
            vec = new FtVector(length, 0);
            FT_Vector_Rotate(ref vec, angle);
        }

        /// <summary>FT_Angle_Diff: signed difference angle2 - angle1 in (-180, 180] degrees.</summary>
        public static int FT_Angle_Diff(int angle1, int angle2)
        {
            unchecked
            {
                int delta = angle2 - angle1;
                delta %= FT_ANGLE_2PI;
                if (delta < 0) delta += FT_ANGLE_2PI;
                if (delta > FT_ANGLE_PI) delta -= FT_ANGLE_2PI;
                return delta;
            }
        }
    }
}
