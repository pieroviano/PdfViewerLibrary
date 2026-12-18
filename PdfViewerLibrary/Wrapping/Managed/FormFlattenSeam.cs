using System;
using System.Linq;
using System.Reflection;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// The one place that saves a flattened form. The engine API for it (<c>FormSaveOptions</c> with Flatten and
    /// IncludeSignatures, and the matching <c>AcroForm.Save(PdfFile, FormSaveOptions)</c> overload) is added by a parallel
    /// engine task. Until it is merged this throws <see cref="NotSupportedException" />; the lookup is by name so that
    /// the merged engine is picked up without a change here. After the merge replace the reflection by a direct call.
    /// </summary>
    internal static class FormFlattenSeam
    {
        /// <summary>True when the engine offers the flatten save (the lookup of <see cref="Save" /> succeeds).</summary>
        public static bool IsAvailable
        {
            get
            {
                Type optionsType;
                return Find(out optionsType) != null;
            }
        }

        private static MethodInfo Find(out Type optionsType)
        {
            optionsType = typeof(PdfFile).Assembly.GetTypes().FirstOrDefault(t => t.Name == "FormSaveOptions");
            var save = optionsType == null ? null : typeof(PdfViewerLibrary.Engine.Forms.AcroForm).GetMethod("Save", new[] { typeof(PdfFile), optionsType });
            return save != null && save.ReturnType == typeof(byte[]) ? save : null;
        }

        /// <summary>The document bytes with the form saved flattened.</summary>
        public static byte[] Save(PdfFile file, PdfFormSaveOptions options)
        {
            var form = file.AcroForm;
            if (form == null)
            {
                // Nothing to flatten.
                return (byte[]) PdfDocumentWriter.GetOriginalBytes(file).Clone();
            }

            Type optionsType;
            var save = Find(out optionsType);
            if (save == null)
            {
                throw new NotSupportedException("Flattening is not available in this engine build.");
            }

            var engineOptions = Activator.CreateInstance(optionsType);
            Set(optionsType, engineOptions, "Flatten", options.Flatten);
            Set(optionsType, engineOptions, "IncludeSignatures", options.IncludeSignatures);
            try
            {
                return (byte[]) save.Invoke(form, new[] { file, engineOptions });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw ex.InnerException;
            }
        }

        private static void Set(Type type, object instance, string name, bool value)
        {
            var property = type.GetProperty(name);
            if (property == null || !property.CanWrite)
            {
                throw new NotSupportedException("The engine option " + name + " is not available.");
            }

            property.SetValue(instance, value, null);
        }
    }
}
