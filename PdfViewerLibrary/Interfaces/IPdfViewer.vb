Imports System.Windows.Forms

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfViewer interface
    ''' </summary>
    Public Interface IPdfViewer
        Inherits IPdfViewerControl

        ''' <summary>
        '''     Shows the dialog.
        ''' </summary>
        ''' <returns></returns>
        Function ShowDialog() As DialogResult

        ''' <summary>
        '''     Gets or sets the start position.
        ''' </summary>
        ''' <value>
        '''     The start position.
        ''' </value>
        Property StartPosition As FormStartPosition

        ''' <summary>
        '''     Gets or sets a value indicating whether [top most].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [top most]; otherwise, <c>false</c>.
        ''' </value>
        Property TopMost As Boolean
    End Interface
End Namespace