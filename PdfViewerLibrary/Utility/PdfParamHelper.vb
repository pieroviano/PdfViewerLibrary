Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x64

Namespace PdfViewerLibrary.Utility
    Friend Module PdfParamHelper
        Public Function GetInstance() As IPdfParam
            If X64Detector.Is64BitProcess Then
                Return PdfParamX64()
            End If

            Return PdfParamX86()
        End Function

        Private Function PdfParamX86() As IPdfParam
            Return New Wrapping.x86.PdfParam()
        End Function

        Private Function PdfParamX64() As IPdfParam
            Return New PdfParam()
        End Function
    End Module
End Namespace