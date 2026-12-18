using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace PdfViewerLibrary.Platform.Gtk
{
    /// <summary>
    /// Gaps of the Gtk.Windows.Forms type descriptors that the designer resources of this library hit. Remove an entry when the
    /// layer provides the converter itself.
    /// </summary>
    internal static class GtkResourceCompatibility
    {
        /// <summary>
        /// Registers a converter for <see cref="Padding" />: Gtk.Windows.Forms has none, and the <c>.resx</c> files store the
        /// paddings as text ("3, 3, 3, 3"), so reading them would throw <see cref="NotSupportedException" />.
        /// </summary>
        [ModuleInitializer]
        internal static void Initialize()
        {
            if (!TypeDescriptor.GetConverter(typeof(Padding)).CanConvertFrom(typeof(string)))
            {
                TypeDescriptor.AddAttributes(typeof(Padding), new TypeConverterAttribute(typeof(PaddingTextConverter)));
            }
        }

        /// <summary>Converts a <see cref="Padding" /> from and to the "all" or "left, top, right, bottom" text of the resources.</summary>
        internal sealed class PaddingTextConverter : TypeConverter
        {
            public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
            {
                return sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);
            }

            public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType)
            {
                return destinationType == typeof(string) || base.CanConvertTo(context, destinationType);
            }

            public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
            {
                var text = value as string;
                if (text == null)
                {
                    return base.ConvertFrom(context, culture, value);
                }

                text = text.Trim();
                if (text.Length == 0)
                {
                    return null;
                }

                culture = culture ?? CultureInfo.CurrentCulture;
                var parts = text.Split(new[] { culture.TextInfo.ListSeparator }, StringSplitOptions.None);
                var values = new int[parts.Length];
                for (var i = 0; i < parts.Length; i++)
                {
                    values[i] = int.Parse(parts[i].Trim(), NumberStyles.Integer, culture);
                }

                switch (values.Length)
                {
                    case 1:
                        return new Padding(values[0]);
                    case 4:
                        return new Padding(values[0], values[1], values[2], values[3]);
                    default:
                        throw new ArgumentException("The padding text must have one or four values: " + text, nameof(value));
                }
            }

            public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
            {
                if (destinationType == typeof(string) && value is Padding)
                {
                    var padding = (Padding)value;
                    var separator = (culture ?? CultureInfo.CurrentCulture).TextInfo.ListSeparator + " ";
                    return string.Join(separator, padding.Left.ToString(culture), padding.Top.ToString(culture), padding.Right.ToString(culture), padding.Bottom.ToString(culture));
                }

                return base.ConvertTo(context, culture, value, destinationType);
            }
        }
    }
}
