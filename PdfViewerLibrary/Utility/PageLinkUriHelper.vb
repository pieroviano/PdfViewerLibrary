Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
    Friend Module PageLinkUriHelper
        Public Function GetInstance(item As Object) As IPageLinkUri
            If X64Detector.Is64BitProcess Then
                Return PageLinkUriX64(item)
            End If

            Return PageLinkUriX86(item)
        End Function

        Private Function PageLinkUriX86(item As Object) As IPageLinkUri
            Return New Wrapping.x86.PageLinkUri(item)
        End Function

        Private Function PageLinkUriX64(item As Object) As IPageLinkUri
            Return New PageLinkUri(item)
        End Function
    End Module
End Namespace