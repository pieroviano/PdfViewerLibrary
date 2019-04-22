Imports PdfViewerLibrary.Interfaces

Namespace PdfViewerLibrary.Utility
	Friend Module OutlineItemHelper
		Public Function GetInstance(ByVal item As Object) As IOutlineItem
			If X64Detector.Is64BitProcess Then
				Return New PdfViewerLibrary.Wrapping.x64.OutlineItem(TryCast(item, PDFLibNet64.OutlineItem))
			End If

			Return New Wrapping.x86.OutlineItem(TryCast(item, PDFLibNet32.OutlineItem))
		End Function
	End Module
End Namespace