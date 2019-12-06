Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO

Namespace PdfViewerLibrary.Interfaces
    ''' <summary>
    '''     IPdfWrapper interface
    ''' </summary>
    Public Interface IPdfWrapper
        Inherits IDisposable

        ''' <summary>
        '''     Sets the owner password.
        ''' </summary>
        ''' <value>
        '''     The owner password.
        ''' </value>
        WriteOnly Property OwnerPassword As String

        ''' <summary>
        '''     Sets the user password.
        ''' </summary>
        ''' <value>
        '''     The user password.
        ''' </value>
        WriteOnly Property UserPassword As String

        ''' <summary>
        '''     Gets the search results.
        ''' </summary>
        ''' <value>
        '''     The search results.
        ''' </value>
        ReadOnly Property SearchResults As List(Of IPdfSearchResult)

        ''' <summary>
        '''     Gets the outline.
        ''' </summary>
        ''' <value>
        '''     The outline.
        ''' </value>
        ReadOnly Property Outline As List(Of IOutlineItem)

        ''' <summary>
        '''     Gets or sets the client bounds.
        ''' </summary>
        ''' <value>
        '''     The client bounds.
        ''' </value>
        Property ClientBounds As Rectangle

        ''' <summary>
        '''     Gets or sets the current page.
        ''' </summary>
        ''' <value>
        '''     The current page.
        ''' </value>
        Property CurrentPage As Integer

        ''' <summary>
        '''     Gets the page count.
        ''' </summary>
        ''' <value>
        '''     The page count.
        ''' </value>
        ReadOnly Property PageCount As Integer

        ''' <summary>
        '''     Gets or sets the current y.
        ''' </summary>
        ''' <value>
        '''     The current y.
        ''' </value>
        Property CurrentY As Integer

        ''' <summary>
        '''     Gets or sets the current x.
        ''' </summary>
        ''' <value>
        '''     The current x.
        ''' </value>
        Property CurrentX As Integer

        ''' <summary>
        '''     Gets the height of the page.
        ''' </summary>
        ''' <value>
        '''     The height of the page.
        ''' </value>
        ReadOnly Property PageHeight As Integer

        ''' <summary>
        '''     Gets the width of the page.
        ''' </summary>
        ''' <value>
        '''     The width of the page.
        ''' </value>
        ReadOnly Property PageWidth As Integer

        ''' <summary>
        '''     Gets or sets the zoom.
        ''' </summary>
        ''' <value>
        '''     The zoom.
        ''' </value>
        Property Zoom As Double

        ''' <summary>
        '''     Gets the last modified date.
        ''' </summary>
        ''' <value>
        '''     The last modified date.
        ''' </value>
        ReadOnly Property LastModifiedDate As Date

        ''' <summary>
        '''     Gets the creation date.
        ''' </summary>
        ''' <value>
        '''     The creation date.
        ''' </value>
        ReadOnly Property CreationDate As Date

        ''' <summary>
        '''     Gets the producer.
        ''' </summary>
        ''' <value>
        '''     The producer.
        ''' </value>
        ReadOnly Property Producer As String

        ''' <summary>
        '''     Gets the creator.
        ''' </summary>
        ''' <value>
        '''     The creator.
        ''' </value>
        ReadOnly Property Creator As String

        ''' <summary>
        '''     Gets the keywords.
        ''' </summary>
        ''' <value>
        '''     The keywords.
        ''' </value>
        ReadOnly Property Keywords As String

        ''' <summary>
        '''     Gets the subject.
        ''' </summary>
        ''' <value>
        '''     The subject.
        ''' </value>
        ReadOnly Property Subject As String

        ''' <summary>
        '''     Gets the title.
        ''' </summary>
        ''' <value>
        '''     The title.
        ''' </value>
        ReadOnly Property Title As String

        ''' <summary>
        '''     Gets the author.
        ''' </summary>
        ''' <value>
        '''     The author.
        ''' </value>
        ReadOnly Property Author As String

        ''' <summary>
        '''     Gets or sets the render dpi.
        ''' </summary>
        ''' <value>
        '''     The render dpi.
        ''' </value>
        Property RenderDpi As Double

        ''' <summary>
        '''     Gets or sets a value indicating whether [search case sensitive].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [search case sensitive]; otherwise, <c>false</c>.
        ''' </value>
        Property SearchCaseSensitive As Boolean

        ''' <summary>
        '''     Gets or sets the slice box.
        ''' </summary>
        ''' <value>
        '''     The slice box.
        ''' </value>
        Property SliceBox As Rectangle

        ''' <summary>
        '''     Gets a value indicating whether this instance is busy.
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if this instance is busy; otherwise, <c>false</c>.
        ''' </value>
        ReadOnly Property IsBusy As Boolean

        ''' <summary>
        '''     Gets a value indicating whether this instance is JPG busy.
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if this instance is JPG busy; otherwise, <c>false</c>.
        ''' </value>
        ReadOnly Property IsJpgBusy As Boolean

        ''' <summary>
        '''     Gets the pages.
        ''' </summary>
        ''' <value>
        '''     The pages.
        ''' </value>
        ReadOnly Property Pages As Dictionary(Of Integer, IPdfPage)

        ''' <summary>
        '''     Cancels the JPG export.
        ''' </summary>
        Sub CancelJpgExport()

        ''' <summary>
        '''     Releases unmanaged and - optionally - managed resources.
        ''' </summary>
        Sub Dispose()

        ''' <summary>
        '''     Draws the page HDC.
        ''' </summary>
        ''' <param name="hdc">The HDC.</param>
        ''' <returns></returns>
        Function DrawPageHdc(hdc As IntPtr) As Boolean

        ''' <summary>
        '''     Exports the HTML.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="firstPage">The first page.</param>
        ''' <param name="lastPage">The last page.</param>
        ''' <param name="params">The parameters.</param>
        ''' <returns></returns>
        Function ExportHtml(fileName As String, firstPage As Integer, lastPage As Integer, params As IExportHtmlParams) _
            As Integer

        ''' <summary>
        '''     Exports the JPG.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="fromPage">From page.</param>
        ''' <param name="toPage">To page.</param>
        ''' <param name="renderDpi">The render dpi.</param>
        ''' <param name="quality">The quality.</param>
        ''' <param name="waitProc">The wait proc.</param>
        ''' <returns></returns>
        Function ExportJpg(fileName As String, fromPage As Integer, toPage As Integer, renderDpi As Double,
                           quality As Integer, waitProc As Integer) As Integer

        ''' <summary>
        '''     Exports the JPG.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="fromPage">From page.</param>
        ''' <param name="toPage">To page.</param>
        ''' <param name="renderDpi">The render dpi.</param>
        ''' <param name="quality">The quality.</param>
        ''' <returns></returns>
        Function ExportJpg(fileName As String, fromPage As Integer, toPage As Integer, renderDpi As Double,
                           quality As Integer) As Integer

        ''' <summary>
        '''     Exports the JPG.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="quality">The quality.</param>
        ''' <returns></returns>
        Function ExportJpg(fileName As String, quality As Integer) As Integer

        ''' <summary>
        '''     Occurs when [export JPG finished].
        ''' </summary>
        Event ExportJpgFinished As EventHandler

        ''' <summary>
        '''     Occurs when [export JPG progress].
        ''' </summary>
        Event ExportJpgProgress As EventHandler(Of ExportJpgProgressArgs)

        ''' <summary>
        '''     Exports the text.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="firstPage">The first page.</param>
        ''' <param name="lastPage">The last page.</param>
        ''' <param name="physLayout">if set to <c>true</c> [physical layout].</param>
        ''' <param name="rawOrder">if set to <c>true</c> [raw order].</param>
        ''' <returns></returns>
        Function ExportText(fileName As String, firstPage As Integer, lastPage As Integer, physLayout As Boolean,
                            rawOrder As Boolean) As Integer

        ''' <summary>
        '''     Finds the destination.
        ''' </summary>
        ''' <param name="destName">Name of the dest.</param>
        ''' <returns></returns>
        Function FindDestination(destName As String) As ILinkDest

        ''' <summary>
        '''     Finds the first.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <param name="searchOrder">The search order.</param>
        ''' <param name="backward">if set to <c>true</c> [backward].</param>
        ''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        ''' <returns></returns>
        Function FindFirst(sText As String, searchOrder As PdfSearchOrder, backward As Boolean, bWholeWord As Boolean) _
            As Integer

        ''' <summary>
        '''     Finds the next.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <returns></returns>
        Function FindNext(sText As String) As Integer

        ''' <summary>
        '''     Finds the previous.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <returns></returns>
        Function FindPrevious(sText As String) As Integer

        ''' <summary>
        '''     Finds the text.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <param name="iPage">The i page.</param>
        ''' <param name="searchOrder">The search order.</param>
        ''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        ''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
        ''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        ''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        ''' <returns></returns>
        Function FindText(sText As String, iPage As Integer, searchOrder As PdfSearchOrder, bCaseSensitive As Boolean,
                          bBackward As Boolean, bMarkAll As Boolean, bWholeDoc As Boolean) As Integer

        ''' <summary>
        '''     Finds the text.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <param name="iPage">The i page.</param>
        ''' <param name="searchOrder">The search order.</param>
        ''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        ''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
        ''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        ''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        ''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        ''' <returns></returns>
        Function FindText(sText As String, iPage As Integer, searchOrder As PdfSearchOrder, bCaseSensitive As Boolean,
                          bBackward As Boolean, bMarkAll As Boolean, bWholeDoc As Boolean, bWholeWord As Boolean) _
            As Integer

        ''' <summary>
        '''     Finds the text.
        ''' </summary>
        ''' <param name="sText">The s text.</param>
        ''' <param name="iPage">The i page.</param>
        ''' <param name="searchOrder">The search order.</param>
        ''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        ''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
        ''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        ''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        ''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        ''' <param name="stopOnFirstPageResults">if set to <c>true</c> [stop on first page results].</param>
        ''' <returns></returns>
        Function FindText(sText As String, iPage As Integer, searchOrder As PdfSearchOrder, bCaseSensitive As Boolean,
                          bBackward As Boolean, bMarkAll As Boolean, bWholeDoc As Boolean, bWholeWord As Boolean,
                          stopOnFirstPageResults As Boolean) As Integer

        ''' <summary>
        '''     Fits to height.
        ''' </summary>
        ''' <param name="handler">The handler.</param>
        Sub FitToHeight(handler As IntPtr)

        ''' <summary>
        '''     Fits to width.
        ''' </summary>
        ''' <param name="handler">The handler.</param>
        Sub FitToWidth(handler As IntPtr)

        ''' <summary>
        '''     Gets the links.
        ''' </summary>
        ''' <param name="iPage">The i page.</param>
        ''' <returns></returns>
        Function GetLinks(iPage As Integer) As List(Of IPageLink)

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        ''' <param name="stream">The stream.</param>
        ''' <returns></returns>
        Function LoadPdf(stream As Stream) As Boolean

        ''' <summary>
        '''     Loads the PDF.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <returns></returns>
        Function LoadPdf(fileName As String) As Boolean

        ''' <summary>
        '''     Next page.
        ''' </summary>
        Sub NextPage()

        ''' <summary>
        '''     Occurs when [PDF load begin].
        ''' </summary>
        Event PdfLoadBegin As EventHandler

        ''' <summary>
        '''     Occurs when [PDF load competed].
        ''' </summary>
        Event PdfLoadCompeted As EventHandler

        ''' <summary>
        '''     Perfoms the link action.
        ''' </summary>
        ''' <param name="linkPtr">The link PTR.</param>
        ''' <returns></returns>
        Function PerfomLinkAction(linkPtr As IntPtr) As Integer

        ''' <summary>
        '''     Points the dev to user.
        ''' </summary>
        ''' <param name="point">The point.</param>
        ''' <returns></returns>
        Function PointDevToUser(point As PointF) As PointF

        ''' <summary>
        '''     Points the user to dev.
        ''' </summary>
        ''' <param name="point">The point.</param>
        ''' <returns></returns>
        Function PointUserToDev(point As PointF) As PointF

        ''' <summary>
        '''     Previous page.
        ''' </summary>
        Sub PreviousPage()

        ''' <summary>
        '''     Prints to file.
        ''' </summary>
        ''' <param name="fileName">Name of the file.</param>
        ''' <param name="fromPage">From page.</param>
        ''' <param name="toPage">To page.</param>
        ''' <returns></returns>
        Function PrintToFile(fileName As String, fromPage As Integer, toPage As Integer) As Integer

        ''' <summary>
        '''     Occurs when [render finished].
        ''' </summary>
        Event RenderFinished As EventHandler

        ''' <summary>
        '''     Occurs when [render notify finished].
        ''' </summary>
        Event RenderNotifyFinished As EventHandler(Of RenderNotifyFinishedArgs)

        ''' <summary>
        '''     Renders the page.
        ''' </summary>
        ''' <param name="handler">The handler.</param>
        ''' <param name="bForce">if set to <c>true</c> [b force].</param>
        ''' <param name="bEnableThread">if set to <c>true</c> [b enable thread].</param>
        ''' <returns></returns>
        Function RenderPage(handler As IntPtr, bForce As Boolean, bEnableThread As Boolean) As Boolean

        ''' <summary>
        '''     Renders the page.
        ''' </summary>
        ''' <param name="handler">The handler.</param>
        ''' <param name="bForce">if set to <c>true</c> [b force].</param>
        ''' <returns></returns>
        Function RenderPage(handler As IntPtr, bForce As Boolean) As Boolean

        ''' <summary>
        '''     Renders the page.
        ''' </summary>
        ''' <param name="handler">The handler.</param>
        ''' <returns></returns>
        Function RenderPage(handler As IntPtr) As Boolean

        ''' <summary>
        '''     Renders the page thread.
        ''' </summary>
        ''' <param name="hwndHandle">The HWND handle.</param>
        ''' <param name="bForce">if set to <c>true</c> [b force].</param>
        ''' <returns></returns>
        Function RenderPageThread(hwndHandle As IntPtr, bForce As Boolean) As Boolean

        ''' <summary>
        '''     Zooms the in.
        ''' </summary>
        Sub ZoomIn()

        ''' <summary>
        '''     Zooms the out.
        ''' </summary>
        Sub ZoomOut()
    End Interface
End Namespace