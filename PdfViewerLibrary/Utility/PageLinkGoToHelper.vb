Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
	Friend Module PageLinkGoToHelper
		Public Function GetInstance(ByVal item As Object) As IPageLinkGoTo
			If X64Detector.Is64BitProcess Then
				Return New PageLinkGoTo(item)
			End If

			Return New Wrapping.x86.PageLinkGoTo(item)
		End Function
	End Module
End Namespace