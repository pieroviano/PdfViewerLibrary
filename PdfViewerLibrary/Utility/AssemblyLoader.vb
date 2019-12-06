Imports System.Reflection

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     AssemblyLoader class
    ''' </summary>
    Public Module AssemblyLoader
        ''' <summary>
        '''     Initializes the <see cref="AssemblyLoader" /> class.
        ''' </summary>
        Sub New()
            If Is64BitProcess Then
                Assembly = Assembly.LoadFrom("PDFLibNet64.dll")
            Else
                Assembly = Assembly.LoadFrom("PDFLibNet32.dll")
            End If
        End Sub

        ''' <summary>
        '''     Gets the assembly.
        ''' </summary>
        ''' <value>
        '''     The assembly.
        ''' </value>
        Public ReadOnly Property Assembly As Assembly
    End Module
End Namespace