Namespace PdfViewerLibrary.Interfaces
	Public Interface IPdfToTextUtility
		Function RecognizeFile(ByVal fileName As String) As String
		Function RecognizeFiles(ByVal fileNames() As String) As String()
	End Interface
End Namespace