using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Platform;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// PageViewer class
    /// </summary>
    /// <seealso cref="System.Windows.Forms.UserControl" />
    public class PageViewer : UserControl
    {
        /// <summary>
        /// The bg color
        /// </summary>
        private Color _bgColor;
        /// <summary>
        /// The b has more pages d
        /// </summary>
        private bool _bHasMorePagesD = true;
        /// <summary>
        /// The b has more pages t
        /// </summary>
        private bool _bHasMorePagesT = true;

        /// <summary>
        /// The deltas count
        /// </summary>
        private int _deltasCount;
        /// <summary>
        /// The draw rect
        /// </summary>
        private bool _drawRect;

        /// <summary>
        /// The draw shadow
        /// </summary>
        private bool _drawShadow;
        /// <summary>
        /// The rect color
        /// </summary>
        private Color _rectColor;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageViewer" /> class.
        /// </summary>
        public PageViewer()
        {
            InitializeComponent();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Application.ApplicationExit += MemoryCleanup;

            _scrollbarSize = new Size(vsb.Width, hsb.Height);
            _clientLocation = new Point(Margin.Left, Margin.Top);
            _bgColor = BackColor;
            _rectColor = Color.Black;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [draw shadow].
        /// </summary>
        /// <value><c>true</c> if [draw shadow]; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool DrawShadow
        {
            get => _drawShadow;
            set
            {
                _drawShadow = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether [draw border].
        /// </summary>
        /// <value><c>true</c> if [draw border]; otherwise, <c>false</c>.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool DrawBorder
        {
            get => _drawRect;
            set
            {
                _drawRect = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Gets or sets the color of the page.
        /// </summary>
        /// <value>The color of the page.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color PageColor
        {
            get => _bgColor;

            set
            {
                _bgColor = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Gets or sets the color of the border.
        /// </summary>
        /// <value>The color of the border.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor
        {
            get => _rectColor;
            set
            {
                _rectColor = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is active.
        /// </summary>
        /// <value><c>true</c> if this instance is active; otherwise, <c>false</c>.</value>
        private bool IsActive => true;

        /// <summary>
        /// Clients to page.
        /// </summary>
        /// <param name="p">The p.</param>
        /// <returns>Point.</returns>
        public Point ClientToPage(Point p)
        {
            var pp = new Point(p.X + Margin.Left + ScrollPosition.X, p.Y + Margin.Top + ScrollPosition.Y);
            return pp;
        }

        // In zoom mode a selection can start anywhere on the page, which is drawn at PageBounds, not at the origin.
        private bool InZoomSelectionArea(Point p)
        {
            return IsActive && _pageViewerCursorStatus == PageViewerCursorStatus.Zoom && ClientRectangle.Contains(p);
        }

        /// <summary>
        /// Mouses the in page.
        /// </summary>
        /// <param name="p">The p.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool MouseInPage(Point p)
        {
            if (IsActive)
            {
                var rect = new Rectangle(0, 0, CurrentView.Width, CurrentView.Height);
                return rect.Contains(p);
            }

            return false;
        }

        /// <summary>
        /// Raised for every mouse button press on the viewer, before the viewer handles it. Unlike <c>MouseDown</c>,
        /// the pointer events are not filtered by the page area. The GTK platform services use them in place of the
        /// global mouse hooks of Windows.
        /// </summary>
        internal event MouseEventHandler PointerDown;

        /// <summary>Raised for every mouse button release on the viewer (see <see cref="PointerDown" />).</summary>
        internal event MouseEventHandler PointerUp;

        /// <summary>Raised for every mouse move over the viewer (see <see cref="PointerDown" />).</summary>
        internal event MouseEventHandler PointerMove;

        /// <summary>
        /// Occurs when [next page].
        /// </summary>
        public event EventHandler<ReturnValueArgs<bool>> NextPage;

        /// <summary>
        /// Points the user to page.
        /// </summary>
        /// <param name="p">The p.</param>
        /// <returns>Point.</returns>
        public Point PointUserToPage(Point p)
        {
            /*
            int offsetX=0;
            int offsetY=0;

            if(PageBounds.Y>=0)
                offsetY = -(2*Margin.Top-PageBounds.Y);
            else 
                offsetY = 0;
            if (PageBounds.X >= 0)
                offsetX = -(2 * Margin.Left - PageBounds.X);
            else
                offsetX = 0;

            if (PageBounds.Height <= ViewSize.Height)
                offsetY = PageBounds.Y-Margin.Top;
            if (PageBounds.Width <= ViewSize.Width)
                offsetX = PageBounds.X-Margin.Left;
            */
            var copy = p;

            copy.Offset(-PageBounds.X, -PageBounds.Y);
            copy.Offset(CurrentView.X, CurrentView.Y);
            /*if(PageBounds.Left>Margin.Left)
                copy.Offset(-Margin.Left,0);
            if (PageBounds.Top > Margin.Top)
                copy.Offset(0, -Margin.Top);*/
            return copy;
        }

        /// <summary>
        /// Occurs when [previous page].
        /// </summary>
        public event EventHandler<ReturnValueArgs<bool>> PreviousPage;

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseDown" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            PointerDown?.Invoke(this, e);
            var pos = e.Location; // PointToClient(e.Location);
            if (e.Button == MouseButtons.Left && (MouseInPage(pos) || InZoomSelectionArea(pos)))
            {
                _pointCurrent = e.Location;
                _pointStart = e.Location;
                _pointX = ScrollPosition.X;
                _pointY = ScrollPosition.Y;
                _bMouseCaptured = true;
            }

            e.Location.Offset(Margin.Top, Margin.Bottom);
            base.OnMouseDown(e);
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseMove" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            PointerMove?.Invoke(this, e);
            var pos = e.Location; // PointToClient(e.Location);

            if (_bMouseCaptured && (MouseInPage(pos) || InZoomSelectionArea(pos)))
            {
                int offsetX;
                int offsetY;

                switch (GetCursorStatus(e))
                {
                    case PageViewerCursorStatus.Move:
                        Cursor = Cursors.Hand;
                        offsetX = e.X - _pointCurrent.X;
                        offsetY = e.Y - _pointCurrent.Y;
                        _pointX = ScrollPosition.X;
                        _pointY = ScrollPosition.Y;
                        if (PageBounds.Width > ViewBounds.Width)
                        {
                            _pointX -= offsetX;
                        }

                        if (PageBounds.Height > ViewBounds.Height)
                        {
                            _pointY -= offsetY;
                        }

                        ScrollPosition = new Point(_pointX, _pointY);
                        break;
                    case PageViewerCursorStatus.Zoom:
                        Cursor = Cursors.Cross;
                        _pointCurrent = e.Location; //Update current Point
                        DrawRubberFrame();
                        break;
                }
            }

            if (MouseInPage(pos))
            {
                _pointCurrent = e.Location; //Update current Point
                //e.Location.Offset(Margin.Top, Margin.Bottom);
                base.OnMouseMove(e);
            }
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseUp" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            PointerUp?.Invoke(this, e);
            if (_bMouseCaptured)
            {
                PlatformServices.Current.EndRubberLine(this);
            }

            // The selection ends where the button is released, also outside of the page area.
            if (_bMouseCaptured && e.Button == MouseButtons.Left && GetCursorStatus(e) == PageViewerCursorStatus.Zoom)
            {
                _bMouseCaptured = false;
                Cursor = Cursors.Cross;
                // The viewer that zooms clips the rectangle to the page.
                var area = SelectionRectangle(_pointStart, e.Location);
                ZoomRectangleSelected?.Invoke(this, new ZoomRectangleArgs(area));
                base.OnMouseUp(e);
                return;
            }

            var pos = e.Location; // PointToClient(e.Location);
            if (MouseInPage(pos) && _bMouseCaptured)
            {
                switch (GetCursorStatus(e))
                {
                    case PageViewerCursorStatus.Move:
                        ScrollPosition = new Point(_pointX, _pointY);
                        break;
                }

                Cursor = _pageViewerCursorStatus == PageViewerCursorStatus.Zoom ? Cursors.Cross : Cursors.Default;
                _bMouseCaptured = false;
                base.OnMouseUp(e);
            }

        }

        /// <summary>
        /// Raised when the left button is released after a drag in zoom mode, with the dragged rectangle, which can reach
        /// outside the page (the receiver clips it). A click without a drag raises it with an empty rectangle.
        /// </summary>
        internal event EventHandler<ZoomRectangleArgs> ZoomRectangleSelected;

        /// <summary>
        /// Gets or sets what dragging the left button does: <see cref="PageViewerCursorStatus.Move" /> (the default) pans
        /// the page, <see cref="PageViewerCursorStatus.Zoom" /> draws a selection frame and raises
        /// <see cref="ZoomRectangleSelected" /> when the button is released. Setting it cancels a drag in progress.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal PageViewerCursorStatus CursorStatus
        {
            get => _pageViewerCursorStatus;
            set
            {
                if (_pageViewerCursorStatus == value)
                {
                    return;
                }

                _pageViewerCursorStatus = value;
                if (_bMouseCaptured)
                {
                    _bMouseCaptured = false;
                }

                PlatformServices.Current.EndRubberLine(this);
                Cursor = value == PageViewerCursorStatus.Zoom ? Cursors.Cross : Cursors.Default;
            }
        }

        private static Rectangle SelectionRectangle(Point a, Point b)
        {
            return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.MouseWheel" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            var pos = e.Location; // pnlPageContanier.PointToClient(e.Location);
            if (MouseInPage(pos))
            {
                var pointY = ScrollPosition.Y;
                if (e.Delta < 0)
                {
                    pointY = ScrollPosition.Y + 120 * PageBounds.Height / ViewBounds.Height / 6;
                }
                else if (e.Delta > 0)
                {
                    pointY = ScrollPosition.Y - 120 * PageBounds.Height / ViewBounds.Height / 6;
                }

                ScrollPosition = new Point(ScrollPosition.X, pointY);
                if (vsb.Maximum == 0)
                {
                    if (e.Delta < 0)
                    {
                        if (NextPage != null)
                        {
                            NextPage.Invoke(this, new ReturnValueArgs<bool>());
                        }
                    }
                    else
                    {
                        if (PreviousPage != null)
                        {
                            PreviousPage.Invoke(this, new ReturnValueArgs<bool>());
                        }
                    }
                }
                else
                {
                    if (vsb.Value == vsb.Maximum)
                    {
                        //GoNext
                        _deltasCount++;
                        if (_deltasCount > 1)
                        {
                            _deltasCount = 0;
                            if (NextPage != null)
                            {
                                var returnValueArgs = new ReturnValueArgs<bool>();
                                NextPage.Invoke(this, returnValueArgs);
                                _bHasMorePagesD = returnValueArgs.ReturnValue;
                            }

                            _bHasMorePagesT = true;
                            if (_bHasMorePagesD)
                            {
                                ScrollPosition = new Point(ScrollPosition.X, -Margin.Top);
                            }
                        }
                    }

                    if (vsb.Value == 0)
                    {
                        //GoNext
                        _deltasCount++;
                        if (_deltasCount > 1)
                        {
                            _deltasCount = 0;
                            //GoBack
                            if (PreviousPage != null)
                            {
                                var returnValueArgs = new ReturnValueArgs<bool>();
                                PreviousPage.Invoke(this,returnValueArgs);
                                _bHasMorePagesT = returnValueArgs.ReturnValue;
                            }

                            _bHasMorePagesD = true;
                            if (_bHasMorePagesT)
                            {
                                ScrollPosition = new Point(ScrollPosition.X, vsb.Maximum);
                            }
                        }
                    }
                }
            }

            base.OnMouseWheel(e);
        }

        /// <summary>
        /// Handles the MarginChanged event of the DoubleBufferControl control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void DoubleBufferControl_MarginChanged(object sender, EventArgs e)
        {
            _clientLocation = new Point(Margin.Left, Margin.Top);
            Resized();
            Invalidate();
        }

        /// <summary>
        /// Draws the rubber frame.
        /// </summary>
        private void DrawRubberFrame()
        {
            PlatformServices.Current.DrawRubberLine(this, Color.Gray, _pointStart, _pointCurrent);
        }

        /// <summary>
        /// Gets the cursor status.
        /// </summary>
        /// <param name="e">The <see cref="MouseEventArgs" /> instance containing the event data.</param>
        /// <returns>PageViewerCursorStatus.</returns>
        private PageViewerCursorStatus GetCursorStatus(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                return PageViewerCursorStatus.Move;
            }

            return _pageViewerCursorStatus;
        }

        /// <summary>
        /// Recalcs the page location.
        /// </summary>
        private void RecalcPageLocation()
        {
            if (PageSize.Width < ClientBounds.Width && PageSize.Height > ClientBounds.Height)
                //Center vertically
            {
                _pageLocation = new Point((ClientBounds.Width - PageSize.Width) / 2 + Margin.Left,
                    Margin.Top - vsb.Value);
            }
            else if (PageSize.Width > ClientBounds.Width && PageSize.Height < ClientBounds.Height)
                //Center horizontally
            {
                _pageLocation = new Point(Margin.Left - hsb.Value,
                    (ClientBounds.Height - PageSize.Height) / 2 + Margin.Top);
            }
            else if (PageSize.Width < ClientBounds.Width && PageSize.Height < ClientBounds.Height)
                //center both
            {
                _pageLocation = new Point((ClientBounds.Width - PageSize.Width) / 2 + Margin.Left,
                    (ClientBounds.Height - PageSize.Height) / 2 + Margin.Top);
            }
            else
            {
                _pageLocation = new Point(Margin.Left - hsb.Value, Margin.Top - vsb.Value);
            }

            _pageBounds = new Rectangle(_pageLocation, PageSize);
        }

        /// <summary>
        /// Renders the specified temporary graphics.
        /// </summary>
        /// <param name="TempGraphics">The temporary graphics.</param>
        private void Render(Graphics TempGraphics)
        {
            var page = PageBounds;

            //Clear with backcolor
            TempGraphics.Clear(BackColor);

            //Draw page background      
            if (!PageBounds.Size.Equals(Size.Empty))
            {
                if (page.Y < Margin.Top)
                {
                    page.Height = page.Height + page.Y;
                }

                if (page.X < Margin.Left)
                {
                    page.Width = page.Width + page.X;
                }

                Brush bg = new SolidBrush(_bgColor);
                TempGraphics.FillRectangle(bg, page);
            }

            //Custom Paint!
            if (PaintControl != null)
            {
                PaintControl.Invoke(this, new PaintArgs(CurrentView, PageLocation, TempGraphics));
            }

            if (!PageBounds.Size.Equals(Size.Empty))
            {
                if (_drawRect)
                {
                    var mp = new Pen(_rectColor);
                    //Draw page margin
                    TempGraphics.DrawRectangle(mp, page);
                }

                if (DrawShadow)
                    //Draw a Shadow
                {
                    ShadowDrawing.DrawShadow(TempGraphics, page);
                }
            }
        }

        /// <summary>
        /// Resizeds this instance.
        /// </summary>
        private void Resized()
        {
            //----Window resized----
            //Save status
            var bvtoMax = vsb.Value == vsb.Maximum && vsb.Value > 0;
            var bhtoMax = hsb.Value == hsb.Maximum && hsb.Value > 0;

            //Recalc View
            var viewWidth = Width;
            var viewHeight = Height;
            if (PageSize.Width > Width - Margin.Size.Width)
            {
                viewHeight -= ScrollBarSize.Height;
            }

            if (PageSize.Height > Height - Margin.Size.Height)
            {
                viewWidth -= ScrollBarSize.Width;
            }

            _viewSize = new Size(viewWidth, viewHeight);
            _viewBounds = new Rectangle(Point.Empty, _viewSize);

            //Recalc ClientSize
            var clientWidth = viewWidth - Margin.Size.Width;
            var clientHeight = viewHeight - Margin.Size.Height;

            _clientSize = new Size(clientWidth, clientHeight);
            _clientBounds = new Rectangle(ClientLocation, _clientSize);


            InvalidateScrollBarChanged = false;
            if (PageSize.Height - ClientSize.Height > 0)
            {
                vsb.Maximum = (PageSize.Height - ClientSize.Height) / 2 + Margin.Size.Height;
                vsb.Visible = true;
                if (bvtoMax)
                {
                    vsb.Value = vsb.Maximum;
                }
            }
            else
            {
                vsb.Maximum = 0;
                vsb.Value = 0;
                vsb.Visible = false;
            }

            if (PageSize.Width - ClientSize.Width > 0)
            {
                hsb.Maximum = (PageSize.Width - ClientSize.Width) / 2 + Margin.Size.Width;
                hsb.Visible = true;
                if (bhtoMax)
                {
                    hsb.Value = hsb.Maximum;
                }
            }
            else
            {
                hsb.Maximum = 0;
                hsb.Value = 0;
                hsb.Visible = false;
            }

            InvalidateScrollBarChanged = true;

            //Recalc page location
            RecalcPageLocation();
        }

        /// <summary>
        /// Zooms the changed.
        /// </summary>
        private void ZoomChanged()
        {
            //Resize Page
            //Page.Size= newSize;
            Resized(); //Recalculate
            Invalidate(); //Redraw
        }

        #region Mouse Scrolling/Navigation Private Fields

        /// <summary>
        /// The empty rectangle
        /// </summary>
        private Rectangle EmptyRectangle = new Rectangle(-1, -1, 0, 0);
        /// <summary>
        /// The page viewer cursor status
        /// </summary>
        private PageViewerCursorStatus _pageViewerCursorStatus = PageViewerCursorStatus.Move;
        /// <summary>
        /// The point start
        /// </summary>
        private Point _pointStart = Point.Empty;
        /// <summary>
        /// The point current
        /// </summary>
        private Point _pointCurrent = Point.Empty;

        /// <summary>
        /// The b mouse captured start
        /// </summary>
        private Point _bMouseCapturedStart = Point.Empty;
        /// <summary>
        /// The b mouse captured
        /// </summary>
        private bool _bMouseCaptured;
        /// <summary>
        /// The point x
        /// </summary>
        private int _pointX;
        /// <summary>
        /// The point y
        /// </summary>
        private int _pointY;

        #endregion

        #region Bounds

        /// <summary>
        /// The invalidate scroll bar changed
        /// </summary>
        private bool InvalidateScrollBarChanged = true;
        /// <summary>
        /// The view size
        /// </summary>
        private Size _viewSize;
        /// <summary>
        /// The view bounds
        /// </summary>
        private Rectangle _viewBounds;

        /// <summary>
        /// The client size
        /// </summary>
        private Size _clientSize;
        /// <summary>
        /// The client bounds
        /// </summary>
        private Rectangle _clientBounds;
        /// <summary>
        /// The client location
        /// </summary>
        private Point _clientLocation;

        /// <summary>
        /// The page size
        /// </summary>
        private Size _pageSize;
        /// <summary>
        /// The page bounds
        /// </summary>
        private Rectangle _pageBounds;
        /// <summary>
        /// The page location
        /// </summary>
        private Point _pageLocation;

        /// <summary>
        /// The current view
        /// </summary>
        private Rectangle _currentView;
        /// <summary>
        /// The scrollbar size
        /// </summary>
        private Size _scrollbarSize;

        #endregion

        #region DoubleBuffer providers

        /// <summary>
        /// The no buffer graphics
        /// </summary>
        private const Graphics NO_BUFFER_GRAPHICS = null;
        /// <summary>
        /// The no back buffer
        /// </summary>
        private const Bitmap NO_BACK_BUFFER = null;
        /// <summary>
        /// The no managed back buffer
        /// </summary>
        private const BufferedGraphics NO_MANAGED_BACK_BUFFER = null;

        /// <summary>
        /// The back buffer
        /// </summary>
        private Bitmap BackBuffer;
        /// <summary>
        /// The buffer graphics
        /// </summary>
        private Graphics BufferGraphics;
        /// <summary>
        /// The graphic manager
        /// </summary>
        private BufferedGraphicsContext GraphicManager;
        /// <summary>
        /// The managed back buffer
        /// </summary>
        private BufferedGraphics ManagedBackBuffer;

        /// <summary>
        /// The paint method
        /// </summary>
        private DoubleBufferMethod _PaintMethod = DoubleBufferMethod.BuiltInOptimizedDoubleBuffer;
        /// <summary>
        /// The HSB
        /// </summary>
        private HScrollBar hsb;
        /// <summary>
        /// The VSB
        /// </summary>
        private VScrollBar vsb;

        /// <summary>
        /// Occurs when [paint control].
        /// </summary>
        public event EventHandler<PaintArgs> PaintControl;

        /// <summary>
        /// Initializes the component.
        /// </summary>
        private void InitializeComponent()
        {
            hsb = new HScrollBar();
            vsb = new VScrollBar();
            SuspendLayout();
            // 
            // hsb
            // 
            hsb.Dock = DockStyle.Bottom;
            hsb.Location = new Point(0, 402);
            hsb.Name = "hsb";
            hsb.Size = new Size(361, 17);
            hsb.TabIndex = 0;
            hsb.Scroll += hsb_Scroll;
            hsb.Resize += vsb_Resize;
            // 
            // vsb
            // 
            vsb.Dock = DockStyle.Right;
            vsb.Location = new Point(344, 0);
            vsb.Name = "vsb";
            vsb.Size = new Size(17, 402);
            vsb.TabIndex = 1;
            vsb.Scroll += vScrollBar1_Scroll;
            vsb.Resize += vsb_Resize;
            // 
            // DoubleBufferControl
            // 
            BackColor = SystemColors.AppWorkspace;
            Controls.Add(vsb);
            Controls.Add(hsb);
            Margin = new Padding(10);
            Name = "DoubleBufferControl";
            Size = new Size(361, 419);
            MarginChanged += DoubleBufferControl_MarginChanged;
            Resize += DoubleBufferControl_Resize;
            ResumeLayout(false);
        }

        /// <summary>
        /// Gets or sets the paint method.
        /// </summary>
        /// <value>The paint method.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DoubleBufferMethod PaintMethod
        {
            get => _PaintMethod;
            set
            {
                _PaintMethod = value;
                RemovePaintMethods();

                switch (value)
                {
                    case DoubleBufferMethod.BuiltInDoubleBuffer:
                        SetStyle(ControlStyles.UserPaint, true);
                        DoubleBuffered = true;
                        break;
                    case DoubleBufferMethod.BuiltInOptimizedDoubleBuffer:
                        SetStyle(
                            ControlStyles.OptimizedDoubleBuffer |
                            ControlStyles.AllPaintingInWmPaint, true);
                        break;
                    case DoubleBufferMethod.ManualDoubleBuffer11:
                        SetStyle(ControlStyles.AllPaintingInWmPaint, true);
                        BackBuffer = new Bitmap(ClientRectangle.Width, ClientRectangle.Height);
                        BufferGraphics = Graphics.FromImage(BackBuffer);
                        break;

                    case DoubleBufferMethod.ManualDoubleBuffer20:
                        SetStyle(ControlStyles.AllPaintingInWmPaint, true);
                        GraphicManager = BufferedGraphicsManager.Current;
                        GraphicManager.MaximumBuffer = new Size(Width + 1, Height + 1);
                        ManagedBackBuffer = GraphicManager.Allocate(CreateGraphics(), ClientRectangle);
                        break;
                }
            }
        }

        /// <summary>
        /// Memories the cleanup.
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void MemoryCleanup(object sender, EventArgs e)
        {
            if (BufferGraphics != NO_BUFFER_GRAPHICS)
            {
                BufferGraphics.Dispose();
            }

            if (BackBuffer != NO_BACK_BUFFER)
            {
                BackBuffer.Dispose();
            }

            if (ManagedBackBuffer != NO_MANAGED_BACK_BUFFER)
            {
                ManagedBackBuffer.Dispose();
            }
        }

        /// <summary>
        /// Raises the <see cref="E:System.Windows.Forms.Control.Paint" /> event.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.PaintEventArgs" /> that contains the event data.</param>
        protected override void OnPaint(PaintEventArgs e)
        {
            if (DesignMode)
            {
                base.OnPaint(e);
                return;
            }

            switch (_PaintMethod)
            {
                case DoubleBufferMethod.NoDoubleBuffer:
                    base.OnPaint(e);
                    Render(e.Graphics);
                    PlatformServices.Current.PaintOverlay(this, e.Graphics);
                    break;

                case DoubleBufferMethod.BuiltInDoubleBuffer:
                    Render(e.Graphics);
                    PlatformServices.Current.PaintOverlay(this, e.Graphics);
                    break;

                case DoubleBufferMethod.BuiltInOptimizedDoubleBuffer:
                    Render(e.Graphics);
                    PlatformServices.Current.PaintOverlay(this, e.Graphics);
                    break;

                case DoubleBufferMethod.ManualDoubleBuffer20:
                    PaintDoubleBuffer20(e.Graphics);
                    PlatformServices.Current.PaintOverlay(this, e.Graphics);
                    break;
            }
        }

        /// <summary>
        /// Removes the paint methods.
        /// </summary>
        private void RemovePaintMethods()
        {
            DoubleBuffered = false;

            SetStyle(ControlStyles.OptimizedDoubleBuffer, false);

            if (BufferGraphics != NO_BUFFER_GRAPHICS)
            {
                BufferGraphics.Dispose();
                BufferGraphics = NO_BUFFER_GRAPHICS;
            }

            if (BackBuffer != NO_BACK_BUFFER)
            {
                BackBuffer.Dispose();
                BackBuffer = NO_BACK_BUFFER;
            }

            if (ManagedBackBuffer != NO_MANAGED_BACK_BUFFER)
            {
                ManagedBackBuffer.Dispose();
            }
        }

        /// <summary>
        /// Handles the Resize event of the DoubleBufferControl control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void DoubleBufferControl_Resize(object sender, EventArgs e)
        {
            Resized();
            switch (_PaintMethod)
            {
                case DoubleBufferMethod.ManualDoubleBuffer11:
                    BackBuffer = new Bitmap(ClientRectangle.Width, ClientRectangle.Height);
                    BufferGraphics = Graphics.FromImage(BackBuffer);
                    break;

                case DoubleBufferMethod.ManualDoubleBuffer20:
                    GraphicManager.MaximumBuffer = new Size(Width + 1, Height + 1);

                    if (ManagedBackBuffer != NO_MANAGED_BACK_BUFFER)
                    {
                        ManagedBackBuffer.Dispose();
                    }

                    ManagedBackBuffer = GraphicManager.Allocate(CreateGraphics(), ClientRectangle);
                    break;
            }

            Refresh();
        }

        /// <summary>
        /// Paints the double buffer20.
        /// </summary>
        /// <param name="ControlGraphics">The control graphics.</param>
        private void PaintDoubleBuffer20(Graphics ControlGraphics)
        {
            try
            {
                Render(ManagedBackBuffer.Graphics);

                // paint the picture in from the back buffer into the form draw area
                ManagedBackBuffer.Render(ControlGraphics);
            }
            catch (Exception Exp)
            {
                Console.WriteLine(Exp.Message);
            }
        }

        #endregion

        #region Bounds

        /// <summary>
        /// Returns the bounds of the current view
        /// </summary>
        /// <value>The current view.</value>
        public virtual Rectangle CurrentView
        {
            get
            {
                var x = hsb.Value;
                var y = vsb.Value;
                var w = ClientSize.Width;
                var h = ClientSize.Height;
                //Begin Coord after margin
                x -= x <= Margin.Left ? x : Margin.Left;
                y -= y <= Margin.Top ? y : Margin.Top;
                //Add scrollbar space
                w += PageSize.Width <= ViewSize.Width ? ScrollBarSize.Width : 0;
                h += PageSize.Height <= ViewSize.Height ? ScrollBarSize.Height : 0;
                //Add margin space
                w += x >= Margin.Left ? Margin.Size.Width : Margin.Size.Width;
                h += y >= Margin.Top ? Margin.Size.Height : Margin.Size.Height;

                //Fix size to PageSize
                if (x + w >= PageSize.Width)
                {
                    w = PageSize.Width - x;
                }

                if (y + w >= PageSize.Height)
                {
                    h = PageSize.Height - y;
                }

                //Adjust for rounding errors
                _currentView = new Rectangle(x, y, w, h);
                //For test purpose, show a window with the CurrentView box
                //frm.CurrentView = _currentView;
                return _currentView;
            }
        }

        /// <summary>
        /// Bounds of the page
        /// </summary>
        /// <value>The page bounds.</value>
        public virtual Rectangle PageBounds => _pageBounds;

        /// <summary>
        /// Gets the page location.
        /// </summary>
        /// <value>The page location.</value>
        public virtual Point PageLocation => _pageLocation;


        /// <summary>
        /// Gets or sets the size of the page.
        /// </summary>
        /// <value>The size of the page.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public virtual Size PageSize
        {
            get => _pageSize;
            set
            {
                _zoom = 1;
                _pageSize = value;

                Resized(); //Calculate
                Invalidate(); //Redraw
            }
        }

        /// <summary>
        /// The zoom
        /// </summary>
        private float _zoom = 1;

        /// <summary>
        /// Zooms the in.
        /// </summary>
        public virtual void ZoomIn()
        {
            ZoomIn(4f / 3f);
        }

        /// <summary>
        /// Zooms the in.
        /// </summary>
        /// <param name="factor">The factor.</param>
        public virtual void ZoomIn(float factor)
        {
            _zoom *= factor;
            _pageSize = Size.Round(new SizeF(PageSize.Width * factor, PageSize.Height * factor));

            Resized(); //Calculate
            Invalidate(); //Redraw
        }

        /// <summary>
        /// Zooms the out.
        /// </summary>
        public virtual void ZoomOut()
        {
            ZoomOut(3f / 4f);
        }

        /// <summary>
        /// Zooms the out.
        /// </summary>
        /// <param name="factor">The factor.</param>
        public virtual void ZoomOut(float factor)
        {
            _zoom *= factor;
            _pageSize = Size.Round(new SizeF(PageSize.Width * factor, PageSize.Height * factor));

            Resized(); //Calculate
            Invalidate(); //Redraw
        }

        /// <summary>
        /// Bounds of the client view, takes care of margins and scroll bars
        /// </summary>
        /// <value>The client bounds.</value>
        public virtual Rectangle ClientBounds => _clientBounds;

        /// <summary>
        /// Gets the client location.
        /// </summary>
        /// <value>The client location.</value>
        public virtual Point ClientLocation => _clientLocation;

        /// <summary>
        /// Gets or sets the height and width of the client area of the control.
        /// </summary>
        /// <value>The size of the client.</value>
        public new virtual Size ClientSize => _clientSize;

        /// <summary>
        /// Bounds of the view, takes care of the scrollbars
        /// </summary>
        /// <value>The view bounds.</value>
        public virtual Rectangle ViewBounds => _viewBounds;

        /// <summary>
        /// Gets the view location.
        /// </summary>
        /// <value>The view location.</value>
        public virtual Point ViewLocation => Point.Empty;

        /// <summary>
        /// Gets the size of the view.
        /// </summary>
        /// <value>The size of the view.</value>
        public virtual Size ViewSize => _viewSize;

        /// <summary>
        /// Gets the size of the scroll bar.
        /// </summary>
        /// <value>The size of the scroll bar.</value>
        public virtual Size ScrollBarSize => _scrollbarSize;

        /// <summary>
        /// Gets or sets the scroll position.
        /// </summary>
        /// <value>The scroll position.</value>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public virtual Point ScrollPosition
        {
            get
            {
                var pos = new Point(hsb.Value, vsb.Value);
                pos.Offset(-Margin.Left, -Margin.Top);
                return pos;
            }
            set
            {
                var pos = value;
                // The getter subtracts the margin; add it back so that setting what was read is a no-op.
                pos.Offset(Margin.Left, Margin.Top);
                //Greater equal to zero
                pos.X = Math.Max(0, pos.X);
                pos.Y = Math.Max(0, pos.Y);

                //Lower equal to hsb.Maximum
                hsb.Value = Math.Min(pos.X, hsb.Maximum);
                vsb.Value = Math.Min(pos.Y, vsb.Maximum);

                Resized();
                Invalidate();
            }
        }

        #endregion

        #region ScrollBar

        /// <summary>
        /// Handles the Scroll event of the hsb control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ScrollEventArgs"/> instance containing the event data.</param>
        private void hsb_Scroll(object sender, ScrollEventArgs e)
        {
            if (InvalidateScrollBarChanged)
            {
                RecalcPageLocation();
                Invalidate();
            }
        }

        /// <summary>
        /// Handles the Resize event of the vsb control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void vsb_Resize(object sender, EventArgs e)
        {
            _scrollbarSize = new Size(vsb.Width, hsb.Height);
            Resized();
            Invalidate();
        }

        /// <summary>
        /// Handles the Scroll event of the vScrollBar1 control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ScrollEventArgs"/> instance containing the event data.</param>
        private void vScrollBar1_Scroll(object sender, ScrollEventArgs e)
        {
            if (InvalidateScrollBarChanged)
            {
                RecalcPageLocation();
                Invalidate();
            }
        }

        #endregion
    }
}