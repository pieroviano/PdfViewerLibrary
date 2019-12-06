Imports System
Imports System.ComponentModel
Imports System.Diagnostics
Imports System.Drawing
Imports System.Windows.Forms

Namespace PdfViewerLibrary.ColorControls
    ''' <summary>
    '''     A control with a combo-box like UI that allows the user to select a color
    '''     from a fixed color palette.
    ''' </summary>
    ''' <remarks>
    '''     This control simulates a combo-box style UI but drops down a <see cref="ColorPanel">ColorPanel</see>
    '''     to allow the user to select a color.
    ''' </remarks>
    Public Class ColorPicker
        Inherits UserControl

        Private Const DefaultAutoSize As Boolean = True
        Private Const DefaultDisplayColor As Boolean = True
        Private Const DefaultDisplayColorName As Boolean = False
        Private Const DefaultBorderStyle As BorderStyle = BorderStyle.FixedSingle
        Private Shared ReadOnly DefaultBorderSize As Size = SystemInformation.BorderSize

        Private ReadOnly _padding As New Size(1, 2)

        ''' <summary>
        '''     Required designer variable.
        ''' </summary>
        ' ReSharper disable once InconsistentNaming
            Private ReadOnly components As Container = Nothing

        Private _bDisplayColor As Boolean = DefaultDisplayColor
        Private _bDisplayColorName As Boolean = DefaultDisplayColorName
        Private _borderSize As Size = DefaultBorderSize

        Private _borderStyle As BorderStyle = DefaultBorderStyle
        Private _buttonState As ButtonState = ButtonState.Normal
        Private _comboButtonRectangle As Rectangle
        Private _panelColor As Color = ColorPanel.DefaultColor
        Private _panelColorSet As ColorSet = ColorPanel.DefaultColorSet

        ' The creation of the drop down panel is deferred until the user
        ' click the button.  So we store properties locally and then apply them
        ' to the panel after it's created.
        Private _panelColorSortOrder As ColorSortOrder = ColorPanel.DefaultColorSortOrder
        Private _panelColorWellSize As Size = ColorPanel.DefaultColorWellSize
        Private _panelColumns As Integer = ColorPanel.DefaultPreferredColumns
        Private _panelCustomColors() As Color = ColorPanel.DefaultCustomColors()
        Private _panelPanelBorderStyle As BorderStyle = ColorPanel.DefaultBorderStyle
        Private _popup As ColorPanelForm


        ''' <summary>
        '''     Initializes a new instance of the ColorPicker class.
        ''' </summary>
        ''' <remarks>
        '''     The default constructor initializes all fields to their default values.
        ''' </remarks>
        Public Sub New()
            ' This call is required by the Windows.Forms Form Designer.
            InitializeComponent()

            Trace.WriteLine(String.Format("Selectable={0}", GetStyle(ControlStyles.Selectable)))
            Trace.WriteLine(String.Format("UserPaint={0}", GetStyle(ControlStyles.UserPaint)))
            Trace.WriteLine(String.Format("AllPaintingInWmPaint={0}", GetStyle(ControlStyles.AllPaintingInWmPaint)))
            Trace.WriteLine(String.Format("CacheText={0}", GetStyle(ControlStyles.CacheText)))
            Trace.WriteLine(String.Format("EnableNotifyMessage={0}", GetStyle(ControlStyles.EnableNotifyMessage)))
            Trace.WriteLine(String.Format("CanFocus={0}", CanFocus))
            Trace.WriteLine(String.Format("CanSelect={0}", CanSelect))
            Trace.WriteLine(String.Format("IsHandleCreated={0}", IsHandleCreated))

            SetStyle(ControlStyles.CacheText, True)
        End Sub

        ''' <summary>
        '''     Sets/gets the control's BorderStyle.
        ''' </summary>
        <Browsable(True)>
        <Category("Appearance")>
        <Description("Indicates the border style of the picker control.")>
        <DefaultValue(DefaultBorderStyle)>
        Public Shadows Property BorderStyle As BorderStyle
            Get
                Return _borderStyle
            End Get
            Set
                Dim borderSize = New Size()

                Select Case value
                    Case BorderStyle.Fixed3D
                        borderSize = SystemInformation.Border3DSize
                    Case BorderStyle.FixedSingle
                        borderSize = SystemInformation.BorderSize
                    Case BorderStyle.None
                    Case Else
                        Throw New InvalidEnumArgumentException(NameOf(BorderStyle), CInt(value), GetType(BorderStyle))
                End Select

                _borderStyle = value
                _borderSize = borderSize

                _comboButtonRectangle = New Rectangle()

                SetControlSize()
            End Set
        End Property

        ''' <summary>
        '''     Set/get the drop down panel's border style.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(ColorPanel.DefaultBorderStyle)>
        <Description("Set/get the drop-down panel's border style.")>
        Public Property PanelBorderStyle As BorderStyle
            Get
                Return _panelPanelBorderStyle
            End Get
            Set
                _panelPanelBorderStyle = value
                If Nothing IsNot _popup Then
                    _popup.PanelBorderStyle = value
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the pick color.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <Description("Get/set the pick color.")>
        Public Property Color As Color
            Get
                Return _panelColor
            End Get
            Set
                _panelColor = value
                If Nothing IsNot _popup Then
                    _popup.Color = value
                End If

                Refresh()
            End Set
        End Property

        ''' <summary>
        '''     Set/get the set of colors displayed by the contained
        '''     <see cref="ColorPanel">ColorPanel</see> control.<br></br><br></br>
        '''     See <see cref="Model.ColorSet">ColorSet</see>.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(ColorPanel.DefaultColorSet)>
        <Description("Get/set the palette of colors to be displayed by the drop-down panel.")>
        Public Property ColorSet As ColorSet
            Get
                Return _panelColorSet
            End Get
            Set
                _panelColorSet = value
                If Nothing IsNot _popup Then
                    _popup.ColorSet = value
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the size of the color wells in the drop down palette.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <Description("Set/get the size of the color wells displayed in the drop-down color panel.")>
        Public Property ColorWellSize As Size
            Get
                Return _panelColorWellSize
            End Get
            Set
                _panelColorWellSize = value
                If Nothing IsNot _popup Then
                    _popup.ColorWellSize = value
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the order in which colors in the palette or the contained
        '''     <see cref="ColorPanel">ColorPanel</see> should be sorted.<br></br><br></br>
        '''     See <see cref="Model.ColorSortOrder">ColorSortOrder</see>.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(ColorPanel.DefaultColorSortOrder)>
        <Description("Get/set the order that the colors in the color palette are displayed.")>
        Public Property ColorSortOrder As ColorSortOrder
            Get
                Return _panelColorSortOrder
            End Get
            Set
                _panelColorSortOrder = value
                If Nothing IsNot _popup Then
                    _popup.ColorSortOrder = value
                End If
            End Set
        End Property

        ''' <summary>
        '''     Show/hide the selected color in the combo-box part of the control.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(DefaultDisplayColor)>
        <Description("Show/hide the selected color in the combo-box part of the control.")>
        Public Property DisplayColor As Boolean
            Get
                Return _bDisplayColor
            End Get
            Set
                If value <> _bDisplayColor Then
                    _bDisplayColor = value
                    Refresh()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Show/hide the name of the selected color in the text part of the combo-box.<br></br>
        '''     Otherwise show the value of the Text property.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(DefaultDisplayColorName)>
        <Description("Show/hide the name of the selected color in the text part of the combo-box.")>
        Public Property DisplayColorName As Boolean
            Get
                Return _bDisplayColorName
            End Get
            Set
                If value <> _bDisplayColorName Then
                    _bDisplayColorName = value
                    Refresh()
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the autosize property.
        ''' </summary>
        ''' <remarks>
        '''     Setting AutoSize to <B>true</B>, fixes the controls height to
        '''     Font.Height + Border.Height + 4.
        ''' </remarks>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(DefaultAutoSize)>
        <Description("If true, the height of the control is fixed and depends on the font.")>
        Public Shadows Property AutoSize As Boolean = DefaultAutoSize

        ''' <summary>
        '''     The TextRefresh property is the same as the Text property.<br></br><br></br>
        '''     This property has been provided because there seems to be a
        '''     problem with UserControl.Text in Visual Studio beta 2,
        '''     whereby values set in the property tab are lost.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <Description("Set/get the text to be displayed.")>
        Public Property TextRefresh As String
            Get
                Return Text
            End Get
            Set
                Text = value
                Refresh()
            End Set
        End Property

        ''' <summary>
        '''     Set/get the number of preferred columns in the drop-down color panel.<br></br><br></br>
        '''     If you set this value less than or equal to 0 the panel is set to the same width as the combo-box.<br></br>
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <DefaultValue(ColorPanel.DefaultPreferredColumns)>
        <
            Description _
                (
                    "Set/get the number of preferred columns in the drop-down panel.  If set to 0 then the panel will have the same width as the picker.")
            >
        Public Property Columns As Integer
            Get
                If Nothing IsNot _popup Then
                    Return _popup.Columns
                End If

                Return _panelColumns
            End Get
            Set
                If Nothing IsNot _popup Then
                    _popup.Columns = value
                Else
                    If value <= 0 Then
                        _panelColumns = 0
                    Else
                        _panelColumns = value
                    End If
                End If
            End Set
        End Property

        ''' <summary>
        '''     Set/get the custom color palette to be displayed.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        <Description("Set/get the custom color palette.")>
        Public Property CustomColors As Color()
            Get
                If Nothing IsNot _popup Then
                    Return _popup.CustomColors
                End If

                Return _panelCustomColors
            End Get
            Set
                If value Is Nothing OrElse value.Length < 1 Then
                    _panelCustomColors = {Color.White}
                Else
                    _panelCustomColors = value
                End If
            End Set
        End Property

        ''' <summary>
        '''     The ColorChangedEvent event handler.
        ''' </summary>
        <Browsable(True)>
        <Category("ColorPicker")>
        Public Event ColorChanged As EventHandler(Of ColorChangedEventArgs)

        ''' <summary>
        '''     Design time support to reset the TextRefresh property to it's default value.
        ''' </summary>
        Public Sub Reset_Text()
            Text = ""
        End Sub

        ''' <summary>
        '''     Design time support to reset the Color property to it's default value.
        ''' </summary>
        Public Sub ResetColor()
            Color = ColorPanel.DefaultColor
        End Sub

        ''' <summary>
        '''     Design time support to reset the ColorWellSize property to it's default value.
        ''' </summary>
        Public Sub ResetColorWellSize()
            ColorWellSize = ColorPanel.DefaultColorWellSize
        End Sub

        ''' <summary>
        '''     Design time support to reset the CustomColors property to it's default value.
        ''' </summary>
        Public Sub ResetCustomColors()
            CustomColors = ColorPanel.DefaultCustomColors()
        End Sub

        ''' <summary>
        '''     Design time support to indicate whether the TextRefresh property should be serialized?
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerialize_Text() As Boolean
            Return Text <> ""
        End Function

        ''' <summary>
        '''     Design time support to indicate whether the Color property should be serialized.
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerializeColor() As Boolean
            Return Color <> ColorPanel.DefaultColor
        End Function

        ''' <summary>
        '''     Design time support to indicate whether the ColorWellSize property should be serialized.
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerializeColorWellSize() As Boolean
            Return ColorWellSize <> ColorPanel.DefaultColorWellSize
        End Function

        ''' <summary>
        '''     Design time support to indicate whether the CustomColors property should be serialized.
        ''' </summary>
        ''' <returns></returns>
        Public Function ShouldSerializeCustomColors() As Boolean
            Return ColorPanel.ShouldSerializeCustomColors(CustomColors)
        End Function

        ''' <summary>
        '''     Display the ColorPicker's drop down palette.
        ''' </summary>
        Public Sub ShowDropdown()
            Dim p = New Point(Left, Bottom)
            Dim q = Parent.PointToScreen(p)

            If Nothing Is _popup Then
                _popup = New ColorPanelForm()

                _popup.Top = q.Y
                _popup.Left = q.X

                _popup.ColorSet = _panelColorSet
                _popup.ColorSortOrder = _panelColorSortOrder
                _popup.ColorWellSize = _panelColorWellSize
                _popup.PanelBorderStyle = _panelPanelBorderStyle
                _popup.Columns = _panelColumns
                _popup.CustomColors = _panelCustomColors

                ' set color after colorSet since changing the colorSet
                ' resets the color to black
                _popup.Color = _panelColor

                If _panelColumns <= 0 Then
                    Trace.WriteLine(String.Format("Setting '{0}' width = {1}", _popup.Name, Width))
                    _popup.ParentWidth = Width
                End If
            End If

            If DialogResult.OK = _popup.ShowDialog(Me) Then
                _panelColor = _popup.Color
                OnColorChanged(New ColorChangedEventArgs(_panelColor))
            End If

            _popup.Dispose()
            _popup = Nothing
        End Sub

        ''' <summary>
        '''     Overloaded. Releases the resources used by the Component.
        ''' </summary>
        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                If components IsNot Nothing Then
                    components.Dispose()
                End If
            End If

            MyBase.Dispose(disposing)

            If Nothing IsNot _popup Then
                _popup.Dispose()
                _popup = Nothing
            End If
        End Sub

        ''' <summary>
        '''     Overrides IsInputKey.<br></br><br></br>
        '''     This allows the control to tell the base class that the keys
        '''     Keys.Down or Keys.Down + Keys.Alt should cause the OnKeyDown event.
        ''' </summary>
        ''' <param name="keyData">One of the <c>System.Windows.Forms.Keys</c> values</param>
        ''' <returns>
        '''     <B>true</B> if keyData is one of
        '''     Keys.Down or Keys.Down+Keys.Alt.  Otherwise <B>false</B>.
        ''' </returns>
        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Dim bIsInputKey = True

            If keyData = Keys.Down OrElse keyData = (Keys.Down Or Keys.Alt) Then
                ShowDropdown()
            Else
                bIsInputKey = MyBase.IsInputKey(keyData)
            End If

            Return bIsInputKey
        End Function

        ''' <summary>
        '''     Raises the ColorChanged event.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overridable Sub OnColorChanged(e As ColorChangedEventArgs)
            RaiseEvent ColorChanged(Me, e)

            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnEnabledChanged so the control can redraw itself
        '''     enabled/disabled.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            MyBase.OnEnabledChanged(e)

            _buttonState = If(Enabled, ButtonState.Normal, ButtonState.Inactive)

            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnFontChanged so the control can resize/redraw itself appropriately.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnFontChanged(e As EventArgs)
            SetControlSize()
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
        '''     Overrides OnLostFocus so the control can be redrawn without the focus.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnLostFocus(e As EventArgs)
            MyBase.OnLostFocus(e)

            Refresh()
        End Sub

        ''' <summary>
        '''     Overrides OnMouseDown.
        ''' </summary>
        ''' <remarks>
        '''     Checks if the MouseDown event occured on the combo button.  If
        '''     so the control is redrawn in the pushed state.
        ''' </remarks>
        ''' <param name="e"></param>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)

            If MouseOnComboButton(e) AndAlso Enabled Then
                _buttonState = ButtonState.Pushed

                Invalidate(GetComboButtonRectangle(), False)
                Update()
            End If
        End Sub

        ''' <summary>
        '''     Overrides OnMouseUp.
        ''' </summary>
        ''' <remarks>
        '''     When the user releases the mouse over the combo button after having pressed it, the
        '''     contained <see cref="ColorPanel">ColorPanel</see> is displayed.
        ''' </remarks>
        ''' <param name="e"></param>
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)

            If _buttonState = ButtonState.Pushed Then
                _buttonState = ButtonState.Normal

                Invalidate(GetComboButtonRectangle(), False)
                Update()

                If MouseOnComboButton(e) Then
                    ShowDropdown()
                End If
            End If
        End Sub


        ''' <summary>
        '''     Overrides OnPaint so the control can be drawn.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Select Case _borderStyle
                Case BorderStyle.Fixed3D
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Sunken, Border3DSide.All)
                Case BorderStyle.FixedSingle
                    ControlPaint.DrawBorder3D(e.Graphics, ClientRectangle, Border3DStyle.Flat, Border3DSide.All)
            End Select

            ' fill rectangle with window color or control color if disabled
            Dim colorBackground = If(Enabled, KnownColor.Window, KnownColor.Control)
            Dim br = New SolidBrush(Color.FromKnownColor(colorBackground))

            Dim r = ClientRectangle
            r.Inflate(- _borderSize.Width, - _borderSize.Height)
            e.Graphics.FillRectangle(br, r)

            If Focused AndAlso Enabled Then
                ' add focus rectangle
                Dim rh = New Rectangle(r.Location, New Size(r.Width - GetComboButtonRectangle().Width, r.Height))
                rh.Inflate(- 1, - 1)
                br.Color = Color.FromKnownColor(KnownColor.Highlight)
                e.Graphics.FillRectangle(br, rh)
            End If

            ' draw rectangle of pick color
            Dim textP As Point

            If _bDisplayColor Then
                ' draw a rectangle of the chosen color
                br.Color = _panelColor
                Dim r1 = r
                r1.Width = 30
                r1.Inflate(- 2, - 2)

                ControlPaint.DrawBorder3D(e.Graphics, r1, Border3DStyle.Flat, Border3DSide.All)
                r1.Inflate(- 1, - 1)
                e.Graphics.FillRectangle(br, r1)

                textP = New Point(r1.Right + _padding.Width, (ClientRectangle.Height - Font.Height)\2)
            Else
                textP = New Point(r.Left + _padding.Width, (ClientRectangle.Height - Font.Height)\2)
            End If

            ' draw text in fore color or control dark if disabled
            br.Color =
                If _
                    (Enabled, (If(Focused, Color.FromKnownColor(KnownColor.HighlightText), ForeColor)),
                     Color.FromKnownColor(KnownColor.ControlDark))

'INSTANT VB NOTE: The variable text was renamed since Visual Basic does not handle local variables named the same as class members well:
            Dim text_Renamed = If(_bDisplayColorName, _panelColor.Name, Text)

            e.Graphics.DrawString(text_Renamed, Font, br, textP)

            ' draw combo button
            ControlPaint.DrawComboButton(e.Graphics, GetComboButtonRectangle(), _buttonState)

            ' clean up brushes
            br.Dispose()

            MyBase.OnPaint(e)
        End Sub

        ''' <summary>
        '''     Overrides OnPaintBackground.  Since the whole of the control is drawn
        '''     in OnPaint, OnPaintBackground is overridden to do nothing.
        ''' </summary>
        ''' <param name="e"></param>
        Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
            ' no need to paint background
        End Sub

        ''' <summary>
        '''     Override OnResize.
        ''' </summary>
        ''' <remarks>
        '''     OnResize is overridden in order to autosize the control.<br></br><br></br>
        '''     The control's width may be set freely but if the AutoSize property is set to <b>true</b>
        '''     the control's height is fixed to Font.Height + Border.Height + 4.
        ''' </remarks>
        ''' <param name="e"></param>
        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)

            SetControlSize()
        End Sub

        Private Function GetComboButtonRectangle() As Rectangle
            If _comboButtonRectangle.IsEmpty Then
                Dim comboButtonHeight = ClientRectangle.Height - _borderSize.Height*2
                Dim comboButtonWidth = SystemInformation.VerticalScrollBarWidth

                _comboButtonRectangle = New Rectangle(ClientRectangle.Right - comboButtonWidth - _borderSize.Width,
                                                      ClientRectangle.Top + _borderSize.Height, comboButtonWidth,
                                                      comboButtonHeight)
            End If

            Return _comboButtonRectangle
        End Function

#Region "Component Designer generated code"

        ''' <summary>
        '''     Required method for Designer support - do not modify
        '''     the contents of this method with the code editor.
        ''' </summary>
        Private Sub InitializeComponent()
            ' 
            ' ColorPicker
            ' 
            Me.Name = "ColorPicker"
            Me.Size = New System.Drawing.Size(184, 32)
        End Sub

#End Region

        Private Function MouseOnComboButton(e As MouseEventArgs) As Boolean
            If MouseButtons.Left = e.Button Then
                Return GetComboButtonRectangle().Contains(e.X, e.Y)
            End If

            Return False
        End Function

        Private Sub SetControlSize()
            If AutoSize Then
                Dim h = FontHeight + 2*_padding.Height + 2*_borderSize.Height
                Dim w = Width

                If w < SystemInformation.VerticalScrollBarWidth + _borderSize.Width*2 Then
                    w = SystemInformation.VerticalScrollBarWidth + _borderSize.Width*2
                End If

                ClientSize = New Size(w, h)

                If Nothing IsNot _popup Then
                    _popup.ParentWidth = w
                End If
            End If

            _comboButtonRectangle = New Rectangle()

            Refresh()
        End Sub
    End Class
End Namespace