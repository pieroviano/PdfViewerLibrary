// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="AssemblyLoader.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;
using System.IO;
using System.Reflection;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     AssemblyLoader class
    /// </summary>
    public static class AssemblyLoader
    {

        ///
        /// Consts defined in WINBASE.H
        ///
        [Flags]
        internal enum MoveFileFlags
        {
            MOVEFILE_REPLACE_EXISTING = 1,
            MOVEFILE_COPY_ALLOWED = 2,
            MOVEFILE_DELAY_UNTIL_REBOOT = 4, //This value can be used only if the process is in the context of a user who belongs to the administrators group or the LocalSystem account
            MOVEFILE_WRITE_THROUGH = 8
        }


        /// <summary>
        /// Marks the file for deletion during next system reboot
        /// </summary>
        /// <param name="lpExistingFileName">The current name of the file or directory on the local computer.</param>
        /// <param name="lpNewFileName">The new name of the file or directory on the local computer.</param>
        /// <param name="dwFlags">MoveFileFlags</param>
        /// <returns>bool</returns>
        /// <remarks>http://msdn.microsoft.com/en-us/library/aa365240(VS.85).aspx</remarks>
        [System.Runtime.InteropServices.DllImportAttribute("kernel32.dll", EntryPoint = "MoveFileEx")]
        internal static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName,
            MoveFileFlags dwFlags);

        /// <summary>
        ///     Initializes the <see cref="AssemblyLoader" /> class.
        /// </summary>
        static AssemblyLoader()
        {
            PdfLibNetLibraryAssembly = LoadFrom(ExtractResource("PdfViewerLibrary.PdfLibNetLibrary.dll"));
            if (X64Detector.Is64BitProcess)
            {
                Assembly = LoadFrom(ExtractResource("PdfViewerLibrary.PDFLibNet64.dll"));
            }
            else
            {
                Assembly = LoadFrom(ExtractResource("PdfViewerLibrary.PDFLibNet32.dll"));
            }
            AppDomain.CurrentDomain.AssemblyResolve +=
                new ResolveEventHandler(CurrentDomain_AssemblyResolve);
        }

        static Assembly CurrentDomain_AssemblyResolve(object sender,
            ResolveEventArgs args)
        {
            var assemblyname = new AssemblyName(args.Name).Name;
            if ("PdfLibNet64" == assemblyname || "PdfLibNet32" == assemblyname)
                return Assembly;
            if ("PdfLibNetLibrary" == assemblyname)
                return PdfLibNetLibraryAssembly;
            return null;
        }

        private static Assembly LoadFrom(string assemblyFile)
        {
            return AppDomain.CurrentDomain.Load(Assembly.LoadFrom(assemblyFile).GetName());
        }

        /// <summary>
        ///     Gets the assembly.
        /// </summary>
        /// <value>The assembly.</value>
        public static Assembly Assembly { get; }

        public static Assembly PdfLibNetLibraryAssembly { get; set; }

        private static string ExtractResource(string resourceName)
        {
            var assembly = typeof(AssemblyLoader).Assembly;

            using (var resourceStream = assembly.GetManifestResourceStream(resourceName))
            {
                if (resourceStream == null)
                {
                    return null;
                }

                var bytes = new byte[resourceStream.Length];
                resourceStream.Read(bytes, 0, bytes.Length);
                var environmentVariable = Environment.GetEnvironmentVariable("Temp");
                if (environmentVariable != null)
                {
                    var changeExtension = Path.Combine(environmentVariable, resourceName.Substring(resourceName.IndexOf('.') + 1));
                    if (!File.Exists(changeExtension))
                    {
                        File.WriteAllBytes(changeExtension, bytes);
                        MoveFileEx(changeExtension, null, MoveFileFlags.MOVEFILE_DELAY_UNTIL_REBOOT);
                    }
                    return changeExtension;
                }

                return null;
            }
        }
    }
}