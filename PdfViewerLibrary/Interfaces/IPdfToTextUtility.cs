namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfToTextUtility
    {
        string RecognizeFile(string fileName);
        string[] RecognizeFiles(string[] fileNames);
    }
}