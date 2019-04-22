Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
	Friend Module ExportHtmlParamsHelper
		Public Function GetInstance() As IExportHtmlParams
			If X64Detector.Is64BitProcess Then
				Return New ExportHtmlParams()
			End If

			Return New Wrapping.x86.ExportHtmlParams()
		End Function
	End Module
End Namespace