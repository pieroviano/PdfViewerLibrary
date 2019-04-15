using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Model;

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    ///     A control with a combo-box like UI that allows the user to select a color
    ///     from a fixed color palette.
    /// </summary>
    /// <remarks>
    ///     This control simulates a combo-box style UI but drops down a <see cref="ColorPanel">ColorPanel</see>
    ///     to allow the user to select a color.
    /// </remarks>
    public class ColorPicker : UserControl
    {
        private const bool DefaultAutoSize = true;
        private const bool DefaultDisplayColor = true;
        private const bool DefaultDisplayColorName = false;
        private const BorderStyle DefaultBorderStyle = BorderStyle.FixedSingle;
        private static readonly Size DefaultBorderSize = SystemInformation.BorderSize;

        private readonly Size _padding = new Size(1, 2);

        /// <summary>
        ///     Required designer variable.
        /// </summary>
        // ReSharper disable once InconsistentNaming
        private readonly Container components = null;

        private bool _bDisplayColor = DefaultDisplayColor;
        private bool _bDisplayColorName = DefaultDisplayColorName;
        private Size _borderSize = DefaultBorderSize;

        private BorderStyle _borderStyle = DefaultBorderStyle;
        private ButtonState _buttonState = ButtonState.Normal;
        private Rectangle _comboButtonRectangle;
        private Color _panelColor = ColorPanel.DefaultColor;
        private ColorSet _panelColorSet = ColorPanel.DefaultColorSet;

        // The creation of the drop down panel is deferred until the user
        // click the button.  So we store properties locally and then apply them
        // to the panel after it's created.
        private ColorSortOrder _panelColorSortOrder = ColorPanel.DefaultColorSortOrder;
        private Size _panelColorWellSize = ColorPanel.DefaultColorWellSize;
        private int _panelColumns = ColorPanel.DefaultPreferredColumns;
        private Color[] _panelCustomColors = ColorPanel.DefaultCustomColors();
        private BorderStyle _panelPanelBorderStyle = ColorPanel.DefaultBorderStyle;
        private ColorPanelForm _popup;


        /// <summary>
        ///     Initializes a new instance of the ColorPicker class.
        /// </summary>
        /// <remarks>
        ///     The default constructor initializes all fields to their default values.
        /// </remarks>
        public ColorPicker()
        {
            // This call is required by the Windows.Forms Form Designer.
            InitializeComponent();

            Trace.WriteLine(string.Format("Selectable={0}", GetStyle(ControlStyles.Selectable)));
            Trace.WriteLine(string.Format("UserPaint={0}", GetStyle(ControlStyles.UserPaint)));
            Trace.WriteLine(string.Format("AllPaintingInWmPaint={0}", GetStyle(ControlStyles.AllPaintingInWmPaint)));
            Trace.WriteLine(string.Format("CacheText={0}", GetStyle(ControlStyles.CacheText)));
            Trace.WriteLine(string.Format("EnableNotifyMessage={0}", GetStyle(ControlStyles.EnableNotifyMessage)));
            Trace.WriteLine(string.Format("CanFocus={0}", CanFocus));
            Trace.WriteLine(string.Format("CanSelect={0}", CanSelect));
            Trace.WriteLine(string.Format("IsHandleCreated={0}", IsHandleCreated));

            SetStyle(ControlStyles.CacheText, true);
        }

        /// <summary>
        ///     Sets/gets the control's BorderStyle.
        /// </summary>
        [Browsable(true)]
        [Category("Appearance")]
        [Description("Indicates the border style of the picker control.")]
        [DefaultValue(DefaultBorderStyle)]
        public new BorderStyle BorderStyle
        {
            get => _borderStyle;
            set
            {
                var borderSize = new Size();

                switch (value)
                {
                    case BorderStyle.Fixed3D:
                        borderSize = SystemInformation.Border3DSize;
                        break;
                    case BorderStyle.FixedSingle:
                        borderSize = SystemInformation.BorderSize;
                        break;
                    case BorderStyle.None:
                        break;
                    default:
                        throw new InvalidEnumArgumentException(nameof(BorderStyle), (int) value, typeof(BorderStyle));
                }

                _borderStyle = value;
                _borderSize = borderSize;

                _comboButtonRectangle = new Rectangle();

                SetControlSize();
            }
        }

        /// <summary>
        ///     Set/get the drop down panel's border style.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(ColorPanel.DefaultBorderStyle)]
        [Description("Set/get the drop-down panel's border style.")]
        public BorderStyle PanelBorderStyle
        {
            get => _panelPanelBorderStyle;
            set
            {
                _panelPanelBorderStyle = value;
                if (null != _popup)
                {
                    _popup.PanelBorderStyle = value;
                }
            }
        }

        /// <summary>
        ///     Set/get the pick color.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [Description("Get/set the pick color.")]
        public Color Color
        {
            get => _panelColor;
            set
            {
                _panelColor = value;
                if (null != _popup)
                {
                    _popup.Color = value;
                }

                Refresh();
            }
        }

        /// <summary>
        ///     Set/get the set of colors displayed by the contained
        ///     <see cref="ColorPanel">ColorPanel</see> control.<br></br><br></br>
        ///     See <see cref="Model.ColorSet">ColorSet</see>.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(ColorPanel.DefaultColorSet)]
        [Description("Get/set the palette of colors to be displayed by the drop-down panel.")]
        public ColorSet ColorSet
        {
            get => _panelColorSet;
            set
            {
                _panelColorSet = value;
                if (null != _popup)
                {
                    _popup.ColorSet = value;
                }
            }
        }

        /// <summary>
        ///     Set/get the size of the color wells in the drop down palette.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [Description("Set/get the size of the color wells displayed in the drop-down color panel.")]
        public Size ColorWellSize
        {
            get => _panelColorWellSize;
            set
            {
                _panelColorWellSize = value;
                if (null != _popup)
                {
                    _popup.ColorWellSize = value;
                }
            }
        }

        /// <summary>
        ///     Set/get the order in which colors in the palette or the contained
        ///     <see cref="ColorPanel">ColorPanel</see> should be sorted.<br></br><br></br>
        ///     See <see cref="Model.ColorSortOrder">ColorSortOrder</see>.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(ColorPanel.DefaultColorSortOrder)]
        [Description("Get/set the order that the colors in the color palette are displayed.")]
        public ColorSortOrder ColorSortOrder
        {
            get => _panelColorSortOrder;
            set
            {
                _panelColorSortOrder = value;
                if (null != _popup)
                {
                    _popup.ColorSortOrder = value;
                }
            }
        }

        /// <summary>
        ///     Show/hide the selected color in the combo-box part of the control.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(DefaultDisplayColor)]
        [Description("Show/hide the selected color in the combo-box part of the control.")]
        public bool DisplayColor
        {
            get => _bDisplayColor;
            set
            {
                if (value != _bDisplayColor)
                {
                    _bDisplayColor = value;
                    Refresh();
                }
            }
        }

        /// <summary>
        ///     Show/hide the name of the selected color in the text part of the combo-box.<br></br>
        ///     Otherwise show the value of the Text property.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(DefaultDisplayColorName)]
        [Description("Show/hide the name of the selected color in the text part of the combo-box.")]
        public bool DisplayColorName
        {
            get => _bDisplayColorName;
            set
            {
                if (value != _bDisplayColorName)
                {
                    _bDisplayColorName = value;
                    Refresh();
                }
            }
        }

        /// <summary>
        ///     Set/get the autosize property.
        /// </summary>
        /// <remarks>
        ///     Setting AutoSize to <B>true</B>, fixes the controls height to
        ///     Font.Height + Border.Height + 4.
        /// </remarks>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(DefaultAutoSize)]
        [Description("If true, the height of the control is fixed and depends on the font.")]
        public new bool AutoSize { get; set; } = DefaultAutoSize;

        /// <summary>
        ///     The TextRefresh property is the same as the Text property.<br></br><br></br>
        ///     This property has been provided because there seems to be a
        ///     problem with UserControl.Text in Visual Studio beta 2,
        ///     whereby values set in the property tab are lost.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [Description("Set/get the text to be displayed.")]
        public string TextRefresh
        {
            get => Text;
            set
            {
                Text = value;
                Refresh();
            }
        }

        /// <summary>
        ///     Set/get the number of preferred columns in the drop-down color panel.<br></br><br></br>
        ///     If you set this value less than or equal to 0 the panel is set to the same width as the combo-box.<br></br>
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [DefaultValue(ColorPanel.DefaultPreferredColumns)]
        [Description(
            "Set/get the number of preferred columns in the drop-down panel.  If set to 0 then the panel will have the same width as the picker.")]
        public int Columns
        {
            get
            {
                if (null != _popup)
                {
                    return _popup.Columns;
                }

                return _panelColumns;
            }
            set
            {
                if (null != _popup)
                {
                    _popup.Columns = value;
                }
                else
                {
                    if (value <= 0)
                    {
                        _panelColumns = 0;
                    }
                    else
                    {
                        _panelColumns = value;
                    }
                }
            }
        }

        /// <summary>
        ///     Set/get the custom color palette to be displayed.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        [Description("Set/get the custom color palette.")]
        public Color[] CustomColors
        {
            get
            {
                if (null != _popup)
                {
                    return _popup.CustomColors;
                }

                return _panelCustomColors;
            }
            set
            {
                if (value == null || value.Length < 1)
                {
                    _panelCustomColors = new[] {Color.White};
                }
                else
                {
                    _panelCustomColors = value;
                }
            }
        }

        /// <summary>
        ///     The ColorChangedEvent event handler.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPicker")]
        public event EventHandler<ColorChangedEventArgs> ColorChanged;

        /// <summary>
        ///     Design time support to reset the TextRefresh property to it's default value.
        /// </summary>
        public void Reset_Text()
        {
            Text = "";
        }

        /// <summary>
        ///     Design time support to reset the Color property to it's default value.
        /// </summary>
        public void ResetColor()
        {
            Color = ColorPanel.DefaultColor;
        }

        /// <summary>
        ///     Design time support to reset the ColorWellSize property to it's default value.
        /// </summary>
        public void ResetColorWellSize()
        {
            ColorWellSize = ColorPanel.DefaultColorWellSize;
        }

        /// <summary>
        ///     Design time support to reset the CustomColors property to it's default value.
        /// </summary>
        public void ResetCustomColors()
        {
            CustomColors = ColorPanel.DefaultCustomColors();
        }

        /// <summary>
        ///     Design time support to indicate whether the TextRefresh property should be serialized?
        /// </summary>
        /// <returns></returns>
        public bool ShouldSerialize_Text()
        {
            return Text != "";
        }

        /// <summary>
        ///     Design time support to indicate whether the Color property should be serialized.
        /// </summary>
        /// <returns></returns>
        public bool ShouldSerializeColor()
        {
            return Color != ColorPanel.DefaultColor;
        }

        /// <summary>
        ///     Design time support to indicate whether the ColorWellSize property should be serialized.
        /// </summary>
        /// <returns></returns>
        public bool ShouldSerializeColorWellSize()
        {
            return ColorWellSize != ColorPanel.DefaultColorWellSize;
        }

        /// <summary>
        ///     Design time support to indicate whether the CustomColors property should be serialized.
        /// </summary>
        /// <returns></returns>
        public bool ShouldSerializeCustomColors()
        {
            return ColorPanel.ShouldSerializeCustomColors(CustomColors);
        }

        /// <summary>
        ///     Display the ColorPicker's drop down palette.
        /// </summary>
        public void ShowDropdown()
        {
            var p = new Point(Left, Bottom);
            var q = Parent.PointToScreen(p);

            if (null == _popup)
            {
                _popup = new ColorPanelForm();

                _popup.Top = q.Y;
                _popup.Left = q.X;

                _popup.ColorSet = _panelColorSet;
                _popup.ColorSortOrder = _panelColorSortOrder;
                _popup.ColorWellSize = _panelColorWellSize;
                _popup.PanelBorderStyle = _panelPanelBorderStyle;
                _popup.Columns = _panelColumns;
                _popup.CustomColors = _panelCustomColors;

                // set color after colorSet since changing the colorSet
                // resets the color to black
                _popup.Color = _panelColor;

                if (_panelColumns <= 0)
                {
                    Trace.WriteLine(string.Format("Setting '{0}' width = {1}", _popup.Name, Width));
                    _popup.ParentWidth = Width;
                }
            }

            if (DialogResult.OK == _popup.ShowDialog(this))
            {
                _panelColor = _popup.Color;
                OnColorChanged(new ColorChangedEventArgs(_panelColor));
            }

            _popup.Dispose();
            _popup = null;
        }

        /// <summary>
        ///     Overloaded. Releases the resources used by the Component.
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null)
                {
                    components.Dispose();
                }
            }

            base.Dispose(disposing);

            if (null != _popup)
            {
                _popup.Dispose();
                _popup = null;
            }
        }

        /// <summary>
        ///     Overrides IsInputKey.<br></br><br></br>
        ///     This allows the control to tell the base class that the keys
        ///     Keys.Down or Keys.Down + Keys.Alt should cause the OnKeyDown event.
        /// </summary>
        /// <param name="keyData">One of the <c>System.Windows.Forms.Keys</c> values</param>
        /// <returns>
        ///     <B>true</B> if keyData is one of
        ///     Keys.Down or Keys.Down+Keys.Alt.  Otherwise <B>false</B>.
        /// </returns>
        protected override bool IsInputKey(Keys keyData)
        {
            var bIsInputKey = true;

            if (keyData == Keys.Down || keyData == (Keys.Down | Keys.Alt))
            {
                ShowDropdown();
            }
            else
            {
                bIsInputKey = base.IsInputKey(keyData);
            }

            return bIsInputKey;
        }

        /// <summary>
        ///     Raises the ColorChanged event.
        /// </summary>
        /// <param name="e"></param>
        protected virtual void OnColorChanged(ColorChangedEventArgs e)
        {
            if (null != ColorChanged)
            {
                ColorChanged(this, e);
            }

            Refresh();
        }

        /// <summary>
        ///     Overrides OnEnabledChanged so the control can redraw itself
        ///     enabled/disabled.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);

            _buttonState = Enabled ? ButtonState.Normal : ButtonState.Inactive;

            Refresh();
        }

        /// <summary>
        ///     Overrides OnFontChanged so the control can resize/redraw itself appropriately.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnFontChanged(EventArgs e)
        {
            SetControlSize();
            Refresh();
        }


        /// <summary>
        ///     Overrides OnGotFocus so the control can be redrawn with the focus.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);

            Refresh();
        }


        /// <summary>
        ///     Overrides OnLostFocus so the control can be redrawn without the focus.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);

            Refresh();
        }

        /// <summary>
        ///     Overrides OnMouseDown.
        /// </summary>
        /// <remarks>
        ///     Checks if the MouseDown event occured on the combo button.  If
        ///     so the control is redrawn in the pushed state.
        /// </remarks>
        /// <param name="e"></param>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (MouseOnComboButton(e) && Enabled)
            {
                _buttonState = ButtonState.Pushed;

                Invalidate(GetComboButtonRectangle(), false);
                Update();
            }
        }

        /// <summary>
        ///     Overrides OnMouseUp.
        /// </summary>
        /// <remarks>
        ///     When the user releases the mouse over the combo button after having pressed it, the
        ///     contained <see cref="ColorPanel">ColorPanel</see> is displayed.
        /// </remarks>
        /// <param name="e"></param>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (_buttonState == ButtonState.Pushed)
            {
                _buttonState = ButtonState.Normal;

                Invalidate(GetComboButtonRectangle(), false);
                Update();

                if (MouseOnComboButton(e))
                {
                    ShowDropdown();
                }
            }
        }


        /// <summary>
        ///     Overrides OnPaint so the control can be drawn.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnPaint(PaintEventArgs e)
        {
            switch (_borderStyle)
            {
                case BorderStyle.Fixed3D:
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Sunken, Border3DSide.All);
                    break;
                case BorderStyle.FixedSingle:
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Flat, Border3DSide.All);
                    break;
            }

            // fill rectangle with window color or control color if disabled
            var colorBackground = Enabled ? KnownColor.Window : KnownColor.Control;
            var br = new SolidBrush(Color.FromKnownColor(colorBackground));

            var r = ClientRectangle;
            r.Inflate(-_borderSize.Width, -_borderSize.Height);
            e.Graphics.FillRectangle(br, r);

            if (Focused && Enabled)
            {
                // add focus rectangle
                var rh = new Rectangle(r.Location, new Size(r.Width - GetComboButtonRectangle().Width, r.Height));
                rh.Inflate(-1, -1);
                br.Color = Color.FromKnownColor(KnownColor.Highlight);
                e.Graphics.FillRectangle(br, rh);
            }

            // draw rectangle of pick color
            Point textP;

            if (_bDisplayColor)
            {
                // draw a rectangle of the chosen color
                br.Color = _panelColor;
                var r1 = r;
                r1.Width = 30;
                r1.Inflate(-2, -2);

                ControlPaint.DrawBorder3D(e.Graphics, r1, Border3DStyle.Flat, Border3DSide.All);
                r1.Inflate(-1, -1);
                e.Graphics.FillRectangle(br, r1);

                textP = new Point(r1.Right + _padding.Width, (ClientRectangle.Height - Font.Height) / 2);
            }
            else
            {
                textP = new Point(r.Left + _padding.Width, (ClientRectangle.Height - Font.Height) / 2);
            }

            // draw text in fore color or control dark if disabled
            br.Color =
                Enabled
                    ? (Focused ? Color.FromKnownColor(KnownColor.HighlightText) : ForeColor)
                    : Color.FromKnownColor(KnownColor.ControlDark);

            var text = _bDisplayColorName ? _panelColor.Name : Text;

            e.Graphics.DrawString(text, Font, br, textP);

            // draw combo button
            ControlPaint.DrawComboButton(e.Graphics, GetComboButtonRectangle(), _buttonState);

            // clean up brushes
            br.Dispose();

            base.OnPaint(e);
        }

        /// <summary>
        ///     Overrides OnPaintBackground.  Since the whole of the control is drawn
        ///     in OnPaint, OnPaintBackground is overridden to do nothing.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // no need to paint background
        }

        /// <summary>
        ///     Override OnResize.
        /// </summary>
        /// <remarks>
        ///     OnResize is overridden in order to autosize the control.<br></br><br></br>
        ///     The control's width may be set freely but if the AutoSize property is set to <b>true</b>
        ///     the control's height is fixed to Font.Height + Border.Height + 4.
        /// </remarks>
        /// <param name="e"></param>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            SetControlSize();
        }

        private Rectangle GetComboButtonRectangle()
        {
            if (_comboButtonRectangle.IsEmpty)
            {
                var comboButtonHeight = ClientRectangle.Height - _borderSize.Height * 2;
                var comboButtonWidth = SystemInformation.VerticalScrollBarWidth;

                _comboButtonRectangle = new Rectangle(
                    ClientRectangle.Right - comboButtonWidth - _borderSize.Width,
                    ClientRectangle.Top + _borderSize.Height,
                    comboButtonWidth,
                    comboButtonHeight);
            }

            return _comboButtonRectangle;
        }

        #region Component Designer generated code

        /// <summary>
        ///     Required method for Designer support - do not modify
        ///     the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            // 
            // ColorPicker
            // 
            this.Name = "ColorPicker";
            this.Size = new System.Drawing.Size(184, 32);
        }

        #endregion

        private bool MouseOnComboButton(MouseEventArgs e)
        {
            if (MouseButtons.Left == e.Button)
            {
                return GetComboButtonRectangle().Contains(e.X, e.Y);
            }

            return false;
        }

        private void SetControlSize()
        {
            if (AutoSize)
            {
                var h = FontHeight + 2 * _padding.Height + 2 * _borderSize.Height;
                var w = Width;

                if (w < SystemInformation.VerticalScrollBarWidth + _borderSize.Width * 2)
                {
                    w = SystemInformation.VerticalScrollBarWidth + _borderSize.Width * 2;
                }

                ClientSize = new Size(w, h);

                if (null != _popup)
                {
                    _popup.ParentWidth = w;
                }
            }

            _comboButtonRectangle = new Rectangle();

            Refresh();
        }
    }
}