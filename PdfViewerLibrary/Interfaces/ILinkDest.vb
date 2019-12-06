Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     ILinkDest interface
    ''' </summary>
    Public Interface ILinkDest
        ''' <summary>
        '''     Gets the page.
        ''' </summary>
        ''' <value>
        '''     The page.
        ''' </value>
        ReadOnly Property Page As Integer

        ''' <summary>
        '''     Gets a value indicating whether [change zoom].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change zoom]; otherwise, <c>false</c>.
        ''' </value>
        ReadOnly Property ChangeZoom As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [change top].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change top]; otherwise, <c>false</c>.
        ''' </value>
        ReadOnly Property ChangeTop As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [change left].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change left]; otherwise, <c>false</c>.
        ''' </value>
        ReadOnly Property ChangeLeft As Boolean

        ''' <summary>
        '''     Gets the zoom.
        ''' </summary>
        ''' <value>
        '''     The zoom.
        ''' </value>
        ReadOnly Property Zoom As Double

        ''' <summary>
        '''     Gets the bottom.
        ''' </summary>
        ''' <value>
        '''     The bottom.
        ''' </value>
        ReadOnly Property Bottom As Double

        ''' <summary>
        '''     Gets the top.
        ''' </summary>
        ''' <value>
        '''     The top.
        ''' </value>
        ReadOnly Property Top As Double

        ''' <summary>
        '''     Gets the right.
        ''' </summary>
        ''' <value>
        '''     The right.
        ''' </value>
        ReadOnly Property Right As Double

        ''' <summary>
        '''     Gets the left.
        ''' </summary>
        ''' <value>
        '''     The left.
        ''' </value>
        ReadOnly Property Left As Double
    End Interface
End Namespace