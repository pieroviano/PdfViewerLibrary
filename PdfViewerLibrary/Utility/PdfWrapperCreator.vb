Imports System
Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Wrapping.x86
Imports PDFLibNet64

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     PdfWrapperCreator class
    ''' </summary>
    Public Class PdfWrapperCreator
        ''' <summary>
        '''     Gets the PDF wrapper.
        ''' </summary>
        ''' <returns></returns>
        Public Function GetPdfWrapper() As IPdfWrapper
            If X64Detector.Is64BitProcess Then
                Dim pdfWrapper As IPdfWrapper
                If GetPdfWrapper64(pdfWrapper) Then
                    Return pdfWrapper
                End If
            Else
                Dim pdfWrapper As IPdfWrapper
                If GetPdfWrapper32(pdfWrapper) Then
                    Return pdfWrapper
                End If
            End If

            Return Nothing
        End Function

        ''' <summary>
        '''     Gets the PDF wrapper32.
        ''' </summary>
        ''' <param name="pdfWrapper">The PDF wrapper.</param>
        ''' <returns></returns>
        Private Shared Function GetPdfWrapper32(ByRef pdfWrapper As IPdfWrapper) As Boolean
            Dim type = AssemblyLoader.Assembly.GetType("PDFLibNet32.PDFWrapper")
            If type IsNot Nothing Then
                Dim constructorInfo = type.GetConstructor(New Type() {})
                If constructorInfo IsNot Nothing Then
                    Dim item = CType(constructorInfo.Invoke(New Object() {}), PDFLibNet32.PDFWrapper)
                    If True Then
                        pdfWrapper = New PdfWrapper(item)
                        Return True
                    End If
                End If
            End If

            pdfWrapper = Nothing
            Return False
        End Function

        ''' <summary>
        '''     Gets the PDF wrapper64.
        ''' </summary>
        ''' <param name="pdfWrapper">The PDF wrapper.</param>
        ''' <returns></returns>
        Private Shared Function GetPdfWrapper64(ByRef pdfWrapper As IPdfWrapper) As Boolean
            Dim type = AssemblyLoader.Assembly.GetType("PDFLibNet64.PDFWrapper")
            If type IsNot Nothing Then
                Dim constructorInfo = type.GetConstructor(New Type() {})
                If constructorInfo IsNot Nothing Then
                    Dim item = CType(constructorInfo.Invoke(New Object() {}), PDFWrapper)
                    If True Then
                        pdfWrapper = New Wrapping.x64.PdfWrapper(item)
                        Return True
                    End If
                End If
            End If

            pdfWrapper = Nothing
            Return False
        End Function
    End Class
End Namespace