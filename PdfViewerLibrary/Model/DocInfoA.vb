Imports System.Runtime.InteropServices

Namespace PdfViewerLibrary.Model
    ''' <summary>
    '''     Structure and API declaration
    ''' </summary>
    <StructLayout(LayoutKind.Sequential, CharSet := CharSet.Ansi)>
    Public Class DocInfoA
        ''' <summary>
        '''     The data type
        ''' </summary>
        Public DataType As String

        ''' <summary>
        '''     The document name
        ''' </summary>
        Public DocName As String

        ''' <summary>
        '''     The output file
        ''' </summary>
        Public OutputFile As String
    End Class
End Namespace