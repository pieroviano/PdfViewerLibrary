Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Internals

Namespace PdfViewerLibrary.Utility
	Public Module PdfToTextUtility
		Public Function CreateInstance() As IPdfToTextUtility
			Return New PdfToTextUtilityInternal()
		End Function
	End Module
End Namespace