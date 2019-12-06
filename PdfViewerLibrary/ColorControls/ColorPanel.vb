' ColourPanel : implementation file
'
' Part of ColorPicker controls.
'
' Author      : Philip Lee (pl@pjl.nildram.co.uk)
' Date        : 14 October 2001
'
' Copyright � PJL Consultants Ltd. 2001, All Rights Reserved                      
'
' This code may be used in compiled form in any way you desire. This
' file may be redistributed unmodified by any means PROVIDING it is 
' not sold for profit without the authors written consent, and 
' providing that this notice and the authors name is included. If 
' the source code in this file is used in any commercial application 
' then a simple email would be nice.
'
' This file is provided "as is" with no expressed or implied warranty.
' The author accepts no liability for any damage, in any form, caused
' by this code. Use it at your own risk and as with all code expect bugs!
' It's been tested but I'm not perfect.
' 
' Please use and enjoy. Please let me know of any bugs/mods/improvements 
' that you have found/implemented and I will fix/incorporate them into this
' file.

Imports System
Imports System.Collections
Imports System.ComponentModel
Imports System.Diagnostics
Imports System.Drawing
Imports System.Windows.Forms
Imports PdfViewerLibrary.ColorControls.Model
Imports PdfViewerLibrary.ColorControls.Utility

' ReSharper disable UnusedVariable
' ReSharper disable ImpureMethodCallOnReadonlyValueField

Namespace PdfViewerLibrary.ColorControls
    ''' <summary>
    '''     A control that allows the selection of a color
    '''     from a fixed color palette.
    ''' </summary>
    ''' <remarks>
    '''     The color panel displays a grid of colors.  These colors are either derived from the
    '''     System.Drawing.KnownColor enumeration, or supplied by the user using the <c>CustomColor</c> property.
    '''     <br></br>
    '''     <br></br>
    '''     The set of colors displayed is controlled by the <see cref="Model.ColorSet">ColorSet</see> property.
    ''' </remarks>
    Public Class ColorPanel
        Inherits UserControl

        ' defaults
        Friend Const DefaultColorSortOrder As ColorSortOrder = ColorSortOrder.Distance
        Friend Const DefaultColorSet As ColorSet = ColorSet.Web
        Friend Const DefaultBorderStyle As BorderStyle = BorderStyle.FixedSingle
        Friend Const DefaultPreferredColumns As Integer = 0
        Friend Shared ReadOnly DefaultColorWellSize As New Size(16, 16)
        Friend Shared ReadOnly DefaultColor As Color = Color.Black

        Private _borderSize As New Size(1, 1)
        Private _borderStyle As BorderStyle = DefaultBorderStyle
        Private _colorSet As ColorSet = DefaultColorSet
        Private _colorSortOrder As ColorSortOrder = DefaultColorSortOrder
        Private _colorWells() As ColorWellInfo
        Private _colorWellSize As Size = DefaultColorWellSize

        Private _columns As Integer
        Private _currentColor As ColorWellInfo
        Private _customColors() As Color
        Private _lastMousePosition As Point
        Private _pickColor As ColorWellInfo
        Private _preferredColumns As Integer = DefaultPreferredColumns
        Private _rows As Integer

        Private _toolTip As ToolTip
        Private components As IContainer

        ''' <summary>
        '''     Initializes a new instance of the ColorPanel class.
        ''' </summary>
        ''' <remarks>
        '''     The default constructor initializes all fields to their default values.
        ''' </remarks>
        Public Sub New()
            _colorWells = ColorWellInfo.GetColorWells(_colorSet, _colorSortOrder)

            ResetCustomColors()

            ' This call is required by the Windows.Forms Form Designer.
            InitializeComponent()

            UpdateBorderSize()

            AutoSizePanel()
        End Sub

        ''' <summary>
        '''     Set/get the controls border style.
        ''' </summary>
        <Browsable(True)>
        <Category("Appearance")>
        <DefaultValue(DefaultBorderStyle)>
        <Description("Indicates the color panel's border style.")>
        Public Shadows Property BorderStyle As BorderStyle
            Get
                Return _borderStyle
            End Get
            Set
                ColorUtility.CheckValidEnumValue("BorderStyle", value, GetType(BorderStyle))

                If _borderStyle <> value Then
                    _borderStyle = value

                    UpdateBorderSize()

                    AutoSizePanel()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the pick Color.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <Description("Get/set the pick color.")>
        Public Property Color As Color
            Get
                If _pickColor IsNot Nothing Then
                    Return _pickColor.Color
                End If

                Return DefaultColor
            End Get
            Set
                If _pickColor IsNot Nothing AndAlso _pickColor.Color <> value OrElse _pickColor Is Nothing Then
                    UpdatePickColor(value)

                    Refresh()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the set of colors displayed by the control.<br></br><br></br>
        '''     See <see cref="Model.ColorSet">ColorSet</see>.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <DefaultValue(DefaultColorSet)>
        <Description("Get/set the palette of colors to be displayed.")>
        Public Property ColorSet As ColorSet
            Get
                Return _colorSet
            End Get
            Set
                ColorUtility.CheckValidEnumValue("ColorSet", value, GetType(ColorSet))

                Trace.WriteLine(String.Format("Set colorSet={0}, current value={1}", value, _colorSet))

                If value <> _colorSet Then
                    Trace.WriteLine(String.Format("Set ColorSet {0}", value))

                    If value = ColorSet.Custom Then
                        _colorWells = ColorWellInfo.GetCustomColorWells(_customColors, _colorSortOrder)
                    Else
                        _colorWells = ColorWellInfo.GetColorWells(value, _colorSortOrder)
                    End If

                    _colorSet = value

                    UpdatePickColor()

                    FireColorChanged()

                    AutoSizePanel()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the size of the color wells.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <Description("Set/get the size of the color wells displayed in the color panel.")>
        Public Property ColorWellSize As Size
            Get
                Return _colorWellSize
            End Get
            Set
                If _
                    value.Height > SystemInformation.Border3DSize.Height*2 + 2 AndAlso
                    value.Width > SystemInformation.Border3DSize.Width*2 + 2 Then
                    If value <> ColorWellSize Then
                        Trace.WriteLine(String.Format("Set ColorWellSize {0}", value))

                        _colorWellSize = value

                        AutoSizePanel()
                    End If
                Else
                    Dim min = New Size(SystemInformation.Border3DSize.Height*2 + 2,
                                       SystemInformation.Border3DSize.Width*2 + 2)

                    Dim msg = String.Format("The color well size must be at least {0}.", min)

                    Throw New ArgumentOutOfRangeException(NameOf(ColorWellSize), value, msg)
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the order in which colors in the palette should be sorted.<br></br><br></br>
        '''     See <see cref="Model.ColorSortOrder">ColorSortOrder</see>.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <DefaultValue(DefaultColorSortOrder)>
        <Description("Get/set the order that the colors in the color palette are displayed.")>
        Public Property ColorSortOrder As ColorSortOrder
            Get
                Return _colorSortOrder
            End Get
            Set
                ColorUtility.CheckValidEnumValue("ColorSortOrder", value, GetType(ColorSortOrder))

                If value <> _colorSortOrder Then
                    Trace.WriteLine(String.Format("Set ColorSortOrder {0}", value))

                    ColorWellInfo.SortColorWells(_colorWells, value)
                    LayoutColorWells()
                    _colorSortOrder = value

                    Refresh()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the number of preferred columns.<br></br><br></br>
        '''     If you set this value less than or equal to 0, you may resize the control.<br></br>
        '''     If you set this greater that 0 the control will have a fixed width
        '''     of 'Columns' unless
        '''     there are fewer colors than 'Columns' in the palette in which case it will display all colors in
        '''     a single row.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <DefaultValue(DefaultPreferredColumns)>
        <Description("Set/get the number of preferred columns.  If set to 0 the control can be manually resized.")>
        Public Property Columns As Integer
            Get
                Return _preferredColumns
            End Get
            Set
                If value > 0 Then
                    If value <= _colorWells.Length Then
                        _preferredColumns = value
                    Else
                        _preferredColumns = _colorWells.Length
                    End If
                Else
                    _preferredColumns = 0
                End If

                AutoSizePanel()
            End Set
        End Property

        ''' <summary>
        '''     Set/get the custom color palette to be displayed.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        <Description("Set/get the custom color palette.")>
        Public Property CustomColors As Color()
            Get
                Return _customColors
            End Get
            Set
                If value Is Nothing OrElse value.Length < 1 Then
                    value = {Color.White}
                End If

                _customColors = value

                If _colorSet = ColorSet.Custom Then
                    ' apply custom colors
                    _colorWells = ColorWellInfo.GetCustomColorWells(_customColors, _colorSortOrder)

                    UpdatePickColor()

                    LayoutColorWells()
                    AutoSizePanel()
                End If
            End Set
        End Property

        ''' <summary>
        '''     The ColorChangedEvent event handler.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPanel")>
        Public Event ColorChanged As EventHandler(Of ColorChangedEventArgs)

        ''' <summary>
        '''     Design time support to reset the Color property to it's default value.
        ''' </summary>
        Public Sub ResetColor()
            Color = DefaultColor
        End Sub

        ''' <summary>
        '''     Design time support to reset the ColorWellSize property to it's default value.
        ''' </summary>
        Public Sub ResetColorWellSize()
            ColorWellSize = DefaultColorWellSize
        End Sub

        ''' <summary>
        '''     Design time support to reset the CustomColors property to it's default value.
        ''' </summary>
        Public Sub ResetCustomColors()
            CustomColors = DefaultCustomColors()
        End Sub

        ''' <summary>
        '''     Design time support to indicate whether the Color property should be serialized.
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerializeColor() As Boolean
            If _pickColor IsNot Nothing Then
                Return _pickColor.Color <> DefaultColor
            End If

            Return False
        End Function

        ''' <summary>
        '''     Design time support to indicate whether the ColorWellSize property should be serialized.
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerializeColorWellSize() As Boolean
            Return _colorWellSize <> DefaultColorWellSize
        End Function

        ''' <summary>
        '''     Design time support to indicate whether the CustomColors property should be serialized.
        ''' </summary>
        Public Function ShouldSerializeCustomColors() As Boolean
            Return ShouldSerializeCustomColors(_customColors)
        End Function

        ''' <summary>
        '''     This method is called internally to set the control's size.<br></br>
        '''     If the Columns property is 0 then the control fixes it's width to the
        '''     nearest number of columns that fit into the value returned by GetPreferredWidth.<br></br>
        '''     If the Columns property is greater than 0 then the control will display that many columns.
        ''' </summary>
        Protected Sub AutoSizePanel()
            If _preferredColumns <= 0 Then
                Dim preferredWidth = GetPreferredWidth()

                Dim w = preferredWidth - _borderSize.Width*2
                Dim remw = w Mod _colorWellSize.Width
                _columns = w\_colorWellSize.Width
                _rows = _colorWells.Length\_columns + (If(_colorWells.Length Mod _columns <> 0, 1, 0))
                Dim h = _rows*_colorWellSize.Height + _borderSize.Height*2

                If remw <> 0 OrElse h <> Size.Height Then
                    w = preferredWidth - remw

                    ClientSize = New Size(w, h)
                End If

                LayoutColorWells()
                Refresh()
            Else
                Dim preferred = _preferredColumns

                ' if there are less color wells than the number of preferredColumns
                ' then use the number of color wells
                If _colorWells.Length < _preferredColumns Then
                    preferred = _colorWells.Length
                End If

                _columns = preferred
                Dim w = preferred*_colorWellSize.Width + _borderSize.Width*2

                _rows = _colorWells.Length\_columns + (If(_colorWells.Length Mod _columns <> 0, 1, 0))
                Dim h = _rows*_colorWellSize.Height + _borderSize.Height*2

                ClientSize = New Size(w, h)

                LayoutColorWells()
                Refresh()
            End If
        End Sub

        ''' <summary>
        '''     Clean up any resources being used.
        ''' </summary>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                If components IsNot Nothing Then
                    components.Dispose()
                End If
            End If

            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>
        '''     When the ColorPanel is being resized GetPreferredWidth is called to
        '''     determine the preferred width.
        '''     For ColorPanel the preferred width is the control's default Width, i.e the control may be resized.
        '''     <br></br>
        '''     Derived classes, such as ColorPanelWithCapture may override this.
        ''' </summary>
        ''' <returns></returns>
        Protected Overridable Function GetPreferredWidth() As Integer
            Return Size.Width
        End Function

        ''' <summary>
        '''     Overrides IsInputKey.<br></br><br></br>
        '''     This allows the control to tell the base class that the keys
        '''     Keys.Left, Keys.Right, Keys.Up and Keys.Down should cause the OnKeyDown event.
        ''' </summary>
        ''' <param name="keyData">One of the <c>System.Windows.Forms.Keys</c> values</param>
        ''' <returns>
        '''     <B>true</B> if keyData is one of
        '''     Keys.Left, Keys.Right, Keys.Up and Keys.Down.  Otherwise <B>false</B>.
        ''' </returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Dim bIsInputKey = True

            Select Case keyData
                Case Keys.Left
                Case Keys.Right
                Case Keys.Down
                Case Keys.Up
                Case Else
                    bIsInputKey = MyBase.IsInputKey(keyData)
            End Select

            Return bIsInputKey
        End Function

        ''' <summary>
        '''     Overrides the OnClick event in order to detect user color selection.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnClick(e As EventArgs)
            MyBase.OnClick(e)

            If Nothing IsNot _currentColor Then
                ' invalidate previous pick color
                If Nothing IsNot _pickColor Then
                    Invalidate(_pickColor.ColorPosition)
                End If

                ' set new pick color
                _pickColor = _currentColor

                ' invalidate new pick color
                Invalidate(_pickColor.ColorPosition)

                FireColorChanged()

                'Update();
            End If
        End Sub

        ''' <summary>
        '''     Raises the ColorChanged event.
        ''' </summary>
        ''' <param name="e">A ColorChangedEventArgs contains the event data.</param>
        Protected Overridable Sub OnColorChanged(e As ColorChangedEventArgs)
            RaiseEvent ColorChanged(Me, e)
        End Sub

        ''' <summary>
        '''     Overrides OnEnabledChanged so the control can redraw itself
        '''     enabled/disabled.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnGotFocus so the control can be redrawn with the focus.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnGotFocus(e As EventArgs)
            MyBase.OnGotFocus(e)

            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnKeyDown so that a color may be selected using the keyboard.<br></br><br></br>
        '''     Use the keys - Left, Right, Up, Down and Enter.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)

            If Not Enabled Then
                Return
            End If

            Dim index = IndexFromColorWell(If(Nothing IsNot _currentColor, _currentColor, _pickColor))

            Select Case e.KeyCode
                Case Keys.Enter
                    If Nothing IsNot _currentColor Then
                        Dim oldColor = _pickColor

                        _pickColor = _currentColor
                        FireColorChanged()

                        Invalidate(oldColor.ColorPosition)
                        Invalidate(_currentColor.ColorPosition)

                        Update()
                    End If

                Case Keys.Left
                    If index < 0 Then
                        ChangeColor(_colorWells(_colorWells.Length - 1))
                    Else
                        MoveColumn(index, False)
                    End If

                Case Keys.Right
                    If index < 0 OrElse index > _colorWells.Length - 1 Then
                        ChangeColor(_colorWells(0))
                    Else
                        MoveColumn(index, True)
                    End If

                Case Keys.Down
                    If index < 0 Then
                        ChangeColor(_colorWells(0))
                    Else
                        MoveRow(index, True)
                    End If

                Case Keys.Up
                    If index < 0 Then
                        ChangeColor(_colorWells(_colorWells.Length - 1))
                    Else
                        MoveRow(index, False)
                    End If

            End Select
        End Sub

        ''' <summary>
        '''     Overrides OnLostFocus so the control can be redrawn without the focus.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)

            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnMouseLeave in order to detect when the mouse
        '''     has left the control.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)

            If Not Enabled Then
                Return
            End If

            Dim invalidColor = _currentColor
            _currentColor = Nothing

            If Nothing IsNot invalidColor Then
                Invalidate(invalidColor.ColorPosition)
                Update()
            End If
        End Sub

        ''' <summary>
        '''     Overrides the OnMouseMove event in order to track mouse movement.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)

            If Not Enabled Then
                Return
            End If

'INSTANT VB NOTE: The variable mousePosition was renamed since Visual Basic does not handle local variables named the same as class members well:
            Dim mousePosition_Renamed = New Point(e.X, e.Y)

            ' Invalidation causes an OnMouseMove event - filter it out so it doesn't
            ' interfere with keyboard control
            If ClientRectangle.Contains(mousePosition_Renamed) AndAlso _lastMousePosition <> mousePosition_Renamed Then
                _lastMousePosition = mousePosition_Renamed

                Dim newColor = ColorWellFromPoint(e.X, e.Y)

                ChangeColor(newColor)
            End If
        End Sub


        ''' <summary>
        '''     Overrides OnPaint so the control can be drawn.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            For Each c In _colorWells
                c.DrawColorWell(e.Graphics, Enabled, c Is _currentColor, c Is _pickColor)
            Next c

            ' draw a border (or not)
            Select Case _borderStyle
                Case BorderStyle.Fixed3D
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Sunken)
                Case BorderStyle.FixedSingle
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Flat)
            End Select

            If Focused AndAlso Enabled Then
                Dim r = ClientRectangle
                r.Inflate(- _borderSize.Width + 1, - _borderSize.Height + 1)
                ControlPaint.DrawFocusRectangle(e.Graphics, r)
            End If

            ' call base.OnPaint last so clients can paint over the control if required
            MyBase.OnPaint(e)
        End Sub

        ''' <summary>
        '''     Overrides OnResize so the control can be auto-sized.
        ''' </summary>
        ''' <remarks>
        '''     The control auto-sizes.  It first fixes the width to the nearest
        '''     whole multiple of the color well width, and then fixes the height to
        '''     the nearest whole multiple of the color well height.
        ''' </remarks>
        ''' <param name="e"></param>
        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)

            AutoSizePanel()
        End Sub

        ''' <summary>
        '''     Override OnSystemColorsChanged to that the System color palette
        '''     can be updated when a user modifies the system colors.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnSystemColorsChanged(e As EventArgs)
            MyBase.OnSystemColorsChanged(e)

            If _colorSet = ColorSet.System Then
                ' generate new set of system colors
                _colorWells = ColorWellInfo.GetColorWells(_colorSet, _colorSortOrder)
                LayoutColorWells()

                UpdatePickColor()

                FireColorChanged()

                Refresh()
            End If
        End Sub

        ''' <summary>
        '''     Helper for ColorPicker/ColorPanel
        ''' </summary>
        ''' <returns></returns>
        Friend Shared Function DefaultCustomColors() As Color()
            Return _
                {Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                 Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                 Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White,
                 Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White, Color.White}
        End Function

        ''' <summary>
        '''     Helper for ColorPicker/ColorPanel
        ''' </summary>
        ''' <returns></returns>
        Friend Shared Function ShouldSerializeCustomColors(customColors() As Color) As Boolean
            Dim bShouldSerialize = customColors.Length <> 32

            If Not bShouldSerialize Then
                For Each c In customColors
                    If c <> Color.White Then
                        bShouldSerialize = True
                        Exit For
                    End If
                Next c
            End If

            Return bShouldSerialize
        End Function

        ''' <summary>
        '''     Change the color currently selected.  Does not cause
        '''     a ColorChanged event.
        ''' </summary>
        ''' <param name="newColor"></param>
        Private Sub ChangeColor(newColor As ColorWellInfo)
            If newColor IsNot _currentColor Then
                If Nothing IsNot _currentColor Then
                    Invalidate(_currentColor.ColorPosition)
                End If

                _currentColor = newColor

                If Nothing IsNot _currentColor Then
                    Invalidate(_currentColor.ColorPosition)

                    _toolTip.SetToolTip(Me, _currentColor.Color.Name)
                Else
                    _toolTip.SetToolTip(Me, "")
                End If

                Update()
            End If
        End Sub

        ''' <summary>
        '''     Get the first color well with the specified color.
        '''     There may be multiple color wells with the same color for custom color palettes.
        '''     Note that Color.White != Color.Window even when Color.Window is white!
        ''' </summary>
        ''' <param name="col"></param>
        ''' <returns></returns>
        Private Function ColorWellFromColor(col As Color) As ColorWellInfo
            For Each c In _colorWells
                If c.Color = col Then
                    Return c
                End If
            Next c

            Return Nothing
        End Function

        ''' <summary>
        '''     Get the color well at the specified point.
        ''' </summary>
        ''' <param name="x"></param>
        ''' <param name="y"></param>
        ''' <returns></returns>
        Private Function ColorWellFromPoint(x As Integer, y As Integer) As ColorWellInfo
            Dim w = ClientRectangle.Width
            Dim h = ClientRectangle.Height

            ' could be optimized
            For Each c In _colorWells
                If c.ColorPosition.Contains(x, y) Then
                    Return c
                End If
            Next c

            Return Nothing
        End Function

        ''' <summary>
        ''' </summary>
        Private Sub FireColorChanged()
            If Nothing IsNot _pickColor Then
                OnColorChanged(New ColorChangedEventArgs(_pickColor.Color))
            End If
        End Sub

        ''' <summary>
        '''     Get the sorted index of the color well (not the original index).
        ''' </summary>
        ''' <param name="col"></param>
        ''' <returns></returns>
        Private Function IndexFromColorWell(col As ColorWellInfo) As Integer
            Dim numColorWells = _colorWells.Length

            Dim index = - 1

            For i = 0 To numColorWells - 1
                If _colorWells(i) Is col Then
                    index = i
                End If
            Next i

            Return index
        End Function

#Region "Component Designer generated code"

        ''' <summary>
        '''     Required method for Designer support - do not modify
        '''     the contents of this method with the code editor.
        ''' </summary>
        Private Sub InitializeComponent()
            Me.components = New System.ComponentModel.Container()
            Me._toolTip = New System.Windows.Forms.ToolTip(Me.components)
            Me.SuspendLayout()
            ' 
            ' toolTip
            ' 
            Me._toolTip.AutomaticDelay = 0
            ' 
            ' ColorPanel
            ' 
            Me.Name = "ColorPanel"
            Me.Size = New System.Drawing.Size(177, 228)
            Me._toolTip.SetToolTip(Me, "color")
            Me.ResumeLayout(False)
        End Sub

#End Region

        ''' <summary>
        '''     Layout the color wells in the available space.
        ''' </summary>
        Private Sub LayoutColorWells()
            Dim x = _borderSize.Width
            Dim y = _borderSize.Height

            For Each c In _colorWells
                c.ColorPosition = New Rectangle(x, y, _colorWellSize.Width, _colorWellSize.Height)

                x += _colorWellSize.Width

                If x + _colorWellSize.Width > ClientRectangle.Width Then
                    y += _colorWellSize.Height
                    x = _borderSize.Width
                End If
            Next c
        End Sub

        Private Sub MoveColumn(index As Integer, bNext As Boolean)
            Dim numColors = _colorWells.Length

            Dim r = index\_columns
            Dim c = index - r*_columns

            Dim nextIndex As Integer

            If bNext Then
                c += 1
                If c >= _columns Then
                    c = 0
                End If

                nextIndex = r*_columns + c

                If nextIndex >= numColors Then
                    nextIndex = r*_columns
                End If
            Else
                c -= 1

                If c < 0 Then
                    c = _columns - 1
                End If

                nextIndex = r*_columns + c

                If nextIndex >= numColors Then
                    nextIndex = numColors - 1
                End If
            End If

            ChangeColor(_colorWells(nextIndex))
        End Sub

        Private Sub MoveRow(index As Integer, bNext As Boolean)
            Dim numColors = _colorWells.Length

            Dim r = index\_columns
            Dim c = index - r*_columns

            Dim nextIndex As Integer

            If bNext Then
                r += 1
                If r >= _rows Then
                    r = 0
                End If

                nextIndex = r*_columns + c

                If nextIndex >= numColors Then
                    nextIndex = c
                End If
            Else
                r -= 1

                If r < 0 Then
                    r = _rows - 1
                End If

                nextIndex = r*_columns + c

                If nextIndex >= numColors Then
                    nextIndex = (r - 1)*_columns + c
                End If
            End If

            ChangeColor(_colorWells(nextIndex))
        End Sub

        ''' <summary>
        '''     Update the border size values based on the current border style.
        ''' </summary>
        Private Sub UpdateBorderSize()
            Dim bs = New Size()

            Select Case _borderStyle
                Case BorderStyle.Fixed3D
                    bs = SystemInformation.Border3DSize
                Case BorderStyle.FixedSingle
                    bs = SystemInformation.BorderSize
                Case BorderStyle.None
            End Select

            ' increase border size by 1,1 to accomodate focus rectangle
            bs.Width += 1
            bs.Height += 1

            _borderSize = bs
        End Sub

        Private Sub UpdatePickColor()
            If _pickColor IsNot Nothing Then
                UpdatePickColor(_pickColor.Color)
            Else
                UpdatePickColor(DefaultColor)
            End If
        End Sub

        Private Sub UpdatePickColor(c As Color)
            _pickColor = ColorWellFromColor(c)

            ' if not found then try to find the default color
            If Nothing Is _pickColor Then
                _pickColor = ColorWellFromColor(DefaultColor)
            End If

            ' if still no pickColor then use first in palette 
            If Nothing Is _pickColor Then
                _pickColor = _colorWells(0)
            End If
        End Sub

        ''' <summary>
        '''     This class is used to hold the information about each color well.
        ''' </summary>
        Private Class ColorWellInfo
            Private ReadOnly _distance As Long
            Private ReadOnly _unsortedIndex As Integer
            Public ReadOnly Color As Color
            Public ColorPosition As Rectangle

            Public Sub New(color As Color, unsortedIndex As Integer)
                Me.Color = color
                _distance = color.R*color.R + color.B*color.B + color.G*color.G

                _unsortedIndex = unsortedIndex
            End Sub

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareColorBrightness() As IComparer
                Return New BrightnessComparer()
            End Function

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareColorDistance() As IComparer
                Return New DistanceComparer()
            End Function

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareColorHue() As IComparer
                Return New HueComparer()
            End Function

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareColorName() As IComparer
                Return New NameComparer()
            End Function

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareColorSaturation() As IComparer
                Return New SaturationComparer()
            End Function

            ''' <summary>
            '''     Returns an new instance of a class used to sort the color table.
            ''' </summary>
            ''' <returns>IComparer</returns>
            Public Shared Function CompareUnsorted() As IComparer
                Return New UnsortedComparer()
            End Function


            ''' <summary>
            '''     Draws the ColorWell on the Graphics surface.
            ''' </summary>
            ''' <remarks>
            '''     This method draws the ColorWell as either enabled or disabled.
            '''     It also indicates the currently selected color and the color
            '''     that is ready to chosed (picked) by the mouse or keyboard.
            ''' </remarks>
            ''' <param name="g"></param>
            ''' <param name="enabled"></param>
            ''' <param name="selected"></param>
            ''' <param name="pickColor"></param>
            Public Sub DrawColorWell(g As Graphics, enabled As Boolean, selected As Boolean, pickColor As Boolean)
                If Not enabled Then
                    Dim r = ColorPosition
                    r.Inflate(- SystemInformation.BorderSize.Width, - SystemInformation.BorderSize.Height)
                    ControlPaint.DrawBorder3D(g, r, Border3DStyle.Flat)
                    r.Inflate(- SystemInformation.BorderSize.Width, - SystemInformation.BorderSize.Height)
                    g.FillRectangle(SystemBrushes.Control, r)
                Else
                    Dim br = New SolidBrush(Color)

                    If pickColor Then
                        Dim r = ColorPosition
                        ControlPaint.DrawBorder3D(g, r, Border3DStyle.Sunken)
                        r.Inflate(- SystemInformation.Border3DSize.Width, - SystemInformation.Border3DSize.Height)
                        g.FillRectangle(br, r)
                    Else
                        If selected Then
                            Dim r = ColorPosition
                            ControlPaint.DrawBorder3D(g, r, Border3DStyle.Raised)
                            r.Inflate(- SystemInformation.Border3DSize.Width, - SystemInformation.Border3DSize.Height)
                            g.FillRectangle(br, r)
                        Else
                            Dim r = ColorPosition
                            g.FillRectangle(SystemBrushes.Control, r)
                            r.Inflate(- SystemInformation.BorderSize.Width, - SystemInformation.BorderSize.Height)
                            ControlPaint.DrawBorder3D(g, r, Border3DStyle.Flat)
                            r.Inflate(- SystemInformation.BorderSize.Width, - SystemInformation.BorderSize.Height)
                            g.FillRectangle(br, r)
                        End If
                    End If

                    br.Dispose()
                End If
            End Sub

            ''' <summary>
            '''     This method return an array of colorWells that belong to the desired ColorSet and
            '''     that have been sorted in the desired ColorSortOrder.
            ''' </summary>
            ''' <param name="colorSet">The color palette to be generated.</param>
            ''' <param name="colorSortOrder">The order the generated palette should be sorted.</param>
            ''' <returns></returns>
            Public Shared Function GetColorWells(colorSet As ColorSet, colorSortOrder As ColorSortOrder) _
                As ColorWellInfo()
                ' get array of desired colorWells and sort
                ' Could have sort order enum/property
                Dim knownColors = System.Enum.GetValues(GetType(KnownColor))

                Dim nColors = 0

                ' How many colors are there?
                Select Case colorSet
                    Case PdfViewerLibrary.ColorControls.Model.ColorSet.Web
                        For Each k As KnownColor In knownColors
                            Dim c = Color.FromKnownColor(k)
                            If Not c.IsSystemColor AndAlso c.A > 0 Then
                                nColors += 1
                            End If
                        Next k

                    Case PdfViewerLibrary.ColorControls.Model.ColorSet.System
                        For Each k As KnownColor In knownColors
                            Dim c = Color.FromKnownColor(k)
                            If c.IsSystemColor AndAlso c.A > 0 Then
                                nColors += 1
                            End If
                        Next k

                End Select

                Dim colorWells = New ColorWellInfo(nColors - 1) {}

                Dim index = 0

                ' Get the colors
                Select Case colorSet
                    Case PdfViewerLibrary.ColorControls.Model.ColorSet.Web
                        For Each k As KnownColor In knownColors
                            Dim c = Color.FromKnownColor(k)

                            If Not c.IsSystemColor AndAlso c.A > 0 Then
                                colorWells(index) = New ColorWellInfo(c, index)
                                index += 1
                            End If
                        Next k

                    Case PdfViewerLibrary.ColorControls.Model.ColorSet.System
                        For Each k As KnownColor In knownColors
                            Dim c = Color.FromKnownColor(k)

                            If c.IsSystemColor AndAlso c.A > 0 Then
                                colorWells(index) = New ColorWellInfo(c, index)
                                index += 1
                            End If
                        Next k

                End Select

                SortColorWells(colorWells, colorSortOrder)

                Return colorWells
            End Function

            ''' <summary>
            '''     Generate an array of ColorWellInfo from the supplied array of Color.
            ''' </summary>
            ''' <param name="customColors"></param>
            ''' <param name="colorSortOrder"></param>
            ''' <returns></returns>
            Public Shared Function GetCustomColorWells(customColors() As Color, colorSortOrder As ColorSortOrder) _
                As ColorWellInfo()
                Dim nColors = customColors.Length

                Dim colorWells = New ColorWellInfo(nColors - 1) {}

                For i = 0 To customColors.Length - 1
                    colorWells(i) = New ColorWellInfo(customColors(i), i)
                Next i

                SortColorWells(colorWells, colorSortOrder)

                Return colorWells
            End Function

            ''' <summary>
            '''     Sort the supplied colorWells according to the required sort order.
            ''' </summary>
            ''' <param name="colorWells"></param>
            ''' <param name="colorSortOrder"></param>
            Public Shared Sub SortColorWells(colorWells() As ColorWellInfo, colorSortOrder As ColorSortOrder)
                ' Sort them
                Select Case colorSortOrder
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Brightness
                        Array.Sort(colorWells, CompareColorBrightness())
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Distance
                        Array.Sort(colorWells, CompareColorDistance())
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Hue
                        Array.Sort(colorWells, CompareColorHue())
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Name
                        Array.Sort(colorWells, CompareColorName())
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Saturation
                        Array.Sort(colorWells, CompareColorSaturation())
                    Case PdfViewerLibrary.ColorControls.Model.ColorSortOrder.Unsorted
                        Array.Sort(colorWells, CompareUnsorted())
                End Select
            End Sub

            Private Class DistanceComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Return first._distance.CompareTo(second._distance)
                        End If
                    End If

                    Return - 1
                End Function
            End Class

            Private Class NameComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Return String.Compare(first.Color.Name, second.Color.Name, StringComparison.Ordinal)
                        End If
                    End If

                    Return - 1
                End Function
            End Class

            Private Class SaturationComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Dim saturation = first.Color.GetSaturation()
                            Dim value = second.Color.GetSaturation()
                            Return saturation.CompareTo(value)
                        End If
                    End If

                    Return - 1
                End Function
            End Class

            Private Class HueComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Return first.Color.GetHue().CompareTo(second.Color.GetHue())
                        End If
                    End If

                    Return - 1
                End Function
            End Class

            Private Class BrightnessComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Return first.Color.GetBrightness().CompareTo(second.Color.GetBrightness())
                        End If
                    End If

                    Return - 1
                End Function
            End Class

            Private Class UnsortedComparer
                Implements IComparer

                Public Function Compare(a As Object, b As Object) As Integer Implements IComparer.Compare
                    Dim first = DirectCast(a, ColorWellInfo)
                    Dim second = DirectCast(b, ColorWellInfo)

                    If first IsNot Nothing Then
                        If second IsNot Nothing Then
                            Return first._unsortedIndex.CompareTo(second._unsortedIndex)
                        End If
                    End If

                    Return - 1
                End Function
            End Class
        End Class
    End Class
End Namespace