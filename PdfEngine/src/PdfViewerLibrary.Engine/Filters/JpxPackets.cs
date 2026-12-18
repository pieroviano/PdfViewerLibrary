// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Packet sequence iterators (Section B.12.1) and tile geometry (Sections B.5 - B.7).
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Filters
{
    internal static class JpxTiles
    {
        // Section B.2 Component mapping
        public static void CalculateComponentDimensions(JpxComponent component, JpxSiz siz)
        {
            if (component.XRsiz == 0 || component.YRsiz == 0)
            {
                throw new JpxException("Invalid component subsampling");
            }
            component.X0 = JpxImage.ToInt(Math.Ceiling((double)siz.XOsiz / component.XRsiz));
            component.X1 = JpxImage.ToInt(Math.Ceiling((double)siz.Xsiz / component.XRsiz));
            component.Y0 = JpxImage.ToInt(Math.Ceiling((double)siz.YOsiz / component.YRsiz));
            component.Y1 = JpxImage.ToInt(Math.Ceiling((double)siz.Ysiz / component.YRsiz));
            component.Width = component.X1 - component.X0;
            component.Height = component.Y1 - component.Y0;
        }

        // Section B.3 Division into tile and tile-components
        public static void CalculateTileGrids(JpxContext context, List<JpxComponent> components)
        {
            JpxSiz siz = context.SIZ;
            var tiles = new List<JpxTileInfo>();
            if (siz.XTsiz == 0 || siz.YTsiz == 0)
            {
                throw new JpxException("Invalid tile size");
            }
            double numXtiles = Math.Ceiling((double)(siz.Xsiz - siz.XTOsiz) / siz.XTsiz);
            double numYtiles = Math.Ceiling((double)(siz.Ysiz - siz.YTOsiz) / siz.YTsiz);
            if (numXtiles > 0 && numYtiles > 0 && numXtiles * numYtiles > 65535)
            {
                throw new JpxException("Too many tiles");
            }
            for (int q = 0; q < numYtiles; q++)
            {
                for (int p = 0; p < numXtiles; p++)
                {
                    var tile = new JpxTileInfo();
                    tile.Tx0 = JpxImage.ToInt(Math.Max(siz.XTOsiz + p * siz.XTsiz, siz.XOsiz));
                    tile.Ty0 = JpxImage.ToInt(Math.Max(siz.YTOsiz + q * siz.YTsiz, siz.YOsiz));
                    tile.Tx1 = JpxImage.ToInt(Math.Min(siz.XTOsiz + (p + 1) * siz.XTsiz, siz.Xsiz));
                    tile.Ty1 = JpxImage.ToInt(Math.Min(siz.YTOsiz + (q + 1) * siz.YTsiz, siz.Ysiz));
                    tile.Width = tile.Tx1 - tile.Tx0;
                    tile.Height = tile.Ty1 - tile.Ty0;
                    tiles.Add(tile);
                }
            }
            context.Tiles = tiles;

            int componentsCount = siz.Csiz;
            for (int i = 0; i < componentsCount; i++)
            {
                JpxComponent component = components[i];
                for (int j = 0; j < tiles.Count; j++)
                {
                    var tileComponent = new JpxTileComponent();
                    JpxTileInfo tile = tiles[j];
                    tileComponent.Tcx0 = JpxImage.ToInt(Math.Ceiling((double)tile.Tx0 / component.XRsiz));
                    tileComponent.Tcy0 = JpxImage.ToInt(Math.Ceiling((double)tile.Ty0 / component.YRsiz));
                    tileComponent.Tcx1 = JpxImage.ToInt(Math.Ceiling((double)tile.Tx1 / component.XRsiz));
                    tileComponent.Tcy1 = JpxImage.ToInt(Math.Ceiling((double)tile.Ty1 / component.YRsiz));
                    tileComponent.Width = tileComponent.Tcx1 - tileComponent.Tcx0;
                    tileComponent.Height = tileComponent.Tcy1 - tileComponent.Tcy0;
                    tile.Components.Add(tileComponent);
                }
            }
        }

        private struct BlocksDimensions
        {
            public int PPx, PPy, Xcb_, Ycb_;
        }

        private static BlocksDimensions GetBlocksDimensions(JpxTileComponent component, int r)
        {
            JpxCod codOrCoc = component.CodingStyleParameters;
            var result = new BlocksDimensions();
            if (!codOrCoc.EntropyCoderWithCustomPrecincts)
            {
                result.PPx = 15;
                result.PPy = 15;
            }
            else
            {
                result.PPx = codOrCoc.PrecinctsSizes[r].PPx;
                result.PPy = codOrCoc.PrecinctsSizes[r].PPy;
            }
            // calculate codeblock size as described in section B.7
            result.Xcb_ = r > 0 ? Math.Min(codOrCoc.Xcb, result.PPx - 1) : Math.Min(codOrCoc.Xcb, result.PPx);
            result.Ycb_ = r > 0 ? Math.Min(codOrCoc.Ycb, result.PPy - 1) : Math.Min(codOrCoc.Ycb, result.PPy);
            return result;
        }

        // Section B.6 Division resolution to precincts
        private static void BuildPrecincts(JpxResolution resolution, BlocksDimensions dimensions)
        {
            int precinctWidth = 1 << dimensions.PPx;
            int precinctHeight = 1 << dimensions.PPy;
            // Jasper introduces codeblock groups for mapping each subband codeblocks
            // to precincts. Precinct partition divides a resolution according to width
            // and height parameters. The subband that belongs to the resolution level
            // has a different size than the level, unless it is the zero resolution.
            bool isZeroRes = resolution.ResLevel == 0;
            int precinctWidthInSubband = 1 << (dimensions.PPx + (isZeroRes ? 0 : -1));
            int precinctHeightInSubband = 1 << (dimensions.PPy + (isZeroRes ? 0 : -1));
            int numprecinctswide = resolution.Trx1 > resolution.Trx0
                ? (int)(Math.Ceiling((double)resolution.Trx1 / precinctWidth) - Math.Floor((double)resolution.Trx0 / precinctWidth))
                : 0;
            int numprecinctshigh = resolution.Try1 > resolution.Try0
                ? (int)(Math.Ceiling((double)resolution.Try1 / precinctHeight) - Math.Floor((double)resolution.Try0 / precinctHeight))
                : 0;
            int numprecincts = numprecinctswide * numprecinctshigh;

            resolution.PrecinctParameters = new JpxPrecinctParameters
            {
                PrecinctWidth = precinctWidth,
                PrecinctHeight = precinctHeight,
                NumPrecinctsWide = numprecinctswide,
                NumPrecinctsHigh = numprecinctshigh,
                NumPrecincts = numprecincts,
                PrecinctWidthInSubband = precinctWidthInSubband,
                PrecinctHeightInSubband = precinctHeightInSubband,
            };
        }

        // Section B.7 Division sub-band into code-blocks
        private static void BuildCodeblocks(JpxSubband subband, BlocksDimensions dimensions)
        {
            int xcb_ = dimensions.Xcb_;
            int ycb_ = dimensions.Ycb_;
            int codeblockWidth = 1 << xcb_;
            int codeblockHeight = 1 << ycb_;
            int cbx0 = subband.Tbx0 >> xcb_;
            int cby0 = subband.Tby0 >> ycb_;
            int cbx1 = (subband.Tbx1 + codeblockWidth - 1) >> xcb_;
            int cby1 = (subband.Tby1 + codeblockHeight - 1) >> ycb_;
            JpxPrecinctParameters precinctParameters = subband.Resolution.PrecinctParameters;
            var codeblocks = new List<JpxCodeblock>();
            var precincts = new Dictionary<int, JpxPrecinct>();
            for (int j = cby0; j < cby1; j++)
            {
                for (int i = cbx0; i < cbx1; i++)
                {
                    var codeblock = new JpxCodeblock
                    {
                        Cbx = i,
                        Cby = j,
                        Tbx0 = codeblockWidth * i,
                        Tby0 = codeblockHeight * j,
                        Tbx1 = codeblockWidth * (i + 1),
                        Tby1 = codeblockHeight * (j + 1),
                    };

                    codeblock.Tbx0_ = Math.Max(subband.Tbx0, codeblock.Tbx0);
                    codeblock.Tby0_ = Math.Max(subband.Tby0, codeblock.Tby0);
                    codeblock.Tbx1_ = Math.Min(subband.Tbx1, codeblock.Tbx1);
                    codeblock.Tby1_ = Math.Min(subband.Tby1, codeblock.Tby1);

                    // Calculate precinct number for this codeblock, codeblock position
                    // should be relative to its subband, use actual dimension and position
                    // See comment about codeblock group width and height
                    double pi = Math.Floor((double)(codeblock.Tbx0_ - subband.Tbx0) / precinctParameters.PrecinctWidthInSubband);
                    double pj = Math.Floor((double)(codeblock.Tby0_ - subband.Tby0) / precinctParameters.PrecinctHeightInSubband);
                    int precinctNumber = (int)(pi + pj * precinctParameters.NumPrecinctsWide);

                    codeblock.PrecinctNumber = precinctNumber;
                    codeblock.SubbandType = subband.Type;
                    codeblock.Lblock = 3;

                    if (codeblock.Tbx1_ <= codeblock.Tbx0_ || codeblock.Tby1_ <= codeblock.Tby0_)
                    {
                        continue;
                    }
                    codeblocks.Add(codeblock);
                    // building precinct for the sub-band
                    JpxPrecinct precinct;
                    if (precincts.TryGetValue(precinctNumber, out precinct))
                    {
                        if (i < precinct.CbxMin)
                        {
                            precinct.CbxMin = i;
                        }
                        else if (i > precinct.CbxMax)
                        {
                            precinct.CbxMax = i;
                        }
                        if (j < precinct.CbyMin)
                        {
                            // Faithful to pdf.js, which assigns cbxMin here (j never decreases in practice).
                            precinct.CbxMin = j;
                        }
                        else if (j > precinct.CbyMax)
                        {
                            precinct.CbyMax = j;
                        }
                    }
                    else
                    {
                        precinct = new JpxPrecinct { CbxMin = i, CbyMin = j, CbxMax = i, CbyMax = j };
                        precincts[precinctNumber] = precinct;
                    }
                    codeblock.Precinct = precinct;
                }
            }
            subband.Codeblocks = codeblocks;
        }

        private static JpxSubband NewSubband(string type, int x0, int y0, int x1, int y1, JpxResolution resolution)
        {
            return new JpxSubband { Type = type, Tbx0 = x0, Tby0 = y0, Tbx1 = x1, Tby1 = y1, Resolution = resolution };
        }

        private static int CeilDiv(int value, int scale, double shift)
        {
            return JpxImage.ToInt(Math.Ceiling((double)value / scale - shift));
        }

        public static void BuildPackets(JpxContext context)
        {
            JpxSiz siz = context.SIZ;
            int tileIndex = context.CurrentTile.Index;
            JpxTileInfo tile = context.Tiles[tileIndex];
            int componentsCount = siz.Csiz;
            // Creating resolutions and sub-bands for each component
            for (int c = 0; c < componentsCount; c++)
            {
                JpxTileComponent component = tile.Components[c];
                int decompositionLevelsCount = component.CodingStyleParameters.DecompositionLevelsCount;
                // Section B.5 Resolution levels and sub-bands
                var resolutions = new List<JpxResolution>();
                var subbands = new List<JpxSubband>();
                for (int r = 0; r <= decompositionLevelsCount; r++)
                {
                    BlocksDimensions blocksDimensions = GetBlocksDimensions(component, r);
                    var resolution = new JpxResolution();
                    int scale = 1 << (decompositionLevelsCount - r);
                    resolution.Trx0 = CeilDiv(component.Tcx0, scale, 0);
                    resolution.Try0 = CeilDiv(component.Tcy0, scale, 0);
                    resolution.Trx1 = CeilDiv(component.Tcx1, scale, 0);
                    resolution.Try1 = CeilDiv(component.Tcy1, scale, 0);
                    resolution.ResLevel = r;
                    BuildPrecincts(resolution, blocksDimensions);
                    resolutions.Add(resolution);

                    JpxSubband subband;
                    if (r == 0)
                    {
                        // one sub-band (LL) with last decomposition
                        subband = NewSubband("LL", CeilDiv(component.Tcx0, scale, 0), CeilDiv(component.Tcy0, scale, 0),
                            CeilDiv(component.Tcx1, scale, 0), CeilDiv(component.Tcy1, scale, 0), resolution);
                        BuildCodeblocks(subband, blocksDimensions);
                        subbands.Add(subband);
                        resolution.Subbands = new List<JpxSubband> { subband };
                    }
                    else
                    {
                        int bscale = 1 << (decompositionLevelsCount - r + 1);
                        var resolutionSubbands = new List<JpxSubband>();
                        // three sub-bands (HL, LH and HH) with rest of decompositions
                        subband = NewSubband("HL", CeilDiv(component.Tcx0, bscale, 0.5), CeilDiv(component.Tcy0, bscale, 0),
                            CeilDiv(component.Tcx1, bscale, 0.5), CeilDiv(component.Tcy1, bscale, 0), resolution);
                        BuildCodeblocks(subband, blocksDimensions);
                        subbands.Add(subband);
                        resolutionSubbands.Add(subband);

                        subband = NewSubband("LH", CeilDiv(component.Tcx0, bscale, 0), CeilDiv(component.Tcy0, bscale, 0.5),
                            CeilDiv(component.Tcx1, bscale, 0), CeilDiv(component.Tcy1, bscale, 0.5), resolution);
                        BuildCodeblocks(subband, blocksDimensions);
                        subbands.Add(subband);
                        resolutionSubbands.Add(subband);

                        subband = NewSubband("HH", CeilDiv(component.Tcx0, bscale, 0.5), CeilDiv(component.Tcy0, bscale, 0.5),
                            CeilDiv(component.Tcx1, bscale, 0.5), CeilDiv(component.Tcy1, bscale, 0.5), resolution);
                        BuildCodeblocks(subband, blocksDimensions);
                        subbands.Add(subband);
                        resolutionSubbands.Add(subband);

                        resolution.Subbands = resolutionSubbands;
                    }
                }
                component.Resolutions = resolutions;
                component.Subbands = subbands;
            }
            // Generate the packets sequence
            int progressionOrder = tile.CodingStyleDefaultParameters.ProgressionOrder;
            switch (progressionOrder)
            {
                case 0:
                    tile.PacketsIterator = new LayerResolutionComponentPositionIterator(context);
                    break;
                case 1:
                    tile.PacketsIterator = new ResolutionLayerComponentPositionIterator(context);
                    break;
                case 2:
                    tile.PacketsIterator = new ResolutionPositionComponentLayerIterator(context);
                    break;
                case 3:
                    tile.PacketsIterator = new PositionComponentResolutionLayerIterator(context);
                    break;
                case 4:
                    tile.PacketsIterator = new ComponentPositionResolutionLayerIterator(context);
                    break;
                default:
                    throw new JpxException("Unsupported progression order " + progressionOrder);
            }
        }

        // The precinct number is a double because getPrecinctIndexIfExist can yield fractions (never matching).
        internal static JpxPacket CreatePacket(JpxResolution resolution, double precinctNumber, int layerNumber)
        {
            var precinctCodeblocks = new List<JpxCodeblock>();
            // Section B.10.8 Order of info in packet
            List<JpxSubband> subbands = resolution.Subbands;
            // sub-bands already ordered in 'LL', 'HL', 'LH', and 'HH' sequence
            for (int i = 0; i < subbands.Count; i++)
            {
                List<JpxCodeblock> codeblocks = subbands[i].Codeblocks;
                for (int j = 0; j < codeblocks.Count; j++)
                {
                    JpxCodeblock codeblock = codeblocks[j];
                    if (codeblock.PrecinctNumber != precinctNumber)
                    {
                        continue;
                    }
                    precinctCodeblocks.Add(codeblock);
                }
            }
            return new JpxPacket { LayerNumber = layerNumber, Codeblocks = precinctCodeblocks };
        }
    }

    internal abstract class JpxIteratorBase : IJpxPacketIterator
    {
        protected readonly JpxSiz Siz;
        protected readonly JpxTileInfo Tile;
        protected readonly int LayersCount;
        protected readonly int ComponentsCount;

        protected JpxIteratorBase(JpxContext context)
        {
            Siz = context.SIZ;
            int tileIndex = context.CurrentTile.Index;
            Tile = context.Tiles[tileIndex];
            LayersCount = Tile.CodingStyleDefaultParameters.LayersCount;
            ComponentsCount = Siz.Csiz;
        }

        protected int MaxDecompositionLevelsCount()
        {
            int max = 0;
            for (int q = 0; q < ComponentsCount; q++)
            {
                max = Math.Max(max, Tile.Components[q].CodingStyleParameters.DecompositionLevelsCount);
            }
            return max;
        }

        public abstract JpxPacket NextPacket();
    }

    internal sealed class LayerResolutionComponentPositionIterator : JpxIteratorBase
    {
        private readonly int _maxDecompositionLevelsCount;
        private int _l, _r, _i, _k;

        public LayerResolutionComponentPositionIterator(JpxContext context) : base(context)
        {
            _maxDecompositionLevelsCount = MaxDecompositionLevelsCount();
        }

        public override JpxPacket NextPacket()
        {
            // Section B.12.1.1 Layer-resolution-component-position
            for (; _l < LayersCount; _l++)
            {
                for (; _r <= _maxDecompositionLevelsCount; _r++)
                {
                    for (; _i < ComponentsCount; _i++)
                    {
                        JpxTileComponent component = Tile.Components[_i];
                        if (_r > component.CodingStyleParameters.DecompositionLevelsCount)
                        {
                            continue;
                        }

                        JpxResolution resolution = component.Resolutions[_r];
                        int numprecincts = resolution.PrecinctParameters.NumPrecincts;
                        for (; _k < numprecincts;)
                        {
                            JpxPacket packet = JpxTiles.CreatePacket(resolution, _k, _l);
                            _k++;
                            return packet;
                        }
                        _k = 0;
                    }
                    _i = 0;
                }
                _r = 0;
            }
            throw new JpxException("Out of packets");
        }
    }

    internal sealed class ResolutionLayerComponentPositionIterator : JpxIteratorBase
    {
        private readonly int _maxDecompositionLevelsCount;
        private int _r, _l, _i, _k;

        public ResolutionLayerComponentPositionIterator(JpxContext context) : base(context)
        {
            _maxDecompositionLevelsCount = MaxDecompositionLevelsCount();
        }

        public override JpxPacket NextPacket()
        {
            // Section B.12.1.2 Resolution-layer-component-position
            for (; _r <= _maxDecompositionLevelsCount; _r++)
            {
                for (; _l < LayersCount; _l++)
                {
                    for (; _i < ComponentsCount; _i++)
                    {
                        JpxTileComponent component = Tile.Components[_i];
                        if (_r > component.CodingStyleParameters.DecompositionLevelsCount)
                        {
                            continue;
                        }

                        JpxResolution resolution = component.Resolutions[_r];
                        int numprecincts = resolution.PrecinctParameters.NumPrecincts;
                        for (; _k < numprecincts;)
                        {
                            JpxPacket packet = JpxTiles.CreatePacket(resolution, _k, _l);
                            _k++;
                            return packet;
                        }
                        _k = 0;
                    }
                    _i = 0;
                }
                _l = 0;
            }
            throw new JpxException("Out of packets");
        }
    }

    internal sealed class ResolutionPositionComponentLayerIterator : JpxIteratorBase
    {
        private readonly int _maxDecompositionLevelsCount;
        private readonly int[] _maxNumPrecinctsInLevel;
        private int _l, _r, _c, _p;

        public ResolutionPositionComponentLayerIterator(JpxContext context) : base(context)
        {
            _maxDecompositionLevelsCount = MaxDecompositionLevelsCount();
            _maxNumPrecinctsInLevel = new int[_maxDecompositionLevelsCount + 1];
            for (int r = 0; r <= _maxDecompositionLevelsCount; ++r)
            {
                int maxNumPrecincts = 0;
                for (int c = 0; c < ComponentsCount; ++c)
                {
                    List<JpxResolution> resolutions = Tile.Components[c].Resolutions;
                    if (r < resolutions.Count)
                    {
                        maxNumPrecincts = Math.Max(maxNumPrecincts, resolutions[r].PrecinctParameters.NumPrecincts);
                    }
                }
                _maxNumPrecinctsInLevel[r] = maxNumPrecincts;
            }
        }

        public override JpxPacket NextPacket()
        {
            // Section B.12.1.3 Resolution-position-component-layer
            for (; _r <= _maxDecompositionLevelsCount; _r++)
            {
                for (; _p < _maxNumPrecinctsInLevel[_r]; _p++)
                {
                    for (; _c < ComponentsCount; _c++)
                    {
                        JpxTileComponent component = Tile.Components[_c];
                        if (_r > component.CodingStyleParameters.DecompositionLevelsCount)
                        {
                            continue;
                        }
                        JpxResolution resolution = component.Resolutions[_r];
                        int numprecincts = resolution.PrecinctParameters.NumPrecincts;
                        if (_p >= numprecincts)
                        {
                            continue;
                        }
                        for (; _l < LayersCount;)
                        {
                            JpxPacket packet = JpxTiles.CreatePacket(resolution, _p, _l);
                            _l++;
                            return packet;
                        }
                        _l = 0;
                    }
                    _c = 0;
                }
                _p = 0;
            }
            throw new JpxException("Out of packets");
        }
    }

    // Precinct sizes in image scale (getPrecinctSizesInImageScale); values may exceed int, hence long.
    internal sealed class JpxPrecinctSizes
    {
        public sealed class Size
        {
            public long Width, Height;
        }

        public sealed class ComponentSizes
        {
            public Size[] Resolutions;
            public long MinWidth, MinHeight;
            public int MaxNumWide, MaxNumHigh;
        }

        public ComponentSizes[] Components;
        public long MinWidth, MinHeight;
        public int MaxNumWide, MaxNumHigh;

        public static JpxPrecinctSizes Get(JpxTileInfo tile)
        {
            int componentsCount = tile.Components.Count;
            long minWidth = long.MaxValue;
            long minHeight = long.MaxValue;
            int maxNumWide = 0;
            int maxNumHigh = 0;
            var sizePerComponent = new ComponentSizes[componentsCount];
            for (int c = 0; c < componentsCount; c++)
            {
                JpxTileComponent component = tile.Components[c];
                int decompositionLevelsCount = component.CodingStyleParameters.DecompositionLevelsCount;
                var sizePerResolution = new Size[decompositionLevelsCount + 1];
                long minWidthCurrentComponent = long.MaxValue;
                long minHeightCurrentComponent = long.MaxValue;
                int maxNumWideCurrentComponent = 0;
                int maxNumHighCurrentComponent = 0;
                int scale = 1;
                for (int r = decompositionLevelsCount; r >= 0; --r)
                {
                    JpxResolution resolution = component.Resolutions[r];
                    long widthCurrentResolution = (long)scale * resolution.PrecinctParameters.PrecinctWidth;
                    long heightCurrentResolution = (long)scale * resolution.PrecinctParameters.PrecinctHeight;
                    minWidthCurrentComponent = Math.Min(minWidthCurrentComponent, widthCurrentResolution);
                    minHeightCurrentComponent = Math.Min(minHeightCurrentComponent, heightCurrentResolution);
                    maxNumWideCurrentComponent = Math.Max(maxNumWideCurrentComponent, resolution.PrecinctParameters.NumPrecinctsWide);
                    maxNumHighCurrentComponent = Math.Max(maxNumHighCurrentComponent, resolution.PrecinctParameters.NumPrecinctsHigh);
                    sizePerResolution[r] = new Size { Width = widthCurrentResolution, Height = heightCurrentResolution };
                    scale <<= 1;
                }
                minWidth = Math.Min(minWidth, minWidthCurrentComponent);
                minHeight = Math.Min(minHeight, minHeightCurrentComponent);
                maxNumWide = Math.Max(maxNumWide, maxNumWideCurrentComponent);
                maxNumHigh = Math.Max(maxNumHigh, maxNumHighCurrentComponent);
                sizePerComponent[c] = new ComponentSizes
                {
                    Resolutions = sizePerResolution,
                    MinWidth = minWidthCurrentComponent,
                    MinHeight = minHeightCurrentComponent,
                    MaxNumWide = maxNumWideCurrentComponent,
                    MaxNumHigh = maxNumHighCurrentComponent,
                };
            }
            return new JpxPrecinctSizes
            {
                Components = sizePerComponent,
                MinWidth = minWidth,
                MinHeight = minHeight,
                MaxNumWide = maxNumWide,
                MaxNumHigh = maxNumHigh,
            };
        }

        // Returns the precinct index, or null when the position does not start a precinct. The width/height
        // roles in the division are the ones of pdf.js.
        public static double? GetPrecinctIndexIfExist(int pxIndex, int pyIndex, Size sizeInImageScale,
            long minWidth, long minHeight, JpxResolution resolution)
        {
            long posX = pxIndex * minWidth;
            long posY = pyIndex * minHeight;
            if (sizeInImageScale.Width == 0 || sizeInImageScale.Height == 0 ||
                posX % sizeInImageScale.Width != 0 || posY % sizeInImageScale.Height != 0)
            {
                return null;
            }
            double startPrecinctRowIndex = (double)posY / sizeInImageScale.Width * resolution.PrecinctParameters.NumPrecinctsWide;
            return (double)posX / sizeInImageScale.Height + startPrecinctRowIndex;
        }
    }

    internal sealed class PositionComponentResolutionLayerIterator : JpxIteratorBase
    {
        private readonly JpxPrecinctSizes _precinctsSizes;
        private int _l, _r, _c, _px, _py;

        public PositionComponentResolutionLayerIterator(JpxContext context) : base(context)
        {
            _precinctsSizes = JpxPrecinctSizes.Get(Tile);
        }

        public override JpxPacket NextPacket()
        {
            // Section B.12.1.4 Position-component-resolution-layer
            for (; _py < _precinctsSizes.MaxNumHigh; _py++)
            {
                for (; _px < _precinctsSizes.MaxNumWide; _px++)
                {
                    for (; _c < ComponentsCount; _c++)
                    {
                        JpxTileComponent component = Tile.Components[_c];
                        int decompositionLevelsCount = component.CodingStyleParameters.DecompositionLevelsCount;
                        for (; _r <= decompositionLevelsCount; _r++)
                        {
                            JpxResolution resolution = component.Resolutions[_r];
                            JpxPrecinctSizes.Size sizeInImageScale = _precinctsSizes.Components[_c].Resolutions[_r];
                            double? k = JpxPrecinctSizes.GetPrecinctIndexIfExist(_px, _py, sizeInImageScale,
                                _precinctsSizes.MinWidth, _precinctsSizes.MinHeight, resolution);
                            if (k == null)
                            {
                                continue;
                            }
                            for (; _l < LayersCount;)
                            {
                                JpxPacket packet = JpxTiles.CreatePacket(resolution, k.Value, _l);
                                _l++;
                                return packet;
                            }
                            _l = 0;
                        }
                        _r = 0;
                    }
                    _c = 0;
                }
                _px = 0;
            }
            throw new JpxException("Out of packets");
        }
    }

    internal sealed class ComponentPositionResolutionLayerIterator : JpxIteratorBase
    {
        private readonly JpxPrecinctSizes _precinctsSizes;
        private int _l, _r, _c, _px, _py;

        public ComponentPositionResolutionLayerIterator(JpxContext context) : base(context)
        {
            _precinctsSizes = JpxPrecinctSizes.Get(Tile);
        }

        public override JpxPacket NextPacket()
        {
            // Section B.12.1.5 Component-position-resolution-layer
            for (; _c < ComponentsCount; ++_c)
            {
                JpxTileComponent component = Tile.Components[_c];
                JpxPrecinctSizes.ComponentSizes precinctsIterationSizes = _precinctsSizes.Components[_c];
                int decompositionLevelsCount = component.CodingStyleParameters.DecompositionLevelsCount;
                for (; _py < precinctsIterationSizes.MaxNumHigh; _py++)
                {
                    for (; _px < precinctsIterationSizes.MaxNumWide; _px++)
                    {
                        for (; _r <= decompositionLevelsCount; _r++)
                        {
                            JpxResolution resolution = component.Resolutions[_r];
                            JpxPrecinctSizes.Size sizeInImageScale = precinctsIterationSizes.Resolutions[_r];
                            double? k = JpxPrecinctSizes.GetPrecinctIndexIfExist(_px, _py, sizeInImageScale,
                                precinctsIterationSizes.MinWidth, precinctsIterationSizes.MinHeight, resolution);
                            if (k == null)
                            {
                                continue;
                            }
                            for (; _l < LayersCount;)
                            {
                                JpxPacket packet = JpxTiles.CreatePacket(resolution, k.Value, _l);
                                _l++;
                                return packet;
                            }
                            _l = 0;
                        }
                        _r = 0;
                    }
                    _px = 0;
                }
                _py = 0;
            }
            throw new JpxException("Out of packets");
        }
    }
}
