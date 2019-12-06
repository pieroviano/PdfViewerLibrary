Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
    Friend Module OutlineItemHelper
        Public Function GetInstance(item As Object) As IOutlineItem
            If X64Detector.Is64BitProcess Then
                Return OutlineItemX64(item)
            End If

            Return OutlineItemX86(item)
        End Function

        Private Function OutlineItemX86(item As Object) As IOutlineItem
            Return New Wrapping.x86.OutlineItem((TryCast(item, Wrapping.x86.OutlineItem))?.Item)
        End Function

        Private Function OutlineItemX64(item As Object) As IOutlineItem
            Return New OutlineItem((TryCast(item, OutlineItem))?.Item)
        End Function
    End Module
End Namespace