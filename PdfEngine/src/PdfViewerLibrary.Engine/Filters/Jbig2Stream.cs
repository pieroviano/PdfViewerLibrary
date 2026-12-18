// Ported from pdf.js src/core/jbig2_stream.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>
    /// JBIG2 filter: decodes the whole image on the first read, optionally using the /JBIG2Globals stream of the
    /// decode parameters. The output is 1 bit per pixel with the colors inverted (PDF: 0 = black).
    /// </summary>
    internal sealed class Jbig2Stream : DecodeStream
    {
        private readonly BaseStream _stream;
        private readonly int? _maybeLength;
        private readonly Dict _params;

        public Jbig2Stream(BaseStream stream, int? maybeLength, Dict @params) : base(maybeLength ?? 0)
        {
            _stream = stream;
            Dict = stream.Dict;
            _maybeLength = maybeLength;
            _params = @params;
        }

        public override BaseStream Source
        {
            get { return _stream; }
        }

        // No-op as in pdf.js: ReadBlock always parses the entire image and inserts all of its data into the buffer.
        protected override byte[] EnsureBuffer(int requested)
        {
            return Buffer;
        }

        public override void ReadBlock()
        {
            CodecGuard.Run("JBIG2", ReadBlockCore);
        }

        private void ReadBlockCore()
        {
            if (Eof)
            {
                return;
            }
            var jbig2Image = new Jbig2Image();

            var chunks = new List<Jbig2Chunk>();
            if (_params != null)
            {
                var globalsStream = _params.Get("JBIG2Globals") as BaseStream;
                if (globalsStream != null)
                {
                    byte[] globals = globalsStream.GetBytes();
                    chunks.Add(new Jbig2Chunk { Data = globals, Start = 0, End = globals.Length });
                }
            }
            // If the length is unknown we get the entire stream.
            byte[] bytes = _stream.GetBytes(_maybeLength ?? 0);
            chunks.Add(new Jbig2Chunk { Data = bytes, Start = 0, End = bytes.Length });
            byte[] data = jbig2Image.ParseChunks(chunks);
            int dataLength = data.Length;

            // JBIG2 had black as 1 and white as 0, inverting the colors
            for (int i = 0; i < dataLength; i++)
            {
                data[i] ^= 0xff;
            }
            Buffer = data;
            BufferLength = dataLength;
            Eof = true;
        }
    }
}
