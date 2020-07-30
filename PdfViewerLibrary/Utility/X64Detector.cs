// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="X64Detector.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// X64Detector class
    /// </summary>
    public static class X64Detector
    {
        /// <summary>
        /// Gets a value indicating whether [is64 bit process].
        /// </summary>
        /// <value><c>true</c> if [is64 bit process]; otherwise, <c>false</c>.</value>
        public static bool Is64BitProcess { get; } = IntPtr.Size == 8;

        /// <summary>
        /// Gets a value indicating whether [is64 bit].
        /// </summary>
        /// <value><c>true</c> if [is64 bit]; otherwise, <c>false</c>.</value>
        public static bool Is64Bit { get; } = Is64BitProcess || InternalCheckIsWow64;

        /// <summary>
        /// Gets a value indicating whether [internal check is wow64].
        /// </summary>
        /// <value><c>true</c> if [internal check is wow64]; otherwise, <c>false</c>.</value>
        private static bool InternalCheckIsWow64
        {
            get
            {
                if (Environment.OSVersion.Version.Major == 5 && Environment.OSVersion.Version.Minor >= 1 ||
                    Environment.OSVersion.Version.Major >= 6)
                {
                    using (var p = Process.GetCurrentProcess())
                    {
                        bool retVal;
                        if (!IsWow64Process(p.Handle, out retVal))
                        {
                            return false;
                        }

                        return retVal;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Determines whether [is wow64 process] [the specified h process].
        /// </summary>
        /// <param name="hProcess">The h process.</param>
        /// <param name="wow64Process">if set to <c>true</c> [wow64 process].</param>
        /// <returns><c>true</c> if [is wow64 process] [the specified h process]; otherwise, <c>false</c>.</returns>
        [DllImport("kernel32.dll", SetLastError = true, CallingConvention = CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWow64Process(
            [In] IntPtr hProcess,
            [Out] out bool wow64Process
        );
    }
}