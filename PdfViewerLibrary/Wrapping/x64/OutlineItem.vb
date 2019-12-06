Imports System
Imports System.Collections.Generic

Namespace PdfViewerLibrary.Wrapping.x64
    ''' <summary>
    '''     OutlineItem class
    ''' </summary>
    ''' <seealso cref="PdfViewerLibrary.Interfaces.IOutlineItem" />
    Public Class OutlineItem
        Implements IOutlineItem

        Private ReadOnly _item As PDFLibNet64.OutlineItem

        ''' <summary>
        '''     Initializes a new instance of the <see cref="OutlineItem" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(item As PDFLibNet64.OutlineItem)
            _item = item
        End Sub

        ''' <summary>
        '''     Does the action.
        ''' </summary>
        ''' <returns></returns>
        Public Function DoAction() As Integer Implements IOutlineItem.DoAction
            Try
                Return Item.DoAction()
            Catch e As Exception
                LoggerFactory.Instance.GetLogger().Fatal(e.ToString())
                Return - 1
            End Try
        End Function

        ''' <summary>
        '''     Gets the kind.
        ''' </summary>
        ''' <returns></returns>
        Public Function GetKind() As LinkActionKind Implements IOutlineItem.GetKind
            Return CType(CInt(Item.GetKind()), LinkActionKind)
        End Function

        ''' <summary>
        '''     Gets the title.
        ''' </summary>
        ''' <value>
        '''     The title.
        ''' </value>
        Public ReadOnly Property Title As String Implements IOutlineItem.Title
            Get
                Try
                    Return Item?.Title
                Catch e As Exception
                    LoggerFactory.Instance.GetLogger().Error(e.Message)
                    Return ""
                End Try
            End Get
        End Property

        ''' <summary>
        '''     Gets the children.
        ''' </summary>
        ''' <value>
        '''     The children.
        ''' </value>
        Public ReadOnly Property Children As IList(Of IOutlineItem) Implements IOutlineItem.Children
            Get
                Dim outlineItems = New List(Of IOutlineItem)()
                Dim itemChildrens = Item.Childrens
                For Each itemChildren In itemChildrens
                    outlineItems.Add(New OutlineItem(itemChildren))
                Next itemChildren

                Return outlineItems
            End Get
        End Property

        ''' <summary>
        '''     Gets the kids count.
        ''' </summary>
        ''' <value>
        '''     The kids count.
        ''' </value>
        Public ReadOnly Property KidsCount As Integer Implements IOutlineItem.KidsCount
            Get
                Return Item.KidsCount
            End Get
        End Property

        ''' <summary>
        '''     Gets the destination.
        ''' </summary>
        ''' <value>
        '''     The destination.
        ''' </value>
        Public ReadOnly Property Destination As ILinkDest Implements IOutlineItem.Destination
            Get
                Return New LinkDest(Item.Destination)
            End Get
        End Property

        Public ReadOnly Property Item As PDFLibNet64.OutlineItem
            Get
                Return _item
            End Get
        End Property
    End Class
End Namespace