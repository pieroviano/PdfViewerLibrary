Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Model.Enums
Imports PdfViewerLibrary.Model.EventArgs

Namespace PdfViewerLibrary.Wrapping.x86
	''' <summary>
	'''     PdfWrapper class
	''' </summary>
	''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfWrapper" />
	Public Class PdfWrapper
		Implements IPdfWrapper

        Private ReadOnly _item As PDFLibNet32.PDFWrapper

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfWrapper" /> class.
        ''' </summary>
        ''' <param name="item">The item.</param>
        Public Sub New(ByVal item As PDFLibNet32.PDFWrapper)
            _item = item
            AddHandler _item.ExportJpgFinished, AddressOf PdfWrapper_ExportJpgFinished
            AddHandler _item.ExportJpgProgress, AddressOf PdfWrapper_ExportJpgProgress
            AddHandler _item.RenderNotifyFinished, AddressOf PdfWrapper_RenderNotifyFinished
            AddHandler _item.RenderFinished, AddressOf PdfWrapper_RenderFinished
            AddHandler _item.PdfLoadBegin, AddressOf PdfWrapper_PDFLoadBegin
            AddHandler _item.PdfLoadCompeted, AddressOf PdfWrapper_PDFLoadCompeted
        End Sub

        ''' <summary>
        '''     Releases unmanaged and - optionally - managed resources.
        ''' </summary>
        Public Sub Dispose() Implements IPdfWrapper.Dispose
			_item.Dispose()
		End Sub

		''' <summary>
		'''     Occurs when [export JPG finished].
		''' </summary>
		Public Event ExportJpgFinished As EventHandler Implements IPdfWrapper.ExportJpgFinished

		''' <summary>
		'''     Occurs when [export JPG progress].
		''' </summary>
		Public Event ExportJpgProgress As EventHandler(Of ExportJpgProgressArgs) Implements IPdfWrapper.ExportJpgProgress

		''' <summary>
		'''     Occurs when [render notify finished].
		''' </summary>
		Public Event RenderNotifyFinished As EventHandler(Of RenderNotifyFinishedArgs) Implements IPdfWrapper.RenderNotifyFinished

		''' <summary>
		'''     Occurs when [render finished].
		''' </summary>
		Public Event RenderFinished As EventHandler Implements IPdfWrapper.RenderFinished

		''' <summary>
		'''     Occurs when [PDF load begin].
		''' </summary>
		Public Event PdfLoadBegin As EventHandler Implements IPdfWrapper.PdfLoadBegin

		''' <summary>
		'''     Occurs when [PDF load competed].
		''' </summary>
		Public Event PdfLoadCompeted As EventHandler Implements IPdfWrapper.PdfLoadCompeted

		''' <summary>
		'''     Sets the owner password.
		''' </summary>
		''' <value>
		'''     The owner password.
		''' </value>
		Public WriteOnly Property OwnerPassword() As String Implements IPdfWrapper.OwnerPassword
			Set(ByVal value As String)
				_item.OwnerPassword = value
			End Set
		End Property

		''' <summary>
		'''     Sets the user password.
		''' </summary>
		''' <value>
		'''     The user password.
		''' </value>
		Public WriteOnly Property UserPassword() As String Implements IPdfWrapper.UserPassword
			Set(ByVal value As String)
				_item.UserPassword = value
			End Set
		End Property

		''' <summary>
		'''     Gets the search results.
		''' </summary>
		''' <value>
		'''     The search results.
		''' </value>
		Public ReadOnly Property SearchResults() As List(Of IPdfSearchResult) Implements IPdfWrapper.SearchResults
			Get
                Dim searchResults_Renamed = New List(Of IPdfSearchResult)()
                Dim pdfSearchResults = _item.SearchResults
				For Each pdfSearchResult In pdfSearchResults
					searchResults_Renamed.Add(New PdfSearchResult(pdfSearchResult))
				Next pdfSearchResult

				Return searchResults_Renamed
			End Get
		End Property

		''' <summary>
		'''     Gets the outline.
		''' </summary>
		''' <value>
		'''     The outline.
		''' </value>
		Public ReadOnly Property Outline() As List(Of IOutlineItem) Implements IPdfWrapper.Outline
			Get
				Dim outlineItems = _item.Outline
				Dim items = New List(Of IOutlineItem)()
				For Each outlineItem In outlineItems
					items.Add(New OutlineItem(outlineItem))
				Next outlineItem

				Return items
			End Get
		End Property

		''' <summary>
		'''     Gets or sets the client bounds.
		''' </summary>
		''' <value>
		'''     The client bounds.
		''' </value>
		Public Property ClientBounds() As Rectangle Implements IPdfWrapper.ClientBounds
			Get
				Return _item.ClientBounds
			End Get
			Set(ByVal value As Rectangle)
				_item.ClientBounds = value
			End Set
		End Property

		''' <summary>
		'''     Gets or sets the current page.
		''' </summary>
		''' <value>
		'''     The current page.
		''' </value>
		Public Property CurrentPage() As Integer Implements IPdfWrapper.CurrentPage
			Get
				Return _item.CurrentPage
			End Get
			Set(ByVal value As Integer)
				_item.CurrentPage = value
			End Set
		End Property

		''' <summary>
		'''     Gets the page count.
		''' </summary>
		''' <value>
		'''     The page count.
		''' </value>
		Public ReadOnly Property PageCount() As Integer Implements IPdfWrapper.PageCount
			Get
				Return _item.PageCount
			End Get
		End Property

		''' <summary>
		'''     Gets or sets the current y.
		''' </summary>
		''' <value>
		'''     The current y.
		''' </value>
		Public Property CurrentY() As Integer Implements IPdfWrapper.CurrentY
			Get
				Return _item.CurrentY
			End Get
			Set(ByVal value As Integer)
				_item.CurrentY = value
			End Set
		End Property

		''' <summary>
		'''     Gets or sets the current x.
		''' </summary>
		''' <value>
		'''     The current x.
		''' </value>
		Public Property CurrentX() As Integer Implements IPdfWrapper.CurrentX
			Get
				Return _item.CurrentX
			End Get
			Set(ByVal value As Integer)
				_item.CurrentX = value
			End Set
		End Property

		''' <summary>
		'''     Gets the height of the page.
		''' </summary>
		''' <value>
		'''     The height of the page.
		''' </value>
		Public ReadOnly Property PageHeight() As Integer Implements IPdfWrapper.PageHeight
			Get
				Return _item.PageHeight
			End Get
		End Property

		''' <summary>
		'''     Gets the width of the page.
		''' </summary>
		''' <value>
		'''     The width of the page.
		''' </value>
		Public ReadOnly Property PageWidth() As Integer Implements IPdfWrapper.PageWidth
			Get
				Return _item.PageWidth
			End Get
		End Property

		''' <summary>
		'''     Gets or sets the zoom.
		''' </summary>
		''' <value>
		'''     The zoom.
		''' </value>
		Public Property Zoom() As Double Implements IPdfWrapper.Zoom
			Get
				Return _item.Zoom
			End Get
			Set(ByVal value As Double)
				_item.Zoom = value
			End Set
		End Property

		''' <summary>
		'''     Gets the last modified date.
		''' </summary>
		''' <value>
		'''     The last modified date.
		''' </value>
		Public ReadOnly Property LastModifiedDate() As Date Implements IPdfWrapper.LastModifiedDate
			Get
				Return _item.LastModifiedDate
			End Get
		End Property

		''' <summary>
		'''     Gets the creation date.
		''' </summary>
		''' <value>
		'''     The creation date.
		''' </value>
		Public ReadOnly Property CreationDate() As Date Implements IPdfWrapper.CreationDate
			Get
				Return _item.CreationDate
			End Get
		End Property

		''' <summary>
		'''     Gets the producer.
		''' </summary>
		''' <value>
		'''     The producer.
		''' </value>
		Public ReadOnly Property Producer() As String Implements IPdfWrapper.Producer
			Get
				Return _item.Producer
			End Get
		End Property

		''' <summary>
		'''     Gets the creator.
		''' </summary>
		''' <value>
		'''     The creator.
		''' </value>
		Public ReadOnly Property Creator() As String Implements IPdfWrapper.Creator
			Get
				Return _item.Creator
			End Get
		End Property

		''' <summary>
		'''     Gets the keywords.
		''' </summary>
		''' <value>
		'''     The keywords.
		''' </value>
		Public ReadOnly Property Keywords() As String Implements IPdfWrapper.Keywords
			Get
				Return _item.Keywords
			End Get
		End Property

		''' <summary>
		'''     Gets the subject.
		''' </summary>
		''' <value>
		'''     The subject.
		''' </value>
		Public ReadOnly Property Subject() As String Implements IPdfWrapper.Subject
			Get
				Return _item.Subject
			End Get
		End Property

		''' <summary>
		'''     Gets the title.
		''' </summary>
		''' <value>
		'''     The title.
		''' </value>
		Public ReadOnly Property Title() As String Implements IPdfWrapper.Title
			Get
				Return _item.Title
			End Get
		End Property

		''' <summary>
		'''     Gets the author.
		''' </summary>
		''' <value>
		'''     The author.
		''' </value>
		Public ReadOnly Property Author() As String Implements IPdfWrapper.Author
			Get
				Return _item.Author
			End Get
		End Property

		''' <summary>
		'''     Gets or sets the render dpi.
		''' </summary>
		''' <value>
		'''     The render dpi.
		''' </value>
		Public Property RenderDpi() As Double Implements IPdfWrapper.RenderDpi
			Get
				Return _item.RenderDPI
			End Get
			Set(ByVal value As Double)
				_item.RenderDPI = value
			End Set
		End Property

		''' <summary>
		'''     Gets or sets a value indicating whether [search case sensitive].
		''' </summary>
		''' <value>
		'''     <c>true</c> if [search case sensitive]; otherwise, <c>false</c>.
		''' </value>
		Public Property SearchCaseSensitive() As Boolean Implements IPdfWrapper.SearchCaseSensitive
			Get
				Return _item.SearchCaseSensitive
			End Get
			Set(ByVal value As Boolean)
				_item.SearchCaseSensitive = value
			End Set
		End Property

		''' <summary>
		'''     Gets or sets the slice box.
		''' </summary>
		''' <value>
		'''     The slice box.
		''' </value>
		Public Property SliceBox() As Rectangle Implements IPdfWrapper.SliceBox
			Get
				Return _item.SliceBox
			End Get
			Set(ByVal value As Rectangle)
				_item.SliceBox = value
			End Set
		End Property

		''' <summary>
		'''     Gets a value indicating whether this instance is busy.
		''' </summary>
		''' <value>
		'''     <c>true</c> if this instance is busy; otherwise, <c>false</c>.
		''' </value>
		Public ReadOnly Property IsBusy() As Boolean Implements IPdfWrapper.IsBusy
			Get
				Return _item.IsBusy
			End Get
		End Property

		''' <summary>
		'''     Gets a value indicating whether this instance is JPG busy.
		''' </summary>
		''' <value>
		'''     <c>true</c> if this instance is JPG busy; otherwise, <c>false</c>.
		''' </value>
		Public ReadOnly Property IsJpgBusy() As Boolean Implements IPdfWrapper.IsJpgBusy
			Get
				Return _item.IsJpgBusy
			End Get
		End Property

		''' <summary>
		'''     Gets the pages.
		''' </summary>
		''' <value>
		'''     The pages.
		''' </value>
		Public ReadOnly Property Pages() As Dictionary(Of Integer, IPdfPage) Implements IPdfWrapper.Pages
			Get
				Dim pdfPages = _item.Pages
				Dim dictionary = New Dictionary(Of Integer, IPdfPage)()
				For Each pdfPage In pdfPages
					dictionary.Add(pdfPage.Key, New PdfPage(pdfPage.Value))
				Next pdfPage

				Return dictionary
			End Get
		End Property

		''' <summary>
		'''     Exports the JPG.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="fromPage">From page.</param>
		''' <param name="toPage">To page.</param>
		''' <param name="renderDPI">The render dpi.</param>
		''' <param name="quality">The quality.</param>
		''' <param name="waitProc">The wait proc.</param>
		''' <returns></returns>
		Public Function ExportJpg(ByVal fileName As String, ByVal fromPage As Integer, ByVal toPage As Integer, ByVal renderDPI As Double, ByVal quality As Integer, ByVal waitProc As Integer) As Integer Implements IPdfWrapper.ExportJpg
			Return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality, waitProc)
		End Function

		''' <summary>
		'''     Exports the JPG.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="fromPage">From page.</param>
		''' <param name="toPage">To page.</param>
		''' <param name="renderDPI">The render dpi.</param>
		''' <param name="quality">The quality.</param>
		''' <returns></returns>
		Public Function ExportJpg(ByVal fileName As String, ByVal fromPage As Integer, ByVal toPage As Integer, ByVal renderDPI As Double, ByVal quality As Integer) As Integer Implements IPdfWrapper.ExportJpg
			Return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality)
		End Function

		''' <summary>
		'''     Exports the JPG.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="quality">The quality.</param>
		''' <returns></returns>
		Public Function ExportJpg(ByVal fileName As String, ByVal quality As Integer) As Integer Implements IPdfWrapper.ExportJpg
			Return _item.ExportJpg(fileName, quality)
		End Function

		''' <summary>
		'''     Cancels the JPG export.
		''' </summary>
		Public Sub CancelJpgExport() Implements IPdfWrapper.CancelJpgExport
			_item.CancelJpgExport()
		End Sub

		''' <summary>
		'''     Exports the text.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="firstPage">The first page.</param>
		''' <param name="lastPage">The last page.</param>
		''' <param name="physLayout">if set to <c>true</c> [physical layout].</param>
		''' <param name="rawOrder">if set to <c>true</c> [raw order].</param>
		''' <returns></returns>
		Public Function ExportText(ByVal fileName As String, ByVal firstPage As Integer, ByVal lastPage As Integer, ByVal physLayout As Boolean, ByVal rawOrder As Boolean) As Integer Implements IPdfWrapper.ExportText
			Return _item.ExportText(fileName, firstPage, lastPage, physLayout, rawOrder)
		End Function

		''' <summary>
		'''     Exports the HTML.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="firstPage">The first page.</param>
		''' <param name="lastPage">The last page.</param>
		''' <param name="params">The parameters.</param>
		''' <returns></returns>
		Public Function ExportHtml(ByVal fileName As String, ByVal firstPage As Integer, ByVal lastPage As Integer, ByVal params As IExportHtmlParams) As Integer Implements IPdfWrapper.ExportHtml
			Return _item.ExportHtml(fileName, firstPage, lastPage, DirectCast(params, ExportHtmlParams).Item)
		End Function

		''' <summary>
		'''     Perfoms the link action.
		''' </summary>
		''' <param name="linkPtr">The link PTR.</param>
		''' <returns></returns>
        Public Function PerfomLinkAction(ByVal linkPtr As IntPtr) As Integer Implements IPdfWrapper.PerfomLinkAction

            Return _item.PerfomLinkAction(linkPtr)
        End Function

		''' <summary>
		'''     Loads the PDF.
		''' </summary>
		''' <param name="stream">The stream.</param>
		''' <returns></returns>
		Public Function LoadPdf(ByVal stream As Stream) As Boolean Implements IPdfWrapper.LoadPdf
			Return _item.LoadPDF(stream)
		End Function

		''' <summary>
		'''     Loads the PDF.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <returns></returns>
		Public Function LoadPdf(ByVal fileName As String) As Boolean Implements IPdfWrapper.LoadPdf
			Return _item.LoadPDF(fileName)
		End Function

		''' <summary>
		'''     Renders the page thread.
		''' </summary>
		''' <param name="hwndHandle">The HWND handle.</param>
		''' <param name="bForce">if set to <c>true</c> [b force].</param>
		''' <returns></returns>
		Public Function RenderPageThread(ByVal hwndHandle As IntPtr, ByVal bForce As Boolean) As Boolean Implements IPdfWrapper.RenderPageThread
			Return _item.RenderPageThread(hwndHandle, bForce)
		End Function

		''' <summary>
		'''     Renders the page.
		''' </summary>
		''' <param name="handler">The handler.</param>
		''' <param name="bForce">if set to <c>true</c> [b force].</param>
		''' <param name="bEnableThread">if set to <c>true</c> [b enable thread].</param>
		''' <returns></returns>
		Public Function RenderPage(ByVal handler As IntPtr, ByVal bForce As Boolean, ByVal bEnableThread As Boolean) As Boolean Implements IPdfWrapper.RenderPage
			Return _item.RenderPage(handler, bForce, bEnableThread)
		End Function

		''' <summary>
		'''     Renders the page.
		''' </summary>
		''' <param name="handler">The handler.</param>
		''' <param name="bForce">if set to <c>true</c> [b force].</param>
		''' <returns></returns>
		Public Function RenderPage(ByVal handler As IntPtr, ByVal bForce As Boolean) As Boolean Implements IPdfWrapper.RenderPage
			Return _item.RenderPage(handler, bForce)
		End Function

		''' <summary>
		'''     Renders the page.
		''' </summary>
		''' <param name="handler">The handler.</param>
		''' <returns></returns>
		Public Function RenderPage(ByVal handler As IntPtr) As Boolean Implements IPdfWrapper.RenderPage
			Return _item.RenderPage(handler)
		End Function

		''' <summary>
		'''     Draws the page HDC.
		''' </summary>
		''' <param name="hdc">The HDC.</param>
		''' <returns></returns>
		Public Function DrawPageHdc(ByVal hdc As IntPtr) As Boolean Implements IPdfWrapper.DrawPageHdc
			Return _item.DrawPageHDC(hdc)
		End Function

		''' <summary>
		'''     Fits to width.
		''' </summary>
		''' <param name="handler">The handler.</param>
		Public Sub FitToWidth(ByVal handler As IntPtr) Implements IPdfWrapper.FitToWidth
			_item.FitToWidth(handler)
		End Sub

		''' <summary>
		'''     Fits to height.
		''' </summary>
		''' <param name="handler">The handler.</param>
		Public Sub FitToHeight(ByVal handler As IntPtr) Implements IPdfWrapper.FitToHeight
			_item.FitToHeight(handler)
		End Sub

		''' <summary>
		'''     Zooms the in.
		''' </summary>
		Public Sub ZoomIn() Implements IPdfWrapper.ZoomIn
			_item.ZoomIN()
		End Sub

		''' <summary>
		'''     Zooms the out.
		''' </summary>
		Public Sub ZoomOut() Implements IPdfWrapper.ZoomOut
			_item.ZoomOut()
		End Sub

		''' <summary>
		'''     Next page.
		''' </summary>
		Public Sub NextPage() Implements IPdfWrapper.NextPage
			_item.NextPage()
		End Sub

		''' <summary>
		'''     Previous page.
		''' </summary>
		Public Sub PreviousPage() Implements IPdfWrapper.PreviousPage
			_item.PreviousPage()
		End Sub

		''' <summary>
		'''     Finds the destination.
		''' </summary>
		''' <param name="destName">Name of the dest.</param>
		''' <returns></returns>
		Public Function FindDestination(ByVal destName As String) As ILinkDest Implements IPdfWrapper.FindDestination
			Return New LinkDest(_item.FindDestination(destName))
		End Function

		''' <summary>
		'''     Finds the text.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <param name="iPage">The i page.</param>
		''' <param name="SearchOrder">The search order.</param>
		''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
		''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
		''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
		''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
		''' <returns></returns>
		Public Function FindText(ByVal sText As String, ByVal iPage As Integer, ByVal SearchOrder As PdfSearchOrder, ByVal bCaseSensitive As Boolean, ByVal bBackward As Boolean, ByVal bMarkAll As Boolean, ByVal bWholeDoc As Boolean) As Integer Implements IPdfWrapper.FindText
            Return _item.FindText(sText, iPage, CType(CInt(SearchOrder), PDFLibNet32.PDFSearchOrder), bCaseSensitive, bBackward, bMarkAll, bWholeDoc)
        End Function

		''' <summary>
		'''     Finds the text.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <param name="iPage">The i page.</param>
		''' <param name="SearchOrder">The search order.</param>
		''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
		''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
		''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
		''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
		''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
		''' <returns></returns>
		Public Function FindText(ByVal sText As String, ByVal iPage As Integer, ByVal SearchOrder As PdfSearchOrder, ByVal bCaseSensitive As Boolean, ByVal bBackward As Boolean, ByVal bMarkAll As Boolean, ByVal bWholeDoc As Boolean, ByVal bWholeWord As Boolean) As Integer Implements IPdfWrapper.FindText
            Return _item.FindText(sText, iPage, CType(CInt(SearchOrder), PDFLibNet32.PDFSearchOrder), bCaseSensitive, bBackward, bMarkAll, bWholeDoc, bWholeWord)
        End Function

		''' <summary>
		'''     Finds the text.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <param name="iPage">The i page.</param>
		''' <param name="SearchOrder">The search order.</param>
		''' <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
		''' <param name="bBackward">if set to <c>true</c> [b backward].</param>
		''' <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
		''' <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
		''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
		''' <param name="stopOnFirstPageResults">if set to <c>true</c> [stop on first page results].</param>
		''' <returns></returns>
		Public Function FindText(ByVal sText As String, ByVal iPage As Integer, ByVal SearchOrder As PdfSearchOrder, ByVal bCaseSensitive As Boolean, ByVal bBackward As Boolean, ByVal bMarkAll As Boolean, ByVal bWholeDoc As Boolean, ByVal bWholeWord As Boolean, ByVal stopOnFirstPageResults As Boolean) As Integer Implements IPdfWrapper.FindText
            Return _item.FindText(sText, iPage, CType(CInt(SearchOrder), PDFLibNet32.PDFSearchOrder), bCaseSensitive, bBackward, bMarkAll, bWholeDoc, bWholeWord, stopOnFirstPageResults)
        End Function

		''' <summary>
		'''     Finds the first.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <param name="SearchOrder">The search order.</param>
		''' <param name="Backward">if set to <c>true</c> [backward].</param>
		''' <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
		''' <returns></returns>
		Public Function FindFirst(ByVal sText As String, ByVal SearchOrder As PdfSearchOrder, ByVal Backward As Boolean, ByVal bWholeWord As Boolean) As Integer Implements IPdfWrapper.FindFirst
            Return _item.FindFirst(sText, CType(CInt(SearchOrder), PDFLibNet32.PDFSearchOrder), Backward, bWholeWord)
        End Function

		''' <summary>
		'''     Finds the next.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <returns></returns>
		Public Function FindNext(ByVal sText As String) As Integer Implements IPdfWrapper.FindNext
			Return _item.FindNext(sText)
		End Function

		''' <summary>
		'''     Finds the previous.
		''' </summary>
		''' <param name="sText">The s text.</param>
		''' <returns></returns>
		Public Function FindPrevious(ByVal sText As String) As Integer Implements IPdfWrapper.FindPrevious
			Return _item.FindPrevious(sText)
		End Function

		''' <summary>
		'''     Prints to file.
		''' </summary>
		''' <param name="fileName">Name of the file.</param>
		''' <param name="fromPage">From page.</param>
		''' <param name="toPage">To page.</param>
		''' <returns></returns>
		Public Function PrintToFile(ByVal fileName As String, ByVal fromPage As Integer, ByVal toPage As Integer) As Integer Implements IPdfWrapper.PrintToFile
			Return _item.PrintToFile(fileName, fromPage, toPage)
		End Function

		''' <summary>
		'''     Gets the links.
		''' </summary>
		''' <param name="iPage">The i page.</param>
		''' <returns></returns>
		Public Function GetLinks(ByVal iPage As Integer) As List(Of IPageLink) Implements IPdfWrapper.GetLinks
			Dim pageLinks = _item.GetLinks(iPage)
			Dim links = New List(Of IPageLink)()
			For Each pageLink In pageLinks
				links.Add(New PageLink(pageLink))
			Next pageLink

			Return links
		End Function

		''' <summary>
		'''     Points the user to dev.
		''' </summary>
		''' <param name="point">The point.</param>
		''' <returns></returns>
		Public Function PointUserToDev(ByVal point As PointF) As PointF Implements IPdfWrapper.PointUserToDev
			Return _item.PointUserToDev(point)
		End Function

		''' <summary>
		'''     Points the dev to user.
		''' </summary>
		''' <param name="point">The point.</param>
		''' <returns></returns>
		Public Function PointDevToUser(ByVal point As PointF) As PointF Implements IPdfWrapper.PointDevToUser
			Return _item.PointDevToUser(point)
		End Function

		''' <summary>
		'''     PDFs the wrapper export JPG finished.
		''' </summary>
		Private Sub PdfWrapper_ExportJpgFinished()
			ExportJpgFinishedEvent?.Invoke(Me, EventArgs.Empty)
		End Sub

		''' <summary>
		'''     PDFs the wrapper export JPG progress.
		''' </summary>
		''' <param name="pageCount">The page count.</param>
		''' <param name="currentPage">The current page.</param>
		''' <returns></returns>
		Private Function PdfWrapper_ExportJpgProgress(ByVal pageCount As Integer, ByVal currentPage As Integer) As Boolean
			Dim pdfWrapperExportJpgProgress = False
			If ExportJpgProgressEvent IsNot Nothing Then
				Dim exportJpgProgressArgs = New ExportJpgProgressArgs(pageCount, currentPage)
				ExportJpgProgressEvent.Invoke(Me, exportJpgProgressArgs)
				pdfWrapperExportJpgProgress = exportJpgProgressArgs.ReturnValue
			End If

			Return pdfWrapperExportJpgProgress
		End Function

		''' <summary>
		'''     PDFs the wrapper PDF load begin.
		''' </summary>
		Private Sub PdfWrapper_PDFLoadBegin()
			PdfLoadBeginEvent?.Invoke(Me, EventArgs.Empty)
		End Sub

		''' <summary>
		'''     PDFs the wrapper PDF load competed.
		''' </summary>
		Private Sub PdfWrapper_PDFLoadCompeted()
			PdfLoadCompetedEvent?.Invoke(Me, EventArgs.Empty)
		End Sub

		''' <summary>
		'''     PDFs the wrapper render finished.
		''' </summary>
		Private Sub PdfWrapper_RenderFinished()
			RenderFinishedEvent?.Invoke(Me, EventArgs.Empty)
		End Sub

		''' <summary>
		'''     PDFs the wrapper render notify finished.
		''' </summary>
		''' <param name="page">The page.</param>
		''' <param name="bSuccess">if set to <c>true</c> [b success].</param>
		Private Sub PdfWrapper_RenderNotifyFinished(ByVal page As Integer, ByVal bSuccess As Boolean)
			RenderNotifyFinishedEvent?.Invoke(Me, New RenderNotifyFinishedArgs(page, bSuccess))
		End Sub
	End Class
End Namespace