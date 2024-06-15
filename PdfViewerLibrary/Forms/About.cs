// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="About.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    /// About class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    internal partial class About : Form
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="About"/> class.
        /// </summary>
        public About()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Gets or sets the assembly title.
        /// </summary>
        /// <value>The assembly title.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyTitle { get; set; } = GetAssemblyTitle();

        /// <summary>
        /// Gets or sets the assembly.
        /// </summary>
        /// <value>The assembly.</value>
        public static Assembly Assembly { get; set; } = Assembly.GetExecutingAssembly();

        /// <summary>
        /// Gets or sets the assembly version.
        /// </summary>
        /// <value>The assembly version.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyVersion { get; set; } = Assembly.GetName().Version.ToString();

        /// <summary>
        /// Gets or sets the assembly description.
        /// </summary>
        /// <value>The assembly description.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyDescription { get; set; } = GetAssemblyDescription();

        /// <summary>
        /// Gets or sets the assembly product.
        /// </summary>
        /// <value>The assembly product.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyProduct { get; set; } = GetAssemblyProduct();

        /// <summary>
        /// Gets or sets the assembly copyright.
        /// </summary>
        /// <value>The assembly copyright.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyCopyright { get; set; } = GetAssemblyCopyright();

        /// <summary>
        /// Gets or sets the assembly company.
        /// </summary>
        /// <value>The assembly company.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string AssemblyCompany { get; set; } = GetAssemblyCompany();

        /// <summary>
        /// Handles the Load event of the frmAbout control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void frmAbout_Load(object sender, EventArgs e)
        {
            Initialize();
        }

        /// <summary>
        /// Gets the assembly company.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetAssemblyCompany()
        {
// Get all Company attributes on this assembly
            var attributes = Assembly.GetCustomAttributes(typeof(AssemblyCompanyAttribute), false);
            // If there aren't any Company attributes, return an empty string
            if (attributes.Length == 0)
            {
                return "";
            }

            // If there is a Company attribute, return its value
            return ((AssemblyCompanyAttribute) attributes[0]).Company;
        }

        /// <summary>
        /// Gets the assembly copyright.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetAssemblyCopyright()
        {
// Get all Copyright attributes on this assembly
            var attributes = Assembly.GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);
            // If there aren't any Copyright attributes, return an empty string
            if (attributes.Length == 0)
            {
                return "";
            }

            // If there is a Copyright attribute, return its value
            return ((AssemblyCopyrightAttribute) attributes[0]).Copyright;
        }


        /// <summary>
        /// Gets the assembly description.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetAssemblyDescription()
        {
// Get all Description attributes on this assembly
            var attributes = Assembly.GetCustomAttributes(typeof(AssemblyDescriptionAttribute), false);
            // If there aren't any Description attributes, return an empty string
            if (attributes.Length == 0)
            {
                return "";
            }

            // If there is a Description attribute, return its value
            return ((AssemblyDescriptionAttribute) attributes[0]).Description;
        }

        /// <summary>
        /// Gets the assembly product.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetAssemblyProduct()
        {
// Get all Product attributes on this assembly
            var attributes = Assembly.GetCustomAttributes(typeof(AssemblyProductAttribute), false);
            // If there aren't any Product attributes, return an empty string
            if (attributes.Length == 0)
            {
                return "";
            }

            // If there is a Product attribute, return its value
            return ((AssemblyProductAttribute) attributes[0]).Product;
        }

        /// <summary>
        /// Gets the assembly title.
        /// </summary>
        /// <returns>System.String.</returns>
        private static string GetAssemblyTitle()
        {
// Get all Title attributes on this assembly
            var attributes = Assembly.GetCustomAttributes(typeof(AssemblyTitleAttribute), false);
            // If there is at least one Title attribute
            if (attributes.Length > 0)
            {
                // Select the first one
                var titleAttribute = (AssemblyTitleAttribute) attributes[0];
                // If it is not an empty string, return it
                if (titleAttribute.Title != "")
                {
                    return titleAttribute.Title;
                }
            }

            // If there was no Title attribute, or if the Title attribute was the empty string, return the .exe name
            return Path.GetFileNameWithoutExtension(Assembly.CodeBase);
        }

        /// <summary>
        /// Initializes this instance.
        /// </summary>
        private void Initialize()
        {
            Text = string.Format(Text + " {0}", AssemblyTitle);
            labelProductName.Text = AssemblyProduct;
            labelVersion.Text = $@"Version {AssemblyVersion}";
            labelCopyright.Text = AssemblyCopyright;
            labelCompanyName.Text = AssemblyCompany;
            textBoxDescription.Text = AssemblyDescription;
        }
    }
}