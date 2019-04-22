Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
	Friend Module PdfParamHelper
		Public Function GetInstance() As IPdfParam
			If X64Detector.Is64BitProcess Then
				Return New PdfParam()
			End If

			Return New Wrapping.x86.PdfParam()
		End Function
	End Module
End Namespace