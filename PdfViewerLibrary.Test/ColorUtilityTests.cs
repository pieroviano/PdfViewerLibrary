using System;
using System.ComponentModel;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Utility;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests for <see cref="ColorUtility" />.
    /// </summary>
    public class ColorUtilityTests
    {
        [Fact]
        public void CheckValidEnumValue_AcceptsAValueOfTheEnum()
        {
            ColorUtility.CheckValidEnumValue("orientation", Orientation.Vertical, typeof(Orientation));
        }

        [Fact]
        public void CheckValidEnumValue_RejectsAValueOutsideTheEnum()
        {
            var ex = Assert.Throws<InvalidEnumArgumentException>(
                () => ColorUtility.CheckValidEnumValue("orientation", (Orientation)42, typeof(Orientation)));

            Assert.Contains("orientation", ex.Message);
        }
    }
}
