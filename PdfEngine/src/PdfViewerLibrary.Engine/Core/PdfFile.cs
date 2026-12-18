// Ported from pdf.js src/core/document.js (PDFDocument: checkHeader, linearization, startXRef, parseStartXRef,
// parse, fingerprints, find) and src/core/pdf_manager.js (initDocument, opening steps only) and the recovery
// retry of src/core/worker.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// The page tree is exposed through <see cref="Catalog"/>; checkFirstPage/checkLastPage and XFA are not ported. Callers
// that detect an unusable page tree should call <see cref="Recover"/>, the equivalent of pdf.js throwing
// XRefParseException there and the worker reopening with recoveryMode.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>An opened PDF file: header, linearization data and the cross-reference table.</summary>
    public sealed class PdfFile
    {
        private static readonly byte[] PdfHeaderSignature = { 0x25, 0x50, 0x44, 0x46, 0x2d };
        private static readonly byte[] StartXRefSignature = { 0x73, 0x74, 0x61, 0x72, 0x74, 0x78, 0x72, 0x65, 0x66 };
        private static readonly byte[] EndobjSignature = { 0x65, 0x6e, 0x64, 0x6f, 0x62, 0x6a };
        private static readonly Regex PdfVersionRegExp = new Regex(@"^[1-9]\.\d$", RegexOptions.ECMAScript);

        private bool _linearizationRead;
        private LinearizationInfo _linearization;
        private bool _startXRefRead;
        private int _startXRef;
        private string[] _fingerprints;
        private Catalog _catalog;
        private DocumentInfo _documentInfo;

        private PdfFile(BaseStream stream, string password)
        {
            if (stream.Length <= 0)
            {
                throw new InvalidPdfException("The PDF file is empty, i.e. its size is zero bytes.");
            }
            Stream = stream;
            Xref = new XRef(stream, this, password);
        }

        /// <summary>The whole file, positioned from the %PDF- header.</summary>
        public BaseStream Stream { get; private set; }

        public XRef Xref { get; private set; }

        /// <summary>The selected trailer dictionary.</summary>
        public Dict Trailer { get { return Xref.Trailer; } }

        /// <summary>The catalog dictionary (the trailer's /Root).</summary>
        public Dict Root { get { return Xref.Root; } }

        /// <summary>
        /// The catalog (page tree, outline, destinations, metadata), created on first use over <see cref="Root"/>.
        /// Like pdf.js, metadata decryption follows the /EncryptMetadata flag of the security handler.
        /// </summary>
        public Catalog Catalog
        {
            get
            {
                if (_catalog == null)
                {
                    var factory = Xref.Encrypt as CipherTransformFactory;
                    bool encryptMetadata = factory == null || factory.EncryptMetadata;
                    _catalog = new Catalog(Root, Xref, encryptMetadata, null, Permissions);
                }
                return _catalog;
            }
        }

        /// <summary>The interactive form of the document (<see cref="Catalog.AcroForm"/>), or null when it has none.</summary>
        public Forms.AcroForm AcroForm { get { return Catalog.AcroForm; } }

        /// <summary>
        /// The /P permission bits of the /Encrypt dictionary (pdf.js Catalog.permissions), or null when the document
        /// is not encrypted or /P is missing or not a number.
        /// </summary>
        public int? Permissions
        {
            get
            {
                var encrypt = Xref.Trailer.Get("Encrypt") as Dict;
                if (encrypt == null) return null;
                object flags = encrypt.Get("P");
                if (!PdfNumber.IsNumber(flags)) return null;
                // The unsigned form (4294967292) and the signed form (-4) are the same 32 bits.
                double d = PdfNumber.ToDouble(flags);
                if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) >= 9.0e18) return null;
                return unchecked((int)(long)d);
            }
        }

        /// <summary>The trailer's /Info dictionary with text strings decoded; empty when absent or invalid.</summary>
        public DocumentInfo DocumentInfo
        {
            get { return _documentInfo ?? (_documentInfo = DocumentInfo.Read(Xref.Trailer)); }
        }

        /// <summary>The header version such as "1.7", or null when the header is absent or invalid.</summary>
        public string Version { get; private set; }

        /// <summary>The linearization dictionary data, or null when the file is not linearized.</summary>
        public LinearizationInfo Linearization
        {
            get
            {
                if (!_linearizationRead)
                {
                    try
                    {
                        _linearization = Core.Linearization.Create(Stream);
                    }
                    catch (Exception err)
                    {
                        PdfLog.Information(err.ToString());
                    }
                    _linearizationRead = true;
                }
                return _linearization;
            }
        }

        public bool IsLinearized { get { return Linearization != null; } }

        /// <summary>Offset (relative to the header) the xref chain starts at.</summary>
        public int StartXRef
        {
            get
            {
                if (!_startXRefRead)
                {
                    _startXRef = FindStartXRef();
                    _startXRefRead = true;
                }
                return _startXRef;
            }
        }

        /// <summary>
        /// Hex fingerprint of the document: the first /ID entry when valid, else the MD5 of the first 1024 bytes
        /// (pdf.js <c>fingerprints[0]</c>).
        /// </summary>
        public string Fingerprint { get { return Fingerprints[0]; } }

        /// <summary>Hex fingerprints of the original and, when different and valid, the modified /ID; the second may be null.</summary>
        public string[] Fingerprints
        {
            get
            {
                if (_fingerprints == null) _fingerprints = ComputeFingerprints();
                return _fingerprints;
            }
        }

        public static PdfFile Open(byte[] data, string password = null)
        {
            if (data == null) throw new ArgumentNullException("data");
            return Open(new Stream(data), password);
        }

        public static PdfFile Open(System.IO.Stream stream, string password = null)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            var ms = new System.IO.MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0) ms.Write(chunk, 0, read);
            return Open(ms.ToArray(), password);
        }

        /// <summary>Opens a stream; falls back to rebuilding the table when the normal parse reports XRefParseException.</summary>
        public static PdfFile Open(BaseStream stream, string password = null)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            var file = new PdfFile(stream, password);
            try
            {
                file.Initialize(false);
            }
            catch (XRefParseException)
            {
                file.Initialize(true);
            }
            return file;
        }

        /// <summary>Reparses the document by scanning all objects (pdf.js <c>initDocument(recoveryMode = true)</c>).</summary>
        public void Recover()
        {
            Initialize(true);
        }

        private void Initialize(bool recoveryMode)
        {
            CheckHeader();
            Xref.SetStartXRef(StartXRef);
            Xref.Parse(recoveryMode);
            _fingerprints = null;
            _catalog = null;
            _documentInfo = null;
        }

        // Find the header, get the PDF format version and setup the stream to start from the header.
        private void CheckHeader()
        {
            BaseStream stream = Stream;
            stream.Reset();

            if (!Find(stream, PdfHeaderSignature))
            {
                // May not be a PDF file, but don't throw an error and let parsing continue.
                return;
            }
            stream.MoveStart();

            // Skip over the "%PDF-" prefix, since it was found above.
            stream.Skip(PdfHeaderSignature.Length);
            // Read the PDF format version.
            var version = new StringBuilder();
            int ch;
            while ((ch = stream.GetByte()) > 0x20 && version.Length < 7) version.Append((char)ch);

            string v = version.ToString();
            if (PdfVersionRegExp.IsMatch(v))
            {
                Version = v;
            }
            else
            {
                PdfLog.Warn("Invalid PDF header version: " + v);
            }
        }

        private int FindStartXRef()
        {
            BaseStream stream = Stream;
            int start = StreamStart(stream);
            int startXRef = 0;

            if (Linearization != null)
            {
                // Find the end of the first object.
                stream.Reset();
                if (Find(stream, EndobjSignature))
                {
                    stream.Skip(6);

                    int ch = stream.PeekByte();
                    while (CoreUtils.IsWhiteSpace(ch))
                    {
                        stream.Pos++;
                        ch = stream.PeekByte();
                    }
                    startXRef = stream.Pos - start;
                }
            }
            else
            {
                // Find `startxref` by checking backwards from the end of the file.
                const int step = 1024;
                int startXRefLength = StartXRefSignature.Length;
                bool found = false;
                int pos = stream.End;

                while (!found && pos > 0)
                {
                    pos -= step - startXRefLength;
                    if (pos < 0) pos = 0;
                    stream.Pos = pos;
                    found = Find(stream, StartXRefSignature, step, true);
                }

                if (found)
                {
                    stream.Skip(9);
                    int ch;
                    do
                    {
                        ch = stream.GetByte();
                    } while (CoreUtils.IsWhiteSpace(ch));
                    var str = new StringBuilder();
                    while (ch >= 0x20 && ch <= 0x39)
                    {
                        str.Append((char)ch);
                        ch = stream.GetByte();
                    }
                    startXRef = ParseInt(str.ToString());
                }
            }
            return startXRef;
        }

        // JS parseInt(str, 10), with NaN mapped to 0 as the caller does.
        private static int ParseInt(string s)
        {
            int i = 0;
            while (i < s.Length && (s[i] == ' ' || (s[i] >= '\t' && s[i] <= '\r') || s[i] == '\xA0')) i++;
            bool neg = false;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
            {
                neg = s[i] == '-';
                i++;
            }
            int digits = 0;
            double acc = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9')
            {
                acc = acc * 10 + (s[i] - '0');
                i++;
                digits++;
            }
            if (digits == 0) return 0;
            return PdfNumber.ToInt(neg ? -acc : acc);
        }

        private static int StreamStart(BaseStream stream)
        {
            var s = stream as Stream;
            return s != null ? s.Start : 0;
        }

        private string[] ComputeFingerprints()
        {
            const int FingerprintFirstBytes = 1024;
            byte[] hashOriginal;
            byte[] hashModified = null;

            var id = Xref.Trailer.Get("ID") as List<object>;
            string id0 = id != null && id.Count > 0 ? id[0] as string : null;
            if (Validate(id0))
            {
                hashOriginal = CoreUtils.StringToBytes(id0);
                string id1 = id.Count > 1 ? id[1] as string : null;
                if (id1 != id0 && Validate(id1)) hashModified = CoreUtils.StringToBytes(id1);
            }
            else
            {
                // pdf.js hashes a fixed 1024-byte window, so short files are zero-padded.
                var head = new byte[FingerprintFirstBytes];
                byte[] got = Stream.GetByteRange(0, FingerprintFirstBytes);
                Buffer.BlockCopy(got, 0, head, 0, Math.Min(got.Length, FingerprintFirstBytes));
                hashOriginal = CryptoHashes.CalculateMD5(head, 0, head.Length);
            }
            return new[] { ToHex(hashOriginal), hashModified != null ? ToHex(hashModified) : null };
        }

        private static bool Validate(string data)
        {
            return data != null && data.Length == 16 && data != new string('\0', 16);
        }

        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        private static bool Find(BaseStream stream, byte[] signature, int limit = 1024, bool backwards = false)
        {
            int signatureLength = signature.Length;

            byte[] scanBytes = stream.PeekBytes(limit);
            int scanLength = scanBytes.Length - signatureLength;

            if (scanLength <= 0) return false;
            if (backwards)
            {
                int signatureEnd = signatureLength - 1;

                int pos = scanBytes.Length - 1;
                while (pos >= signatureEnd)
                {
                    int j = 0;
                    while (j < signatureLength && scanBytes[pos - j] == signature[signatureEnd - j]) j++;
                    if (j >= signatureLength)
                    {
                        // `signature` found.
                        stream.Pos += pos - signatureEnd;
                        return true;
                    }
                    pos--;
                }
            }
            else
            {
                // forwards
                int pos = 0;
                while (pos <= scanLength)
                {
                    int j = 0;
                    while (j < signatureLength && scanBytes[pos + j] == signature[j]) j++;
                    if (j >= signatureLength)
                    {
                        // `signature` found.
                        stream.Pos += pos;
                        return true;
                    }
                    pos++;
                }
            }
            return false;
        }
    }
}
