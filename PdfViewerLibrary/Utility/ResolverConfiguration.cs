// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 06-27-2021
//
// Last Modified By : Piero Viano
// Last Modified On : 06-27-2021
// ***********************************************************************
// <copyright file="ResolverConfiguration.cs" company="Piero Viano">
//     Copyright © Piero Viano 2019 - 2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;
using System.Collections.Generic;
using System.Reflection;
using CoreLibrary.Interfaces.IoC;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     Class ResolverConfiguration.
    ///     Implements the <see cref="CoreLibrary.Interfaces.IoC.IResolverConfiguration" />
    /// </summary>
    /// <seealso cref="CoreLibrary.Interfaces.IoC.IResolverConfiguration" />
    public class ResolverConfiguration : IResolverConfiguration
    {
        /// <summary>
        ///     The parent
        /// </summary>
        private readonly IResolverConfiguration _parent;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ResolverConfiguration" /> class.
        /// </summary>
        /// <param name="parent">The parent.</param>
        public ResolverConfiguration(IResolverConfiguration parent)
        {
            _parent = parent;
        }

        /// <summary>
        ///     Configures the assemblies.
        /// </summary>
        public unsafe void ConfigureAssemblies()
        {
            AssempliesToSkip.Add("PdfLibNetLibrary, Version=1.0.0.0, Culture=neutral, PublicKeyToken=edb8ba7a3bfbfbcc");
            AssempliesToSkip.Add("PdfLibNet64, Version=1.0.7.0, Culture=neutral, PublicKeyToken=edb8ba7a3bfbfbcc");
            AssempliesToSkip.Add("PdfLibNet32, Version=1.0.7.0, Culture=neutral, PublicKeyToken=edb8ba7a3bfbfbcc");
        }

        /// <summary>
        ///     Gets the assemplies to skip.
        /// </summary>
        /// <value>The assemplies to skip.</value>
        public List<string> AssempliesToSkip => _parent.AssempliesToSkip;

        /// <summary>
        ///     Gets the loaded assemplies.
        /// </summary>
        /// <value>The loaded assemplies.</value>
        public Dictionary<string, Assembly> LoadedAssemplies => _parent.LoadedAssemplies;
    }
}