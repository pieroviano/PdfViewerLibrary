namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfToTextUtility
    {
        string RecognizeFile(string fileName);
        string[] RecognizeFiles(string[] fileNames);
        string RecognizeFile(string fileName, int timeOut);
        string[] RecognizeFiles(string[] fileNames, int timeOut);
    }
}