Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
    Friend Module PageLinkGoToHelper
        Public Function GetInstance(item As Object) As IPageLinkGoTo
            If X64Detector.Is64BitProcess Then
                Return PageLinkGoToX64(item)
            End If

            Return PageLinkGoToX86(item)
        End Function

        Private Function PageLinkGoToX86(item As Object) As IPageLinkGoTo
            Return New Wrapping.x86.PageLinkGoTo(item)
        End Function

        Private Function PageLinkGoToX64(item As Object) As IPageLinkGoTo
            Return New PageLinkGoTo(item)
        End Function
    End Module
End Namespace