using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PdfViewerLibrary.Forms
{
    /// <summary>
    ///     About class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    internal partial class About : Form
    {
        public About()
        {
            InitializeComponent();
        }

        public string AssemblyTitle { get; set; } = GetAssemblyTitle();

        public static Assembly Assembly { get; set; } = Assembly.GetExecutingAssembly();

        public string AssemblyVersion { get; set; } = Assembly.GetName().Version.ToString();

        public string AssemblyDescription { get; set; } = GetAssemblyDescription();

        public string AssemblyProduct { get; set; } = GetAssemblyProduct();

        public string AssemblyCopyright { get; set; } = GetAssemblyCopyright();

        public string AssemblyCompany { get; set; } = GetAssemblyCompany();

        private void frmAbout_Load(object sender, EventArgs e)
        {
            Initialize();
        }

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