Imports System
Imports System.Drawing
Imports System.Windows.Forms
Imports PdfViewerLibrary.Model.Enums
Imports PdfViewerLibrary.Model.EventArgs
Imports PdfViewerLibrary.Utility

Namespace PdfViewerLibrary.Controls
    ''' <summary>
    '''     PageViewer class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.UserControl" />
    Public Class PageViewer
        Inherits UserControl

        Private _bgColor As Color
        Private _bHasMorePagesD As Boolean = True
        Private _bHasMorePagesT As Boolean = True

        Private _deltasCount As Integer
        Private _drawRect As Boolean

        Private _drawShadow As Boolean
        Private _rectColor As Color

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PageViewer" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()

            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint, True)
            AddHandler Application.ApplicationExit, AddressOf MemoryCleanup

            _scrollbarSize = New Size(vsb.Width, hsb.Height)
            _clientLocation = New Point(Margin.Left, Margin.Top)
            _bgColor = BackColor
            _rectColor = Color.Black
        End Sub

        ''' <summary>
        '''     Gets or sets a value indicating whether [draw shadow].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [draw shadow]; otherwise, <c>false</c>.
        ''' </value>
        Public Property DrawShadow As Boolean
            Get
                Return _drawShadow
            End Get
            Set
                _drawShadow = value
                Invalidate()
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets a value indicating whether [draw border].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [draw border]; otherwise, <c>false</c>.
        ''' </value>
        Public Property DrawBorder As Boolean
            Get
                Return _drawRect
            End Get
            Set
                _drawRect = value
                Invalidate()
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the color of the page.
        ''' </summary>
        ''' <value>
        '''     The color of the page.
        ''' </value>
        Public Property PageColor As Color
            Get
                Return _bgColor
            End Get

            Set
                _bgColor = value
                Invalidate()
            End Set
        End Property

        ''' <summary>
        '''     Gets or sets the color of the border.
        ''' </summary>
        ''' <value>
        '''     The color of the border.
        ''' </value>
        Public Property BorderColor As Color
            Get
                Return _rectColor
            End Get
            Set
                _rectColor = value
                Invalidate()
            End Set
        End Property

        Private ReadOnly Property IsActive As Boolean
            Get
                Return True
            End Get
        End Property

        ''' <summary>
        '''     Clients to page.
        ''' </summary>
        ''' <param name="p">The p.</param>
        ''' <returns></returns>
        Public Function ClientToPage(p As Point) As Point
            Dim pp = New Point(p.X + Margin.Left + ScrollPosition.X, p.Y + Margin.Top + ScrollPosition.Y)
            Return pp
        End Function

        ''' <summary>
        '''     Mouses the in page.
        ''' </summary>
        ''' <param name="p">The p.</param>
        ''' <returns></returns>
        Public Function MouseInPage(p As Point) As Boolean
            If IsActive Then
                Dim rect = New Rectangle(0, 0, CurrentView.Width, CurrentView.Height)
                Return rect.Contains(p)
            End If

            Return False
        End Function

        ''' <summary>
        '''     Occurs when [next page].
        ''' </summary>
        Public Event NextPage As EventHandler(Of PdfViewerLibrary.Model.EventArgs.ReturnValueArgs(Of Boolean))

        ''' <summary>
        '''     Points the user to page.
        ''' </summary>
        ''' <param name="p">The p.</param>
        ''' <returns></returns>
        Public Function PointUserToPage(p As Point) As Point
'            
'            int offsetX=0;
'            int offsetY=0;
'
'            if(PageBounds.Y>=0)
'                offsetY = -(2*Margin.Top-PageBounds.Y);
'            else 
'                offsetY = 0;
'            if (PageBounds.X >= 0)
'                offsetX = -(2 * Margin.Left - PageBounds.X);
'            else
'                offsetX = 0;
'
'            if (PageBounds.Height <= ViewSize.Height)
'                offsetY = PageBounds.Y-Margin.Top;
'            if (PageBounds.Width <= ViewSize.Width)
'                offsetX = PageBounds.X-Margin.Left;
'            
            Dim copy = p

            copy.Offset(- PageBounds.X, - PageBounds.Y)
            copy.Offset(CurrentView.X, CurrentView.Y)
'            if(PageBounds.Left>Margin.Left)
'                copy.Offset(-Margin.Left,0);
'            if (PageBounds.Top > Margin.Top)
'                copy.Offset(0, -Margin.Top);
            Return copy
        End Function

        ''' <summary>
        '''     Occurs when [previous page].
        ''' </summary>
        Public Event PreviousPage As EventHandler(Of PdfViewerLibrary.Model.EventArgs.ReturnValueArgs(Of Boolean))

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.Control.MouseDown" /> event.
        ''' </summary>
        ''' <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            Dim pos = e.Location ' PointToClient(e.Location);
            If MouseInPage(pos) AndAlso e.Button = MouseButtons.Left Then
                _pointCurrent = e.Location
                _pointStart = e.Location
                _bMouseCaptured = True
            End If

            e.Location.Offset(Margin.Top, Margin.Bottom)
            MyBase.OnMouseDown(e)
        End Sub

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.Control.MouseMove" /> event.
        ''' </summary>
        ''' <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            Dim pos = e.Location ' PointToClient(e.Location);

            If MouseInPage(pos) AndAlso _bMouseCaptured Then
                Dim offsetX As Integer
                Dim offsetY As Integer

                Select Case GetCursorStatus(e)
                    Case PageViewerCursorStatus.Move
                        Cursor = Cursors.Hand
                        offsetX = e.X - _pointCurrent.X
                        offsetY = e.Y - _pointCurrent.Y
                        If PageBounds.Width > ViewBounds.Width Then
                            _pointX = hsb.Value
                            _pointX -= offsetX
                        End If

                        If PageBounds.Height > ViewBounds.Height Then
                            _pointY = vsb.Value
                            _pointY -= offsetY
                        End If

                        ScrollPosition = New Point(_pointX, _pointY)
                    Case PageViewerCursorStatus.Zoom
                        Cursor = Cursors.SizeAll
                        offsetX = e.X - _pointCurrent.X
                        offsetY = e.Y - _pointCurrent.Y
                        _pointCurrent = e.Location 'Update current Point
                        DrawRubberFrame()
                End Select
            End If

            If MouseInPage(pos) Then
                _pointCurrent = e.Location 'Update current Point
                'e.Location.Offset(Margin.Top, Margin.Bottom);
                MyBase.OnMouseMove(e)
            End If
        End Sub

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.Control.MouseUp" /> event.
        ''' </summary>
        ''' <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            Dim pos = e.Location ' PointToClient(e.Location);
            If MouseInPage(pos) AndAlso _bMouseCaptured Then
                Select Case GetCursorStatus(e)
                    Case PageViewerCursorStatus.Move
                        ScrollPosition = New Point(_pointX, _pointY)
                End Select

                Cursor = Cursors.Default
                _bMouseCaptured = False
                MyBase.OnMouseUp(e)
            End If

            'ReleaseRubberFrame();
        End Sub

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.Control.MouseWheel" /> event.
        ''' </summary>
        ''' <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            Dim pos = e.Location ' pnlPageContanier.PointToClient(e.Location);
            If MouseInPage(pos) Then
                Dim pointY = ScrollPosition.Y
                If e.Delta < 0 Then
                    pointY = ScrollPosition.Y + 120*PageBounds.Height\ViewBounds.Height\6
                ElseIf e.Delta > 0 Then
                    pointY = ScrollPosition.Y - 120*PageBounds.Height\ViewBounds.Height\6
                End If

                ScrollPosition = New Point(ScrollPosition.X, pointY)
                If vsb.Maximum = 0 Then
                    If e.Delta < 0 Then
                        If NextPageEvent IsNot Nothing Then
                            NextPageEvent.Invoke(Me, New ReturnValueArgs(Of Boolean)())
                        End If
                    Else
                        If PreviousPageEvent IsNot Nothing Then
                            PreviousPageEvent.Invoke(Me, New ReturnValueArgs(Of Boolean)())
                        End If
                    End If
                Else
                    If vsb.Value = vsb.Maximum Then
                        'GoNext
                        _deltasCount += 1
                        If _deltasCount > 1 Then
                            _deltasCount = 0
                            If NextPageEvent IsNot Nothing Then
                                Dim returnValueArgs = New ReturnValueArgs(Of Boolean)()
                                NextPageEvent.Invoke(Me, returnValueArgs)
                                _bHasMorePagesD = returnValueArgs.ReturnValue
                            End If

                            _bHasMorePagesT = True
                            If _bHasMorePagesD Then
                                ScrollPosition = New Point(hsb.Value, 0)
                            End If
                        End If
                    End If

                    If vsb.Value = 0 Then
                        'GoNext
                        _deltasCount += 1
                        If _deltasCount > 1 Then
                            _deltasCount = 0
                            'GoBack
                            If PreviousPageEvent IsNot Nothing Then
                                Dim returnValueArgs = New ReturnValueArgs(Of Boolean)()
                                PreviousPageEvent.Invoke(Me, returnValueArgs)
                                _bHasMorePagesT = returnValueArgs.ReturnValue
                            End If

                            _bHasMorePagesD = True
                            If _bHasMorePagesT Then
                                ScrollPosition = New Point(hsb.Value, vsb.Maximum)
                            End If
                        End If
                    End If
                End If
            End If

            MyBase.OnMouseWheel(e)
        End Sub

        Private Sub DoubleBufferControl_MarginChanged(sender As Object, e As EventArgs) Handles MarginChanged 
            _clientLocation = New Point(Margin.Left, Margin.Top)
            Resized()
            Invalidate()
        End Sub

        Private Sub DrawRubberFrame()
            Using g = Graphics.FromHwndInternal(Handle)
                Dim gdi = New GdiInterop(g)
                gdi.DrawLine(Color.Gray, _pointStart, _pointCurrent)
            End Using
        End Sub

        ''' <summary>
        '''     Gets the cursor status.
        ''' </summary>
        ''' <param name="e">The <see cref="MouseEventArgs" /> instance containing the event data.</param>
        ''' <returns></returns>
        Private Function GetCursorStatus(e As MouseEventArgs) As PageViewerCursorStatus
            If e.Button = MouseButtons.Middle Then
                Return PageViewerCursorStatus.Move
            End If

            Return _pageViewerCursorStatus
        End Function

        Private Sub RecalcPageLocation()
            If PageSize.Width < ClientBounds.Width AndAlso PageSize.Height > ClientBounds.Height Then
                'Center vertically
                _pageLocation = New Point((ClientBounds.Width - PageSize.Width)\2 + Margin.Left, Margin.Top - vsb.Value)
            ElseIf PageSize.Width > ClientBounds.Width AndAlso PageSize.Height < ClientBounds.Height Then
                'Center horizontally
                _pageLocation = New Point(Margin.Left - hsb.Value,
                                          (ClientBounds.Height - PageSize.Height)\2 + Margin.Top)
            ElseIf PageSize.Width < ClientBounds.Width AndAlso PageSize.Height < ClientBounds.Height Then
                'center both
                _pageLocation = New Point((ClientBounds.Width - PageSize.Width)\2 + Margin.Left,
                                          (ClientBounds.Height - PageSize.Height)\2 + Margin.Top)
            Else
                _pageLocation = New Point(Margin.Left - hsb.Value, Margin.Top - vsb.Value)
            End If

            _pageBounds = New Rectangle(_pageLocation, PageSize)
        End Sub

        Private Sub Render(TempGraphics As Graphics)
            Dim page = PageBounds

            'Clear with backcolor
            TempGraphics.Clear(BackColor)

            'Draw page background      
            If Not PageBounds.Size.Equals(Size.Empty) Then
                If page.Y < Margin.Top Then
                    page.Height = page.Height + page.Y
                End If

                If page.X < Margin.Left Then
                    page.Width = page.Width + page.X
                End If

                Dim bg As Brush = New SolidBrush(_bgColor)
                TempGraphics.FillRectangle(bg, page)
            End If

            'Custom Paint!
            If PaintControlEvent IsNot Nothing Then
                PaintControlEvent.Invoke(Me, New PaintArgs(CurrentView, PageLocation, TempGraphics))
            End If

            If Not PageBounds.Size.Equals(Size.Empty) Then
                If _drawRect Then
                    Dim mp = New Pen(_rectColor)
                    'Draw page margin
                    TempGraphics.DrawRectangle(mp, page)
                End If

                If DrawShadow Then
                    'Draw a Shadow
                    ShadowDrawing.DrawShadow(TempGraphics, page)
                End If
            End If
        End Sub

        Private Sub Resized()
            '----Window resized----
            'Save status
            Dim bvtoMax = vsb.Value = vsb.Maximum AndAlso vsb.Value > 0
            Dim bhtoMax = hsb.Value = hsb.Maximum AndAlso hsb.Value > 0

            'Recalc View
            Dim viewWidth = Width
            Dim viewHeight = Height
            If PageSize.Width > Width - Margin.Size.Width Then
                viewHeight -= ScrollBarSize.Height
            End If

            If PageSize.Height > Height - Margin.Size.Height Then
                viewWidth -= ScrollBarSize.Width
            End If

            _viewSize = New Size(viewWidth, viewHeight)
            _viewBounds = New Rectangle(Point.Empty, _viewSize)

            'Recalc ClientSize
            Dim clientWidth = viewWidth - Margin.Size.Width
            Dim clientHeight = viewHeight - Margin.Size.Height

            _clientSize = New Size(clientWidth, clientHeight)
            _clientBounds = New Rectangle(ClientLocation, _clientSize)


            InvalidateScrollBarChanged = False
            If PageSize.Height - ClientSize.Height > 0 Then
                vsb.Maximum = (PageSize.Height - ClientSize.Height)\2 + Margin.Size.Height
                vsb.Visible = True
                If bvtoMax Then
                    vsb.Value = vsb.Maximum
                End If
            Else
                vsb.Maximum = 0
                vsb.Value = 0
                vsb.Visible = False
            End If

            If PageSize.Width - ClientSize.Width > 0 Then
                hsb.Maximum = (PageSize.Width - ClientSize.Width)\2 + Margin.Size.Width
                hsb.Visible = True
                If bhtoMax Then
                    hsb.Value = hsb.Maximum
                End If
            Else
                hsb.Maximum = 0
                hsb.Value = 0
                hsb.Visible = False
            End If

            InvalidateScrollBarChanged = True

            'Recalc page location
            RecalcPageLocation()
        End Sub

        Private Sub ZoomChanged()
            'Resize Page
            'Page.Size= newSize;
            Resized() 'Recalculate
            Invalidate() 'Redraw
        End Sub

#Region "Mouse Scrolling/Navigation Private Fields"

        Private EmptyRectangle As New Rectangle(- 1, - 1, 0, 0)
        Private ReadOnly _pageViewerCursorStatus As PageViewerCursorStatus = PageViewerCursorStatus.Move
        Private _pointStart As Point = Point.Empty
        Private _pointCurrent As Point = Point.Empty

        Private _bMouseCapturedStart As Point = Point.Empty
        Private _bMouseCaptured As Boolean
        Private _pointX As Integer
        Private _pointY As Integer

#End Region

#Region "Bounds"

        Private InvalidateScrollBarChanged As Boolean = True
        Private _viewSize As Size
        Private _viewBounds As Rectangle

        Private _clientSize As Size
        Private _clientBounds As Rectangle
        Private _clientLocation As Point

        Private _pageSize As Size
        Private _pageBounds As Rectangle
        Private _pageLocation As Point

        Private _currentView As Rectangle
        Private _scrollbarSize As Size

#End Region

#Region "DoubleBuffer providers"

        Private Const NO_BUFFER_GRAPHICS As Graphics = Nothing
        Private Const NO_BACK_BUFFER As Bitmap = Nothing
        Private Const NO_MANAGED_BACK_BUFFER As BufferedGraphics = Nothing

        Private BackBuffer As Bitmap
        Private BufferGraphics As Graphics
        Private GraphicManager As BufferedGraphicsContext
        Private ManagedBackBuffer As BufferedGraphics

        Private _PaintMethod As DoubleBufferMethod = DoubleBufferMethod.BuiltInOptimizedDoubleBuffer
        Private WithEvents hsb As HScrollBar
        Private WithEvents vsb As VScrollBar

        ''' <summary>
        '''     Occurs when [paint control].
        ''' </summary>
        Public Event PaintControl As EventHandler(Of PaintArgs)

        Private Sub InitializeComponent()
            hsb = New HScrollBar()
            vsb = New VScrollBar()
            SuspendLayout()
            ' 
            ' hsb
            ' 
            hsb.Dock = DockStyle.Bottom
            hsb.Location = New Point(0, 402)
            hsb.Name = "hsb"
            hsb.Size = New Size(361, 17)
            hsb.TabIndex = 0
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: hsb.Scroll += hsb_Scroll;
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: hsb.Resize += vsb_Resize;
            ' 
            ' vsb
            ' 
            vsb.Dock = DockStyle.Right
            vsb.Location = New Point(344, 0)
            vsb.Name = "vsb"
            vsb.Size = New Size(17, 402)
            vsb.TabIndex = 1
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: vsb.Scroll += vScrollBar1_Scroll;
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: vsb.Resize += vsb_Resize;
            ' 
            ' DoubleBufferControl
            ' 
            BackColor = SystemColors.AppWorkspace
            Controls.Add(vsb)
            Controls.Add(hsb)
            Margin = New Padding(10)
            Name = "DoubleBufferControl"
            Size = New Size(361, 419)
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: MarginChanged += DoubleBufferControl_MarginChanged;
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: Resize += DoubleBufferControl_Resize;
            ResumeLayout(False)
        End Sub

        ''' <summary>
        '''     Gets or sets the paint method.
        ''' </summary>
        ''' <value>
        '''     The paint method.
        ''' </value>
        Public Property PaintMethod As DoubleBufferMethod
            Get
                Return _PaintMethod
            End Get
            Set
                _PaintMethod = value
                RemovePaintMethods()

                Select Case value
                    Case DoubleBufferMethod.BuiltInDoubleBuffer
                        SetStyle(ControlStyles.UserPaint, True)
                        DoubleBuffered = True
                    Case DoubleBufferMethod.BuiltInOptimizedDoubleBuffer
                        SetStyle(ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint, True)
                    Case DoubleBufferMethod.ManualDoubleBuffer11
                        SetStyle(ControlStyles.AllPaintingInWmPaint, True)
                        BackBuffer = New Bitmap(ClientRectangle.Width, ClientRectangle.Height)
                        BufferGraphics = Graphics.FromImage(BackBuffer)

                    Case DoubleBufferMethod.ManualDoubleBuffer20
                        SetStyle(ControlStyles.AllPaintingInWmPaint, True)
                        GraphicManager = BufferedGraphicsManager.Current
                        GraphicManager.MaximumBuffer = New Size(Width + 1, Height + 1)
                        ManagedBackBuffer = GraphicManager.Allocate(CreateGraphics(), ClientRectangle)
                End Select
            End Set
        End Property

        Private Sub MemoryCleanup(sender As Object, e As EventArgs)
            If BufferGraphics IsNot NO_BUFFER_GRAPHICS Then
                BufferGraphics.Dispose()
            End If

            If BackBuffer IsNot NO_BACK_BUFFER Then
                BackBuffer.Dispose()
            End If

            If ManagedBackBuffer IsNot NO_MANAGED_BACK_BUFFER Then
                ManagedBackBuffer.Dispose()
            End If
        End Sub

        ''' <summary>
        '''     Raises the <see cref="E:System.Windows.Forms.Control.Paint" /> event.
        ''' </summary>
        ''' <param name="e">A <see cref="T:System.Windows.Forms.PaintEventArgs" /> that contains the event data.</param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            If DesignMode Then
                MyBase.OnPaint(e)
                Return
            End If

            Select Case _PaintMethod
                Case DoubleBufferMethod.NoDoubleBuffer
                    MyBase.OnPaint(e)
                    Render(e.Graphics)

                Case DoubleBufferMethod.BuiltInDoubleBuffer
                    Render(e.Graphics)

                Case DoubleBufferMethod.BuiltInOptimizedDoubleBuffer
                    Render(e.Graphics)

                Case DoubleBufferMethod.ManualDoubleBuffer20
                    PaintDoubleBuffer20(e.Graphics)
            End Select
        End Sub

        Private Sub RemovePaintMethods()
            DoubleBuffered = False

            SetStyle(ControlStyles.OptimizedDoubleBuffer, False)

            If BufferGraphics IsNot NO_BUFFER_GRAPHICS Then
                BufferGraphics.Dispose()
                BufferGraphics = NO_BUFFER_GRAPHICS
            End If

            If BackBuffer IsNot NO_BACK_BUFFER Then
                BackBuffer.Dispose()
                BackBuffer = NO_BACK_BUFFER
            End If

            If ManagedBackBuffer IsNot NO_MANAGED_BACK_BUFFER Then
                ManagedBackBuffer.Dispose()
            End If
        End Sub

        Private Sub DoubleBufferControl_Resize(sender As Object, e As EventArgs) Handles Resize 
            Resized()
            Select Case _PaintMethod
                Case DoubleBufferMethod.ManualDoubleBuffer11
                    BackBuffer = New Bitmap(ClientRectangle.Width, ClientRectangle.Height)
                    BufferGraphics = Graphics.FromImage(BackBuffer)

                Case DoubleBufferMethod.ManualDoubleBuffer20
                    GraphicManager.MaximumBuffer = New Size(Width + 1, Height + 1)

                    If ManagedBackBuffer IsNot NO_MANAGED_BACK_BUFFER Then
                        ManagedBackBuffer.Dispose()
                    End If

                    ManagedBackBuffer = GraphicManager.Allocate(CreateGraphics(), ClientRectangle)
            End Select

            Refresh()
        End Sub

        Private Sub PaintDoubleBuffer20(ControlGraphics As Graphics)
            Try
                Render(ManagedBackBuffer.Graphics)

                ' paint the picture in from the back buffer into the form draw area
                ManagedBackBuffer.Render(ControlGraphics)
            Catch Exp As Exception
                Console.WriteLine(Exp.Message)
            End Try
        End Sub

#End Region

#Region "Bounds"

        ''' <summary>
        '''     Returns the bounds of the current view
        ''' </summary>
        Public Overridable ReadOnly Property CurrentView As Rectangle
            Get
                Dim x = hsb.Value
                Dim y = vsb.Value
                Dim w = ClientSize.Width
                Dim h = ClientSize.Height
                'Begin Coord after margin
                x -= If(x <= Margin.Left, x, Margin.Left)
                y -= If(y <= Margin.Top, y, Margin.Top)
                'Add scrollbar space
                w += If(PageSize.Width <= ViewSize.Width, ScrollBarSize.Width, 0)
                h += If(PageSize.Height <= ViewSize.Height, ScrollBarSize.Height, 0)
                'Add margin space
                w += If(x >= Margin.Left, Margin.Size.Width, Margin.Size.Width)
                h += If(y >= Margin.Top, Margin.Size.Height, Margin.Size.Height)

                'Fix size to PageSize
                If x + w >= PageSize.Width Then
                    w = PageSize.Width - x
                End If

                If y + w >= PageSize.Height Then
                    h = PageSize.Height - y
                End If

                'Adjust for rounding errors
                _currentView = New Rectangle(x, y, w, h)
                'For test purpose, show a window with the CurrentView box
                'frm.CurrentView = _currentView;
                Return _currentView
            End Get
        End Property

        ''' <summary>
        '''     Bounds of the page
        ''' </summary>
        Public Overridable ReadOnly Property PageBounds As Rectangle
            Get
                Return _pageBounds
            End Get
        End Property

        ''' <summary>
        '''     Gets the page location.
        ''' </summary>
        ''' <value>
        '''     The page location.
        ''' </value>
        Public Overridable ReadOnly Property PageLocation As Point
            Get
                Return _pageLocation
            End Get
        End Property


        ''' <summary>
        '''     Gets or sets the size of the page.
        ''' </summary>
        ''' <value>
        '''     The size of the page.
        ''' </value>
        Public Overridable Property PageSize As Size
            Get
                Return _pageSize
            End Get
            Set
                _zoom = 1
                _pageSize = value

                Resized() 'Calculate
                Invalidate() 'Redraw
            End Set
        End Property

        Private _zoom As Single = 1

        ''' <summary>
        '''     Zooms the in.
        ''' </summary>
        Public Overridable Sub ZoomIn()
            ZoomIn(4F/3F)
        End Sub

        ''' <summary>
        '''     Zooms the in.
        ''' </summary>
        ''' <param name="factor">The factor.</param>
        Public Overridable Sub ZoomIn(factor As Single)
            _zoom *= factor
            _pageSize = Size.Round(New SizeF(PageSize.Width*factor, PageSize.Height*factor))

            Resized() 'Calculate
            Invalidate() 'Redraw
        End Sub

        ''' <summary>
        '''     Zooms the out.
        ''' </summary>
        Public Overridable Sub ZoomOut()
            ZoomOut(3F/4F)
        End Sub

        ''' <summary>
        '''     Zooms the out.
        ''' </summary>
        ''' <param name="factor">The factor.</param>
        Public Overridable Sub ZoomOut(factor As Single)
            _zoom *= factor
            _pageSize = Size.Round(New SizeF(PageSize.Width*factor, PageSize.Height*factor))

            Resized() 'Calculate
            Invalidate() 'Redraw
        End Sub

        ''' <summary>
        '''     Bounds of the client view, takes care of margins and scroll bars
        ''' </summary>
        Public Overridable ReadOnly Property ClientBounds As Rectangle
            Get
                Return _clientBounds
            End Get
        End Property

        ''' <summary>
        '''     Gets the client location.
        ''' </summary>
        ''' <value>
        '''     The client location.
        ''' </value>
        Public Overridable ReadOnly Property ClientLocation As Point
            Get
                Return _clientLocation
            End Get
        End Property

        ''' <summary>
        '''     Gets or sets the height and width of the client area of the control.
        ''' </summary>
        Public Shadows Overridable ReadOnly Property ClientSize As Size
            Get
                Return _clientSize
            End Get
        End Property

        ''' <summary>
        '''     Bounds of the view, takes care of the scrollbars
        ''' </summary>
        Public Overridable ReadOnly Property ViewBounds As Rectangle
            Get
                Return _viewBounds
            End Get
        End Property

        ''' <summary>
        '''     Gets the view location.
        ''' </summary>
        ''' <value>
        '''     The view location.
        ''' </value>
        Public Overridable ReadOnly Property ViewLocation As Point
            Get
                Return Point.Empty
            End Get
        End Property

        ''' <summary>
        '''     Gets the size of the view.
        ''' </summary>
        ''' <value>
        '''     The size of the view.
        ''' </value>
        Public Overridable ReadOnly Property ViewSize As Size
            Get
                Return _viewSize
            End Get
        End Property

        ''' <summary>
        '''     Gets the size of the scroll bar.
        ''' </summary>
        ''' <value>
        '''     The size of the scroll bar.
        ''' </value>
        Public Overridable ReadOnly Property ScrollBarSize As Size
            Get
                Return _scrollbarSize
            End Get
        End Property

        ''' <summary>
        '''     Gets or sets the scroll position.
        ''' </summary>
        ''' <value>
        '''     The scroll position.
        ''' </value>
        Public Overridable Property ScrollPosition As Point
            Get
                Dim pos = New Point(hsb.Value, vsb.Value)
                pos.Offset(- Margin.Left, - Margin.Top)
                Return pos
            End Get
            Set
                Dim pos = value
                'Greater equal to zero
                pos.X = Math.Max(0, pos.X)
                pos.Y = Math.Max(0, pos.Y)
                'Margin offset
                'pos.Offset(Margin.Left, Margin.Top);

                'Lower equal to hsb.Maximum
                hsb.Value = Math.Min(pos.X, hsb.Maximum)
                vsb.Value = Math.Min(pos.Y, vsb.Maximum)

                Resized()
                Invalidate()
            End Set
        End Property

#End Region

#Region "ScrollBar"

        Private Sub hsb_Scroll(sender As Object, e As ScrollEventArgs) Handles hsb.Scroll
            If InvalidateScrollBarChanged Then
                RecalcPageLocation()
                Invalidate()
            End If
        End Sub

        Private Sub vsb_Resize(sender As Object, e As EventArgs) Handles hsb.Resize, vsb.Resize
            _scrollbarSize = New Size(vsb.Width, hsb.Height)
            Resized()
            Invalidate()
        End Sub

        Private Sub vScrollBar1_Scroll(sender As Object, e As ScrollEventArgs) Handles vsb.Scroll
            If InvalidateScrollBarChanged Then
                RecalcPageLocation()
                Invalidate()
            End If
        End Sub

#End Region
    End Class
End Namespace