Imports System.Windows.Forms
Imports PdfViewerLibrary.Forms
Imports PdfViewerLibrary.Interfaces

Namespace PdfViewerLibrary.Utility
	''' <summary>
	'''     PdfViewerUtility class
	''' </summary>
	Public Module PdfViewerUtility
		''' <summary>
		'''     Creates the main form.
		''' </summary>
		''' <returns></returns>
		Public Function CreateMainForm() As IPdfViewer
            Dim pdfViewer_Renamed = New PdfViewer()
            pdfViewer_Renamed.Width = 1280
			pdfViewer_Renamed.Height = 720
			pdfViewer_Renamed.StartPosition = FormStartPosition.CenterScreen
			Return pdfViewer_Renamed
		End Function
	End Module
End Namespace