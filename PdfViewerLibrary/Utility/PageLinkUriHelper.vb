Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
	Friend Module PageLinkUriHelper
		Public Function GetInstance(ByVal item As Object) As IPageLinkUri
			If X64Detector.Is64BitProcess Then
				Return New PageLinkUri(item)
			End If

			Return New Wrapping.x86.PageLinkUri(item)
		End Function
	End Module
End Namespace