Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
	Friend Module ExportHtmlParamsHelper
		Public Function GetInstance() As IExportHtmlParams
			If X64Detector.Is64BitProcess Then
				Return ExportHtmlParamsX64()
			End If

			Return ExportHtmlParamsX86()
		End Function

		Private Function ExportHtmlParamsX86() As Wrapping.x86.ExportHtmlParams
			Return New Wrapping.x86.ExportHtmlParams()
		End Function

		Private Function ExportHtmlParamsX64() As ExportHtmlParams
			Return New ExportHtmlParams()
		End Function
	End Module
End Namespace