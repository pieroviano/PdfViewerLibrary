

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     LinkDest class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.ILinkDest" />
    Public Class LinkDest
        Implements ILinkDest

        Private ReadOnly _item As PDFLibNet64.LinkDest

        ''' <summary>
        '''     Initializes a new instance of the <see cref="LinkDest" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet64.LinkDest)
            _item = item
        End Sub

        ''' <summary>
        '''     Gets the page.
        ''' </summary>
        ''' <value>
        '''     The page.
        ''' </value>
        Public ReadOnly Property Page As Integer Implements ILinkDest.Page
            Get
                Return _item.Page
            End Get
        End Property

        ''' <summary>
        '''     Gets a value indicating whether [change zoom].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change zoom]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property ChangeZoom As Boolean Implements ILinkDest.ChangeZoom
            Get
                Return _item.ChangeZoom
            End Get
        End Property

        ''' <summary>
        '''     Gets a value indicating whether [change top].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change top]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property ChangeTop As Boolean Implements ILinkDest.ChangeTop
            Get
                Return _item.ChangeTop
            End Get
        End Property

        ''' <summary>
        '''     Gets a value indicating whether [change left].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [change left]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property ChangeLeft As Boolean Implements ILinkDest.ChangeLeft
            Get
                Return _item.ChangeLeft
            End Get
        End Property

        ''' <summary>
        '''     Gets the zoom.
        ''' </summary>
        ''' <value>
        '''     The zoom.
        ''' </value>
        Public ReadOnly Property Zoom As Double Implements ILinkDest.Zoom
            Get
                Return _item.Zoom
            End Get
        End Property

        ''' <summary>
        '''     Gets the bottom.
        ''' </summary>
        ''' <value>
        '''     The bottom.
        ''' </value>
        Public ReadOnly Property Bottom As Double Implements ILinkDest.Bottom
            Get
                Return _item.Bottom
            End Get
        End Property

        ''' <summary>
        '''     Gets the top.
        ''' </summary>
        ''' <value>
        '''     The top.
        ''' </value>
        Public ReadOnly Property Top As Double Implements ILinkDest.Top
            Get
                Return _item.Top
            End Get
        End Property

        ''' <summary>
        '''     Gets the right.
        ''' </summary>
        ''' <value>
        '''     The right.
        ''' </value>
        Public ReadOnly Property Right As Double Implements ILinkDest.Right
            Get
                Return _item.Right
            End Get
        End Property

        ''' <summary>
        '''     Gets the left.
        ''' </summary>
        ''' <value>
        '''     The left.
        ''' </value>
        Public ReadOnly Property Left As Double Implements ILinkDest.Left
            Get
                Return _item.Left
            End Get
        End Property
    End Class
End Namespace