namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// Names of the standard paper sizes, as the native engine reports them. Observed on the reference
    /// corpus: "letter" for 612 x 792 points, "A4" for 595 x 842 (595.28 x 841.89 included) and "unknown"
    /// for anything else, with a tolerance of 0.3 points; other ISO sizes are not named by the native engine.
    /// </summary>
    internal static class PaperSizes
    {
        private const double Tolerance = 0.3;

        public static string GetName(double widthPoints, double heightPoints)
        {
            if (Matches(widthPoints, heightPoints, 612, 792))
            {
                return "letter";
            }

            if (Matches(widthPoints, heightPoints, 595, 842))
            {
                return "A4";
            }

            return "unknown";
        }

        private static bool Matches(double width, double height, double expectedWidth, double expectedHeight)
        {
            return System.Math.Abs(width - expectedWidth) <= Tolerance &&
                   System.Math.Abs(height - expectedHeight) <= Tolerance;
        }
    }
}
