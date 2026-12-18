#pragma warning disable CS0618 // the native engine is deprecated but still selectable
using System;
using System.Configuration;
using System.Linq;
using System.Reflection;
using PDFLibNet64;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Wrapping.x86;

namespace PdfViewerLibrary
{
    /// <summary>
    /// PdfWrapperCreator class
    /// </summary>
    public class PdfWrapperCreator
    {
        /// <summary>
        /// Gets the PDF wrapper.
        /// </summary>
        /// <returns>IPdfWrapper.</returns>
        public IPdfWrapper GetPdfWrapper()
        {
            return GetPdfWrapper(Engine);
        }

        /// <summary>
        /// Gets a PDF wrapper backed by the given engine, whatever <see cref="Engine" /> says.
        /// </summary>
        /// <param name="engine">The engine.</param>
        /// <returns>IPdfWrapper.</returns>
        public IPdfWrapper GetPdfWrapper(PdfEngineKind engine)
        {
            if (engine == PdfEngineKind.Managed)
            {
                return new Wrapping.Managed.PdfWrapper();
            }

            return PdfWrapper(AssemblyLoader.Assembly);
        }

        /// <summary>
        /// Name of the application setting that selects the engine (<c>Native</c> or <c>Managed</c>) when
        /// <see cref="Engine" /> has not been assigned.
        /// </summary>
        public const string EngineSettingName = "PdfViewerLibrary.Engine";

        private static PdfEngineKind? _engine;
        private static PdfEngineKind? _settingEngine;

        /// <summary>
        /// Gets or sets the engine used by <see cref="GetPdfWrapper()" />. When it has not been assigned the
        /// <c>PdfViewerLibrary.Engine</c> application setting decides; without it (or with an unknown value) the engine is
        /// <see cref="PdfEngineKind.Managed" />. An assigned value wins over the setting.
        /// </summary>
        public static PdfEngineKind Engine
        {
            get => _engine ?? (_settingEngine ?? (_settingEngine = ReadEngineSetting())).Value;
            set => _engine = value;
        }

        /// <summary>Forgets an assigned <see cref="Engine" />, so that the application setting applies again.</summary>
        internal static void ResetEngine()
        {
            _engine = null;
            _settingEngine = null;
        }

        internal static PdfEngineKind ParseEngineSetting(string setting)
        {
            // Only the names are accepted: Enum.TryParse would also take numbers such as "1" or "+1".
            var name = setting == null ? string.Empty : setting.Trim();
            if (string.Equals(name, nameof(PdfEngineKind.Managed), StringComparison.OrdinalIgnoreCase))
            {
                return PdfEngineKind.Managed;
            }

            if (string.Equals(name, nameof(PdfEngineKind.Native), StringComparison.OrdinalIgnoreCase))
            {
                return PdfEngineKind.Native;
            }

            return PdfEngineKind.Managed;
        }

        private static PdfEngineKind ReadEngineSetting()
        {
            string setting = null;
            try
            {
                setting = ConfigurationManager.AppSettings[EngineSettingName];
            }
            catch (ConfigurationErrorsException)
            {
            }

            return ParseEngineSetting(setting);
        }

        private static IPdfWrapper PdfWrapper(Assembly assembly)
        {
            var is64BitProcess = X64Detector.Is64BitProcess;
            if (is64BitProcess)
            {
                if (GetPdfWrapper64(out var pdfWrapper, assembly))
                {
                    return pdfWrapper;
                }
            }
            else
            {
                if (GetPdfWrapper32(out var pdfWrapper, assembly))
                {
                    return pdfWrapper;
                }
            }

            return null;
        }

        /// <summary>
        /// Gets the PDF wrapper32.
        /// </summary>
        /// <param name="pdfWrapper">The PDF wrapper.</param>
        /// <param name="assembly"></param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private static bool GetPdfWrapper32(out IPdfWrapper pdfWrapper, Assembly assembly)
        {
            var type = assembly.GetType("PDFLibNet32.PDFWrapper");
            if (type != null)
            {
                var constructorInfo = type.GetConstructor(new Type[0]);
                if (constructorInfo != null)
                {
                    var item = (PDFLibNet32.PDFWrapper) constructorInfo.Invoke(new object[0]);
                    {
                        pdfWrapper = new PdfWrapper(item);
                        return true;
                    }
                }
            }

            pdfWrapper = null;
            return false;
        }

        /// <summary>
        /// Gets the PDF wrapper64.
        /// </summary>
        /// <param name="pdfWrapper">The PDF wrapper.</param>
        /// <param name="assembly"></param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private static bool GetPdfWrapper64(out IPdfWrapper pdfWrapper, Assembly assembly)
        {
            var type = assembly.GetType("PDFLibNet64.PDFWrapper");
            if (type != null)
            {
                var constructorInfo = type.GetConstructor(new Type[0]);
                if (constructorInfo != null)
                {
                    var item = (PDFWrapper) constructorInfo.Invoke(new object[0]);
                    {
                        pdfWrapper = new Wrapping.x64.PdfWrapper(item);
                        return true;
                    }
                }
            }

            pdfWrapper = null;
            return false;
        }
    }
}