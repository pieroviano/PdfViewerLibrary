// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Philip Lee (pl@pjl.nildram.co.uk)
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="ColorPanel.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;
using System.Collections;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls.Model;
using PdfViewerLibrary.ColorControls.Utility;

// ReSharper disable UnusedVariable
// ReSharper disable ImpureMethodCallOnReadonlyValueField

namespace PdfViewerLibrary.ColorControls
{
    /// <summary>
    /// A control that allows the selection of a color
    /// from a fixed color palette.
    /// Implements the <see cref="System.Windows.Forms.UserControl" />
    /// </summary>
    /// <seealso cref="System.Windows.Forms.UserControl" />
    /// <remarks>The color panel displays a grid of colors.  These colors are either derived from the
    /// System.Drawing.KnownColor enumeration, or supplied by the user using the <c>CustomColor</c> property.
    /// <br></br><br></br>
    /// The set of colors displayed is controlled by the <see cref="Model.ColorSet">ColorSet</see> property.</remarks>
    public class ColorPanel : UserControl
    {
        // defaults
        /// <summary>
        /// The default color sort order
        /// </summary>
        internal const ColorSortOrder DefaultColorSortOrder = ColorSortOrder.Distance;
        /// <summary>
        /// The default color set
        /// </summary>
        internal const ColorSet DefaultColorSet = ColorSet.Web;
        /// <summary>
        /// The default border style
        /// </summary>
        internal const BorderStyle DefaultBorderStyle = BorderStyle.FixedSingle;
        /// <summary>
        /// The default preferred columns
        /// </summary>
        internal const int DefaultPreferredColumns = 0;
        /// <summary>
        /// The default color well size
        /// </summary>
        internal static readonly Size DefaultColorWellSize = new Size(16, 16);
        /// <summary>
        /// The default color
        /// </summary>
        internal static readonly Color DefaultColor = Color.Black;

        /// <summary>
        /// The border size
        /// </summary>
        private Size _borderSize = new Size(1, 1);
        /// <summary>
        /// The border style
        /// </summary>
        private BorderStyle _borderStyle = DefaultBorderStyle;
        /// <summary>
        /// The color set
        /// </summary>
        private ColorSet _colorSet = DefaultColorSet;
        /// <summary>
        /// The color sort order
        /// </summary>
        private ColorSortOrder _colorSortOrder = DefaultColorSortOrder;
        /// <summary>
        /// The color wells
        /// </summary>
        private ColorWellInfo[] _colorWells;
        /// <summary>
        /// The color well size
        /// </summary>
        private Size _colorWellSize = DefaultColorWellSize;

        /// <summary>
        /// The columns
        /// </summary>
        private int _columns;
        /// <summary>
        /// The current color
        /// </summary>
        private ColorWellInfo _currentColor;
        /// <summary>
        /// The custom colors
        /// </summary>
        private Color[] _customColors;
        /// <summary>
        /// The last mouse position
        /// </summary>
        private Point _lastMousePosition;
        /// <summary>
        /// The pick color
        /// </summary>
        private ColorWellInfo _pickColor;
        /// <summary>
        /// The preferred columns
        /// </summary>
        private int _preferredColumns = DefaultPreferredColumns;
        /// <summary>
        /// The rows
        /// </summary>
        private int _rows;

        /// <summary>
        /// The tool tip
        /// </summary>
        private ToolTip _toolTip;
        /// <summary>
        /// The components
        /// </summary>
        private IContainer components;

        /// <summary>
        /// Initializes a new instance of the ColorPanel class.
        /// </summary>
        /// <remarks>The default constructor initializes all fields to their default values.</remarks>
        public ColorPanel()
        {
            _colorWells = ColorWellInfo.GetColorWells(_colorSet, _colorSortOrder);

            ResetCustomColors();

            // This call is required by the Windows.Forms Form Designer.
            InitializeComponent();

            UpdateBorderSize();

            AutoSizePanel();
        }

        /// <summary>
        /// Set/get the controls border style.
        /// </summary>
        /// <value>The border style.</value>
        [Browsable(true)]
        [Category("Appearance")]
        [DefaultValue(DefaultBorderStyle)]
        [Description("Indicates the color panel's border style.")]
        public new BorderStyle BorderStyle
        {
            get => _borderStyle;
            set
            {
                ColorUtility.CheckValidEnumValue("BorderStyle", value, typeof(BorderStyle));

                if (_borderStyle != value)
                {
                    _borderStyle = value;

                    UpdateBorderSize();

                    AutoSizePanel();
                }
            }
        }

        /// <summary>
        /// Set/get the pick Color.
        /// </summary>
        /// <value>The color.</value>
        [Browsable(true)]
        [Category("ColorPanel")]
        [Description("Get/set the pick color.")]
        public Color Color
        {
            get
            {
                if (_pickColor != null)
                {
                    return _pickColor.Color;
                }

                return DefaultColor;
            }
            set
            {
                if (_pickColor != null && _pickColor.Color != value || _pickColor == null)
                {
                    UpdatePickColor(value);

                    Refresh();
                }
            }
        }

        /// <summary>
        /// Set/get the set of colors displayed by the control.<br></br><br></br>
        /// See <see cref="Model.ColorSet">ColorSet</see>.
        /// </summary>
        /// <value>The color set.</value>
        [Browsable(true)]
        [Category("ColorPanel")]
        [DefaultValue(DefaultColorSet)]
        [Description("Get/set the palette of colors to be displayed.")]
        public ColorSet ColorSet
        {
            get => _colorSet;
            set
            {
                ColorUtility.CheckValidEnumValue("ColorSet", value, typeof(ColorSet));

                Trace.WriteLine(string.Format("Set colorSet={0}, current value={1}", value, _colorSet));

                if (value != _colorSet)
                {
                    Trace.WriteLine(string.Format("Set ColorSet {0}", value));

                    if (value == ColorSet.Custom)
                    {
                        _colorWells = ColorWellInfo.GetCustomColorWells(_customColors, _colorSortOrder);
                    }
                    else
                    {
                        _colorWells = ColorWellInfo.GetColorWells(value, _colorSortOrder);
                    }

                    _colorSet = value;

                    UpdatePickColor();

                    FireColorChanged();

                    AutoSizePanel();
                }
            }
        }

        /// <summary>
        /// Set/get the size of the color wells.
        /// </summary>
        /// <value>The size of the color well.</value>
        /// <exception cref="System.ArgumentOutOfRangeException">ColorWellSize</exception>
        [Browsable(true)]
        [Category("ColorPanel")]
        [Description("Set/get the size of the color wells displayed in the color panel.")]
        public Size ColorWellSize
        {
            get => _colorWellSize;
            set
            {
                if (value.Height > SystemInformation.Border3DSize.Height * 2 + 2 &&
                    value.Width > SystemInformation.Border3DSize.Width * 2 + 2)
                {
                    if (value != ColorWellSize)
                    {
                        Trace.WriteLine(string.Format("Set ColorWellSize {0}", value));

                        _colorWellSize = value;

                        AutoSizePanel();
                    }
                }
                else
                {
                    var min = new Size(
                        SystemInformation.Border3DSize.Height * 2 + 2,
                        SystemInformation.Border3DSize.Width * 2 + 2);

                    var msg = string.Format("The color well size must be at least {0}.", min);

                    throw new ArgumentOutOfRangeException(nameof(ColorWellSize), value, msg);
                }
            }
        }

        /// <summary>
        /// Set/get the order in which colors in the palette should be sorted.<br></br><br></br>
        /// See <see cref="Model.ColorSortOrder">ColorSortOrder</see>.
        /// </summary>
        /// <value>The color sort order.</value>
        [Browsable(true)]
        [Category("ColorPanel")]
        [DefaultValue(DefaultColorSortOrder)]
        [Description("Get/set the order that the colors in the color palette are displayed.")]
        public ColorSortOrder ColorSortOrder
        {
            get => _colorSortOrder;
            set
            {
                ColorUtility.CheckValidEnumValue("ColorSortOrder", value, typeof(ColorSortOrder));

                if (value != _colorSortOrder)
                {
                    Trace.WriteLine(string.Format("Set ColorSortOrder {0}", value));

                    ColorWellInfo.SortColorWells(_colorWells, value);
                    LayoutColorWells();
                    _colorSortOrder = value;

                    Refresh();
                }
            }
        }

        /// <summary>
        /// Set/get the number of preferred columns.<br></br><br></br>
        /// If you set this value less than or equal to 0, you may resize the control.<br></br>
        /// If you set this greater that 0 the control will have a fixed width
        /// of 'Columns' unless
        /// there are fewer colors than 'Columns' in the palette in which case it will display all colors in
        /// a single row.
        /// </summary>
        /// <value>The columns.</value>
        [Browsable(true)]
        [Category("ColorPanel")]
        [DefaultValue(DefaultPreferredColumns)]
        [Description("Set/get the number of preferred columns.  If set to 0 the control can be manually resized.")]
        public int Columns
        {
            get => _preferredColumns;
            set
            {
                if (value > 0)
                {
                    if (value <= _colorWells.Length)
                    {
                        _preferredColumns = value;
                    }
                    else
                    {
                        _preferredColumns = _colorWells.Length;
                    }
                }
                else
                {
                    _preferredColumns = 0;
                }

                AutoSizePanel();
            }
        }

        /// <summary>
        /// Set/get the custom color palette to be displayed.
        /// </summary>
        /// <value>The custom colors.</value>
        [Browsable(true)]
        [Category("ColorPanel")]
        [Description("Set/get the custom color palette.")]
        public Color[] CustomColors
        {
            get => _customColors;
            set
            {
                if (value == null || value.Length < 1)
                {
                    value = new[] {Color.White};
                }

                _customColors = value;

                if (_colorSet == ColorSet.Custom)
                {
                    // apply custom colors
                    _colorWells = ColorWellInfo.GetCustomColorWells(_customColors, _colorSortOrder);

                    UpdatePickColor();

                    LayoutColorWells();
                    AutoSizePanel();
                }
            }
        }

        /// <summary>
        /// The ColorChangedEvent event handler.
        /// </summary>
        [Browsable(true)]
        [Category("ColorPanel")]
        public event EventHandler<ColorChangedEventArgs> ColorChanged;

        /// <summary>
        /// Design time support to reset the Color property to it's default value.
        /// </summary>
        public void ResetColor()
        {
            Color = DefaultColor;
        }

        /// <summary>
        /// Design time support to reset the ColorWellSize property to it's default value.
        /// </summary>
        public void ResetColorWellSize()
        {
            ColorWellSize = DefaultColorWellSize;
        }

        /// <summary>
        /// Design time support to reset the CustomColors property to it's default value.
        /// </summary>
        public void ResetCustomColors()
        {
            CustomColors = DefaultCustomColors();
        }

        /// <summary>
        /// Design time support to indicate whether the Color property should be serialized.
        /// </summary>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool ShouldSerializeColor()
        {
            if (_pickColor != null)
            {
                return _pickColor.Color != DefaultColor;
            }

            return false;
        }

        /// <summary>
        /// Design time support to indicate whether the ColorWellSize property should be serialized.
        /// </summary>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool ShouldSerializeColorWellSize()
        {
            return _colorWellSize != DefaultColorWellSize;
        }

        /// <summary>
        /// Design time support to indicate whether the CustomColors property should be serialized.
        /// </summary>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool ShouldSerializeCustomColors()
        {
            return ShouldSerializeCustomColors(_customColors);
        }

        /// <summary>
        /// This method is called internally to set the control's size.<br></br>
        /// If the Columns property is 0 then the control fixes it's width to the
        /// nearest number of columns that fit into the value returned by GetPreferredWidth.<br></br>
        /// If the Columns property is greater than 0 then the control will display that many columns.
        /// </summary>
        protected void AutoSizePanel()
        {
            if (_preferredColumns <= 0)
            {
                var preferredWidth = GetPreferredWidth();

                var w = preferredWidth - _borderSize.Width * 2;
                var remw = w % _colorWellSize.Width;
                _columns = w / _colorWellSize.Width;
                _rows = _colorWells.Length / _columns + (_colorWells.Length % _columns != 0 ? 1 : 0);
                var h = _rows * _colorWellSize.Height + _borderSize.Height * 2;

                if (remw != 0 || h != Size.Height)
                {
                    w = preferredWidth - remw;

                    ClientSize = new Size(w, h);
                }

                LayoutColorWells();
                Refresh();
            }
            else
            {
                var preferred = _preferredColumns;

                // if there are less color wells than the number of preferredColumns
                // then use the number of color wells
                if (_colorWells.Length < _preferredColumns)
                {
                    preferred = _colorWells.Length;
                }

                _columns = preferred;
                var w = preferred * _colorWellSize.Width + _borderSize.Width * 2;

                _rows = _colorWells.Length / _columns + (_colorWells.Length % _columns != 0 ? 1 : 0);
                var h = _rows * _colorWellSize.Height + _borderSize.Height * 2;

                ClientSize = new Size(w, h);

                LayoutColorWells();
                Refresh();
            }
        }

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing"><see langword="true" /> to release both managed and unmanaged resources; <see langword="false" /> to release only unmanaged resources.</param>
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
        }

        /// <summary>
        /// When the ColorPanel is being resized GetPreferredWidth is called to
        /// determine the preferred width.
        /// For ColorPanel the preferred width is the control's default Width, i.e the control may be resized.
        /// <br></br>
        /// Derived classes, such as ColorPanelWithCapture may override this.
        /// </summary>
        /// <returns>System.Int32.</returns>
        protected virtual int GetPreferredWidth()
        {
            return Size.Width;
        }

        /// <summary>
        /// Overrides IsInputKey.<br></br><br></br>
        /// This allows the control to tell the base class that the keys
        /// Keys.Left, Keys.Right, Keys.Up and Keys.Down should cause the OnKeyDown event.
        /// </summary>
        /// <param name="keyData">One of the <c>System.Windows.Forms.Keys</c> values</param>
        /// <returns><B>true</B> if keyData is one of
        /// Keys.Left, Keys.Right, Keys.Up and Keys.Down.  Otherwise <B>false</B>.</returns>
        protected override bool IsInputKey(Keys keyData)
        {
            var bIsInputKey = true;

            switch (keyData)
            {
                case Keys.Left:
                    break;
                case Keys.Right:
                    break;
                case Keys.Down:
                    break;
                case Keys.Up:
                    break;
                default:
                    bIsInputKey = base.IsInputKey(keyData);
                    break;
            }

            return bIsInputKey;
        }

        /// <summary>
        /// Overrides the OnClick event in order to detect user color selection.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);

            if (null != _currentColor)
            {
                // invalidate previous pick color
                if (null != _pickColor)
                {
                    Invalidate(_pickColor.ColorPosition);
                }

                // set new pick color
                _pickColor = _currentColor;

                // invalidate new pick color
                Invalidate(_pickColor.ColorPosition);

                FireColorChanged();

                //Update();
            }
        }

        /// <summary>
        /// Raises the ColorChanged event.
        /// </summary>
        /// <param name="e">A ColorChangedEventArgs contains the event data.</param>
        protected virtual void OnColorChanged(ColorChangedEventArgs e)
        {
            if (null != ColorChanged)
            {
                ColorChanged(this, e);
            }
        }

        /// <summary>
        /// Overrides OnEnabledChanged so the control can redraw itself
        /// enabled/disabled.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnEnabledChanged(System.EventArgs e)
        {
            Refresh();
        }

        /// <summary>
        /// Overrides OnGotFocus so the control can be redrawn with the focus.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnGotFocus(System.EventArgs e)
        {
            base.OnGotFocus(e);

            Refresh();
        }

        /// <summary>
        /// Overrides OnKeyDown so that a color may be selected using the keyboard.<br></br><br></br>
        /// Use the keys - Left, Right, Up, Down and Enter.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.KeyEventArgs" /> that contains the event data.</param>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (!Enabled)
            {
                return;
            }

            var index = IndexFromColorWell(null != _currentColor ? _currentColor : _pickColor);

            switch (e.KeyCode)
            {
                case Keys.Enter:
                    if (null != _currentColor)
                    {
                        var oldColor = _pickColor;

                        _pickColor = _currentColor;
                        FireColorChanged();

                        Invalidate(oldColor.ColorPosition);
                        Invalidate(_currentColor.ColorPosition);

                        Update();
                    }

                    break;
                case Keys.Left:
                    if (index < 0)
                    {
                        ChangeColor(_colorWells[_colorWells.Length - 1]);
                    }
                    else
                    {
                        MoveColumn(index, false);
                    }

                    break;
                case Keys.Right:
                    if (index < 0 || index > _colorWells.Length - 1)
                    {
                        ChangeColor(_colorWells[0]);
                    }
                    else
                    {
                        MoveColumn(index, true);
                    }

                    break;
                case Keys.Down:
                    if (index < 0)
                    {
                        ChangeColor(_colorWells[0]);
                    }
                    else
                    {
                        MoveRow(index, true);
                    }

                    break;
                case Keys.Up:
                    if (index < 0)
                    {
                        ChangeColor(_colorWells[_colorWells.Length - 1]);
                    }
                    else
                    {
                        MoveRow(index, false);
                    }

                    break;
            }
        }

        /// <summary>
        /// Overrides OnLostFocus so the control can be redrawn without the focus.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);

            Refresh();
        }

        /// <summary>
        /// Overrides OnMouseLeave in order to detect when the mouse
        /// has left the control.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (!Enabled)
            {
                return;
            }

            var invalidColor = _currentColor;
            _currentColor = null;

            if (null != invalidColor)
            {
                Invalidate(invalidColor.ColorPosition);
                Update();
            }
        }

        /// <summary>
        /// Overrides the OnMouseMove event in order to track mouse movement.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.MouseEventArgs" /> that contains the event data.</param>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (!Enabled)
            {
                return;
            }

            var mousePosition = new Point(e.X, e.Y);

            // Invalidation causes an OnMouseMove event - filter it out so it doesn't
            // interfere with keyboard control
            if (ClientRectangle.Contains(mousePosition) && _lastMousePosition != mousePosition)
            {
                _lastMousePosition = mousePosition;

                var newColor = ColorWellFromPoint(e.X, e.Y);

                ChangeColor(newColor);
            }
        }


        /// <summary>
        /// Overrides OnPaint so the control can be drawn.
        /// </summary>
        /// <param name="e">A <see cref="T:System.Windows.Forms.PaintEventArgs" /> that contains the event data.</param>
        protected override void OnPaint(PaintEventArgs e)
        {
            foreach (var c in _colorWells)
            {
                c.DrawColorWell(e.Graphics, Enabled, c == _currentColor, c == _pickColor);
            }

            // draw a border (or not)
            switch (_borderStyle)
            {
                case BorderStyle.Fixed3D:
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Sunken);
                    break;
                case BorderStyle.FixedSingle:
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Flat);
                    break;
            }

            if (Focused && Enabled)
            {
                var r = ClientRectangle;
                r.Inflate(-_borderSize.Width + 1, -_borderSize.Height + 1);
                ControlPaint.DrawFocusRectangle(e.Graphics, r);
            }

            // call base.OnPaint last so clients can paint over the control if required
            base.OnPaint(e);
        }

        /// <summary>
        /// Overrides OnResize so the control can be auto-sized.
        /// </summary>
        /// <param name="e">An <see cref="T:System.EventArgs" /> that contains the event data.</param>
        /// <remarks>The control auto-sizes.  It first fixes the width to the nearest
        /// whole multiple of the color well width, and then fixes the height to
        /// the nearest whole multiple of the color well height.</remarks>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            AutoSizePanel();
        }

        /// <summary>
        /// Override OnSystemColorsChanged to that the System color palette
        /// can be updated when a user modifies the system colors.
        /// </summary>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);

            if (_colorSet == ColorSet.System)
            {
                // generate new set of system colors
                _colorWells = ColorWellInfo.GetColorWells(_colorSet, _colorSortOrder);
                LayoutColorWells();

                UpdatePickColor();

                FireColorChanged();

                Refresh();
            }
        }

        /// <summary>
        /// Helper for ColorPicker/ColorPanel
        /// </summary>
        /// <returns>Color[].</returns>
        internal static Color[] DefaultCustomColors()
        {
            return new[]
            {
                Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White
            };
        }

        /// <summary>
        /// Helper for ColorPicker/ColorPanel
        /// </summary>
        /// <param name="customColors">The custom colors.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        internal static bool ShouldSerializeCustomColors(Color[] customColors)
        {
            var bShouldSerialize = customColors.Length != 32;

            if (!bShouldSerialize)
            {
                foreach (var c in customColors)
                {
                    if (c != Color.White)
                    {
                        bShouldSerialize = true;
                        break;
                    }
                }
            }

            return bShouldSerialize;
        }

        /// <summary>
        /// Change the color currently selected.  Does not cause
        /// a ColorChanged event.
        /// </summary>
        /// <param name="newColor">The new color.</param>
        private void ChangeColor(ColorWellInfo newColor)
        {
            if (newColor != _currentColor)
            {
                if (null != _currentColor)
                {
                    Invalidate(_currentColor.ColorPosition);
                }

                _currentColor = newColor;

                if (null != _currentColor)
                {
                    Invalidate(_currentColor.ColorPosition);

                    _toolTip.SetToolTip(this, _currentColor.Color.Name);
                }
                else
                {
                    _toolTip.SetToolTip(this, "");
                }

                Update();
            }
        }

        /// <summary>
        /// Get the first color well with the specified color.
        /// There may be multiple color wells with the same color for custom color palettes.
        /// Note that Color.White != Color.Window even when Color.Window is white!
        /// </summary>
        /// <param name="col">The col.</param>
        /// <returns>ColorWellInfo.</returns>
        private ColorWellInfo ColorWellFromColor(Color col)
        {
            foreach (var c in _colorWells)
            {
                if (c.Color == col)
                {
                    return c;
                }
            }

            return null;
        }

        /// <summary>
        /// Get the color well at the specified point.
        /// </summary>
        /// <param name="x">The x.</param>
        /// <param name="y">The y.</param>
        /// <returns>ColorWellInfo.</returns>
        private ColorWellInfo ColorWellFromPoint(int x, int y)
        {
            var w = ClientRectangle.Width;
            var h = ClientRectangle.Height;

            // could be optimized
            foreach (var c in _colorWells)
            {
                if (c.ColorPosition.Contains(x, y))
                {
                    return c;
                }
            }

            return null;
        }

        /// <summary>
        /// Fires the color changed.
        /// </summary>
        private void FireColorChanged()
        {
            if (null != _pickColor)
            {
                OnColorChanged(new ColorChangedEventArgs(_pickColor.Color));
            }
        }

        /// <summary>
        /// Get the sorted index of the color well (not the original index).
        /// </summary>
        /// <param name="col">The col.</param>
        /// <returns>System.Int32.</returns>
        private int IndexFromColorWell(ColorWellInfo col)
        {
            var numColorWells = _colorWells.Length;

            var index = -1;

            for (var i = 0; i < numColorWells; i++)
            {
                if (_colorWells[i] == col)
                {
                    index = i;
                }
            }

            return index;
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this._toolTip = new System.Windows.Forms.ToolTip(this.components);
            this.SuspendLayout();
            // 
            // toolTip
            // 
            this._toolTip.AutomaticDelay = 0;
            // 
            // ColorPanel
            // 
            this.Name = "ColorPanel";
            this.Size = new System.Drawing.Size(177, 228);
            this._toolTip.SetToolTip(this, "color");
            this.ResumeLayout(false);
        }

        #endregion

        /// <summary>
        /// Layout the color wells in the available space.
        /// </summary>
        private void LayoutColorWells()
        {
            var x = _borderSize.Width;
            var y = _borderSize.Height;

            foreach (var c in _colorWells)
            {
                c.ColorPosition = new Rectangle(x, y, _colorWellSize.Width, _colorWellSize.Height);

                x += _colorWellSize.Width;

                if (x + _colorWellSize.Width > ClientRectangle.Width)
                {
                    y += _colorWellSize.Height;
                    x = _borderSize.Width;
                }
            }
        }

        /// <summary>
        /// Moves the column.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="bNext">if set to <c>true</c> [b next].</param>
        private void MoveColumn(int index, bool bNext)
        {
            var numColors = _colorWells.Length;

            var r = index / _columns;
            var c = index - r * _columns;

            int nextIndex;

            if (bNext)
            {
                c++;
                if (c >= _columns)
                {
                    c = 0;
                }

                nextIndex = r * _columns + c;

                if (nextIndex >= numColors)
                {
                    nextIndex = r * _columns;
                }
            }
            else
            {
                c--;

                if (c < 0)
                {
                    c = _columns - 1;
                }

                nextIndex = r * _columns + c;

                if (nextIndex >= numColors)
                {
                    nextIndex = numColors - 1;
                }
            }

            ChangeColor(_colorWells[nextIndex]);
        }

        /// <summary>
        /// Moves the row.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="bNext">if set to <c>true</c> [b next].</param>
        private void MoveRow(int index, bool bNext)
        {
            var numColors = _colorWells.Length;

            var r = index / _columns;
            var c = index - r * _columns;

            int nextIndex;

            if (bNext)
            {
                r++;
                if (r >= _rows)
                {
                    r = 0;
                }

                nextIndex = r * _columns + c;

                if (nextIndex >= numColors)
                {
                    nextIndex = c;
                }
            }
            else
            {
                r--;

                if (r < 0)
                {
                    r = _rows - 1;
                }

                nextIndex = r * _columns + c;

                if (nextIndex >= numColors)
                {
                    nextIndex = (r - 1) * _columns + c;
                }
            }

            ChangeColor(_colorWells[nextIndex]);
        }

        /// <summary>
        /// Update the border size values based on the current border style.
        /// </summary>
        private void UpdateBorderSize()
        {
            var bs = new Size();

            switch (_borderStyle)
            {
                case BorderStyle.Fixed3D:
                    bs = SystemInformation.Border3DSize;
                    break;
                case BorderStyle.FixedSingle:
                    bs = SystemInformation.BorderSize;
                    break;
                case BorderStyle.None:
                    break;
            }

            // increase border size by 1,1 to accomodate focus rectangle
            bs.Width++;
            bs.Height++;

            _borderSize = bs;
        }

        /// <summary>
        /// Updates the color of the pick.
        /// </summary>
        private void UpdatePickColor()
        {
            if (_pickColor != null)
            {
                UpdatePickColor(_pickColor.Color);
            }
            else
            {
                UpdatePickColor(DefaultColor);
            }
        }

        /// <summary>
        /// Updates the color of the pick.
        /// </summary>
        /// <param name="c">The c.</param>
        private void UpdatePickColor(Color c)
        {
            _pickColor = ColorWellFromColor(c);

            // if not found then try to find the default color
            if (null == _pickColor)
            {
                _pickColor = ColorWellFromColor(DefaultColor);
            }

            // if still no pickColor then use first in palette 
            if (null == _pickColor)
            {
                _pickColor = _colorWells[0];
            }
        }

        /// <summary>
        /// This class is used to hold the information about each color well.
        /// </summary>
        private class ColorWellInfo
        {
            /// <summary>
            /// The distance
            /// </summary>
            private readonly long _distance;
            /// <summary>
            /// The unsorted index
            /// </summary>
            private readonly int _unsortedIndex;
            /// <summary>
            /// The color
            /// </summary>
            public readonly Color Color;
            /// <summary>
            /// The color position
            /// </summary>
            public Rectangle ColorPosition;

            /// <summary>
            /// Initializes a new instance of the <see cref="ColorWellInfo"/> class.
            /// </summary>
            /// <param name="color">The color.</param>
            /// <param name="unsortedIndex">Index of the unsorted.</param>
            public ColorWellInfo(Color color, int unsortedIndex)
            {
                Color = color;
                _distance = color.R * color.R + color.B * color.B + color.G * color.G;

                _unsortedIndex = unsortedIndex;
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareColorBrightness()
            {
                return new BrightnessComparer();
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareColorDistance()
            {
                return new DistanceComparer();
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareColorHue()
            {
                return new HueComparer();
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareColorName()
            {
                return new NameComparer();
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareColorSaturation()
            {
                return new SaturationComparer();
            }

            /// <summary>
            /// Returns an new instance of a class used to sort the color table.
            /// </summary>
            /// <returns>IComparer</returns>
            public static IComparer CompareUnsorted()
            {
                return new UnsortedComparer();
            }


            /// <summary>
            /// Draws the ColorWell on the Graphics surface.
            /// </summary>
            /// <param name="g">The g.</param>
            /// <param name="enabled">if set to <c>true</c> [enabled].</param>
            /// <param name="selected">if set to <c>true</c> [selected].</param>
            /// <param name="pickColor">if set to <c>true</c> [pick color].</param>
            /// <remarks>This method draws the ColorWell as either enabled or disabled.
            /// It also indicates the currently selected color and the color
            /// that is ready to chosed (picked) by the mouse or keyboard.</remarks>
            public void DrawColorWell(Graphics g, bool enabled, bool selected, bool pickColor)
            {
                if (!enabled)
                {
                    var r = ColorPosition;
                    r.Inflate(-SystemInformation.BorderSize.Width, -SystemInformation.BorderSize.Height);
                    ControlPaint.DrawBorder3D(g, r, Border3DStyle.Flat);
                    r.Inflate(-SystemInformation.BorderSize.Width, -SystemInformation.BorderSize.Height);
                    g.FillRectangle(SystemBrushes.Control, r);
                }
                else
                {
                    var br = new SolidBrush(Color);

                    if (pickColor)
                    {
                        var r = ColorPosition;
                        ControlPaint.DrawBorder3D(g, r, Border3DStyle.Sunken);
                        r.Inflate(-SystemInformation.Border3DSize.Width, -SystemInformation.Border3DSize.Height);
                        g.FillRectangle(br, r);
                    }
                    else
                    {
                        if (selected)
                        {
                            var r = ColorPosition;
                            ControlPaint.DrawBorder3D(g, r, Border3DStyle.Raised);
                            r.Inflate(-SystemInformation.Border3DSize.Width, -SystemInformation.Border3DSize.Height);
                            g.FillRectangle(br, r);
                        }
                        else
                        {
                            var r = ColorPosition;
                            g.FillRectangle(SystemBrushes.Control, r);
                            r.Inflate(-SystemInformation.BorderSize.Width, -SystemInformation.BorderSize.Height);
                            ControlPaint.DrawBorder3D(g, r, Border3DStyle.Flat);
                            r.Inflate(-SystemInformation.BorderSize.Width, -SystemInformation.BorderSize.Height);
                            g.FillRectangle(br, r);
                        }
                    }

                    br.Dispose();
                }
            }

            /// <summary>
            /// This method return an array of colorWells that belong to the desired ColorSet and
            /// that have been sorted in the desired ColorSortOrder.
            /// </summary>
            /// <param name="colorSet">The color palette to be generated.</param>
            /// <param name="colorSortOrder">The order the generated palette should be sorted.</param>
            /// <returns>ColorWellInfo[].</returns>
            public static ColorWellInfo[] GetColorWells(ColorSet colorSet, ColorSortOrder colorSortOrder)
            {
                // get array of desired colorWells and sort
                // Could have sort order enum/property
                var knownColors = Enum.GetValues(typeof(KnownColor));

                var nColors = 0;

                // How many colors are there?
                switch (colorSet)
                {
                    case ColorSet.Web:
                        foreach (KnownColor k in knownColors)
                        {
                            var c = Color.FromKnownColor(k);
                            if (!c.IsSystemColor && c.A > 0)
                            {
                                nColors++;
                            }
                        }

                        break;
                    case ColorSet.System:
                        foreach (KnownColor k in knownColors)
                        {
                            var c = Color.FromKnownColor(k);
                            if (c.IsSystemColor && c.A > 0)
                            {
                                nColors++;
                            }
                        }

                        break;
                }

                var colorWells = new ColorWellInfo[nColors];

                var index = 0;

                // Get the colors
                switch (colorSet)
                {
                    case ColorSet.Web:
                        foreach (KnownColor k in knownColors)
                        {
                            var c = Color.FromKnownColor(k);

                            if (!c.IsSystemColor && c.A > 0)
                            {
                                colorWells[index] = new ColorWellInfo(c, index);
                                index++;
                            }
                        }

                        break;
                    case ColorSet.System:
                        foreach (KnownColor k in knownColors)
                        {
                            var c = Color.FromKnownColor(k);

                            if (c.IsSystemColor && c.A > 0)
                            {
                                colorWells[index] = new ColorWellInfo(c, index);
                                index++;
                            }
                        }

                        break;
                }

                SortColorWells(colorWells, colorSortOrder);

                return colorWells;
            }

            /// <summary>
            /// Generate an array of ColorWellInfo from the supplied array of Color.
            /// </summary>
            /// <param name="customColors">The custom colors.</param>
            /// <param name="colorSortOrder">The color sort order.</param>
            /// <returns>ColorWellInfo[].</returns>
            public static ColorWellInfo[] GetCustomColorWells(Color[] customColors, ColorSortOrder colorSortOrder)
            {
                var nColors = customColors.Length;

                var colorWells = new ColorWellInfo[nColors];

                for (var i = 0; i < customColors.Length; i++)
                {
                    colorWells[i] = new ColorWellInfo(customColors[i], i);
                }

                SortColorWells(colorWells, colorSortOrder);

                return colorWells;
            }

            /// <summary>
            /// Sort the supplied colorWells according to the required sort order.
            /// </summary>
            /// <param name="colorWells">The color wells.</param>
            /// <param name="colorSortOrder">The color sort order.</param>
            public static void SortColorWells(ColorWellInfo[] colorWells, ColorSortOrder colorSortOrder)
            {
                // Sort them
                switch (colorSortOrder)
                {
                    case ColorSortOrder.Brightness:
                        Array.Sort(colorWells, CompareColorBrightness());
                        break;
                    case ColorSortOrder.Distance:
                        Array.Sort(colorWells, CompareColorDistance());
                        break;
                    case ColorSortOrder.Hue:
                        Array.Sort(colorWells, CompareColorHue());
                        break;
                    case ColorSortOrder.Name:
                        Array.Sort(colorWells, CompareColorName());
                        break;
                    case ColorSortOrder.Saturation:
                        Array.Sort(colorWells, CompareColorSaturation());
                        break;
                    case ColorSortOrder.Unsorted:
                        Array.Sort(colorWells, CompareUnsorted());
                        break;
                }
            }

            /// <summary>
            /// Class DistanceComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class DistanceComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            return first._distance.CompareTo(second._distance);
                        }
                    }

                    return -1;
                }
            }

            /// <summary>
            /// Class NameComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class NameComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            return string.Compare(first.Color.Name, second.Color.Name, StringComparison.Ordinal);
                        }
                    }

                    return -1;
                }
            }

            /// <summary>
            /// Class SaturationComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class SaturationComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            var saturation = first.Color.GetSaturation();
                            var value = second.Color.GetSaturation();
                            return saturation.CompareTo(value);
                        }
                    }

                    return -1;
                }
            }

            /// <summary>
            /// Class HueComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class HueComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            return first.Color.GetHue().CompareTo(second.Color.GetHue());
                        }
                    }

                    return -1;
                }
            }

            /// <summary>
            /// Class BrightnessComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class BrightnessComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            return first.Color.GetBrightness().CompareTo(second.Color.GetBrightness());
                        }
                    }

                    return -1;
                }
            }

            /// <summary>
            /// Class UnsortedComparer.
            /// Implements the <see cref="System.Collections.IComparer" />
            /// </summary>
            /// <seealso cref="System.Collections.IComparer" />
            private class UnsortedComparer : IComparer
            {
                /// <summary>
                /// Compares the specified a.
                /// </summary>
                /// <param name="a">a.</param>
                /// <param name="b">The b.</param>
                /// <returns>System.Int32.</returns>
                public int Compare(object a, object b)
                {
                    var first = (ColorWellInfo) a;
                    var second = (ColorWellInfo) b;

                    if (first != null)
                    {
                        if (second != null)
                        {
                            return first._unsortedIndex.CompareTo(second._unsortedIndex);
                        }
                    }

                    return -1;
                }
            }
        }
    }
}