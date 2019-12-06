Namespace PdfViewerLibrary.Model.EventArgs
    ''' <summary>
    ''' </summary>
    ''' <seealso cref="System.EventArgs" />
    Public Class SearchArgs
        Inherits ReturnValueArgs(Of Integer)

        ''' <summary>
        '''     Initializes a new instance of the <see cref="SearchArgs" /> class.
        ''' </summary>
        ''' <param name="text">The text.</param>
        ''' <param name="frombegin">if set to <c>true</c> [frombegin].</param>
        ''' <param name="exact">if set to <c>true</c> [exact].</param>
        ''' <param name="wholedoc">if set to <c>true</c> [wholedoc].</param>
        ''' <param name="findnext">if set to <c>true</c> [findnext].</param>
        ''' <param name="up">if set to <c>true</c> [up].</param>
        ''' <param name="wholeword">if set to <c>true</c> [wholeword].</param>
        Friend Sub New(text As String, frombegin As Boolean, exact As Boolean, wholedoc As Boolean, findnext As Boolean,
                       up As Boolean, wholeword As Boolean)
            Me.Text = text
            Me.FromBegin = frombegin
            Me.Exact = exact
            Me.WholeDoc = wholedoc
            Me.FindNext = findnext
            Me.WholeWord = wholeword
            Me.Up = up
        End Sub

        ''' <summary>
        '''     Gets a value indicating whether this <see cref="SearchArgs" /> is exact.
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if exact; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property Exact As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [find next].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [find next]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property FindNext As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [from begin].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [from begin]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property FromBegin As Boolean

        ''' <summary>
        '''     Gets the text.
        ''' </summary>
        ''' <value>
        '''     The text.
        ''' </value>
        Public ReadOnly Property Text As String

        ''' <summary>
        '''     Gets a value indicating whether this <see cref="SearchArgs" /> is up.
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if up; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property Up As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [whole document].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [whole document]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property WholeDoc As Boolean

        ''' <summary>
        '''     Gets a value indicating whether [whole word].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [whole word]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property WholeWord As Boolean
    End Class
End Namespace