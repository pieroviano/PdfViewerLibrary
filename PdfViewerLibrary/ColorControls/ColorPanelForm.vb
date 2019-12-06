' ColourPanelForm.cs : implementation file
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
Imports System.ComponentModel
Imports System.Drawing
Imports System.Windows.Forms

Namespace PdfViewerLibrary.ColorControls
    ''' <summary>
    '''     ColorPanelForm is used to host an instance of ColorPanel.
    '''     <br></br>
    '''     This enable the ColorPanel control to be dropped down by the
    '''     ColorPicker.
    '''     <br></br><br></br>
    ''' </summary>
    Friend Class ColorPanelForm
        Inherits Form

        ''' <summary>
        '''     Required designer variable.
        ''' </summary>
        Private ReadOnly components As Container = Nothing

        Private WithEvents _colorPanel As ColorPanelWithCapture

        Public Sub New()
            '
            ' Required for Windows Form Designer support
            '
            InitializeComponent()
        End Sub

        ' Forward properties to contained panel
        Public Property PanelBorderStyle As BorderStyle
            Get
                Return _colorPanel.BorderStyle
            End Get
            Set
                _colorPanel.BorderStyle = value
            End Set
        End Property

        Public Property Color As Color
            Get
                Return _colorPanel.Color
            End Get
            Set
                _colorPanel.Color = value
            End Set
        End Property

        Public Property ColorSet As ColorSet
            Get
                Return _colorPanel.ColorSet
            End Get
            Set
                _colorPanel.ColorSet = value
            End Set
        End Property

        Public Property ColorWellSize As Size
            Get
                Return _colorPanel.ColorWellSize
            End Get
            Set
                _colorPanel.ColorWellSize = value
            End Set
        End Property

        Public Property ColorSortOrder As ColorSortOrder
            Get
                Return _colorPanel.ColorSortOrder
            End Get
            Set
                _colorPanel.ColorSortOrder = value
            End Set
        End Property

        Public Property Columns As Integer
            Get
                Return _colorPanel.Columns
            End Get
            Set
                _colorPanel.Columns = value
            End Set
        End Property

        Public Property CustomColors As Color()
            Get
                Return _colorPanel.CustomColors
            End Get
            Set
                _colorPanel.CustomColors = value
            End Set
        End Property

        ''' <summary>
        '''     This is so ColorPicker can inform the ColorPanelForm/ColorPanel of the desired
        '''     width of the control.
        ''' </summary>
        Friend WriteOnly Property ParentWidth As Integer
            Set
                _colorPanel.ParentWidth = value
            End Set
        End Property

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

        Protected Overrides Sub OnDeactivate(e As EventArgs)
            MyBase.OnDeactivate(e)

            If DialogResult <> DialogResult.OK Then
                DialogResult = DialogResult.Cancel
            End If
        End Sub

        Private Sub colorPanel_ColorChanged(sender As Object, e As ColorChangedEventArgs) _
            Handles _colorPanel.ColorChanged
            DialogResult = DialogResult.OK
        End Sub

        Private Sub colorPanel_PanelClosing(sender As Object, e As EventArgs) Handles _colorPanel.PanelClosing
            If DialogResult <> DialogResult.OK Then
                DialogResult = DialogResult.Cancel
            End If
        End Sub

        Private Sub colorPanel_Resize(sender As Object, e As EventArgs) Handles _colorPanel.Resize
            ' make the form the same size as the panel
            _colorPanel.Top = 0
            _colorPanel.Left = 0

            Width = _colorPanel.Width
            Height = _colorPanel.Height
        End Sub

#Region "Windows Form Designer generated code"

        ''' <summary>
        '''     Required method for Designer support - do not modify
        '''     the contents of this method with the code editor.
        ''' </summary>
        Private Sub InitializeComponent()
            Me._colorPanel = New ColorPanelWithCapture()
            Me.SuspendLayout()
            ' 
            ' colorPanel
            ' 
            Me._colorPanel.BackColor = System.Drawing.SystemColors.Control
            Me._colorPanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle
            Me._colorPanel.Color = System.Drawing.Color.Red
            Me._colorPanel.ColorSet = ColorSet.Web
            Me._colorPanel.ColorSortOrder = ColorSortOrder.Brightness
            Me._colorPanel.ColorWellSize = New System.Drawing.Size(16, 16)
            Me._colorPanel.Columns = 0
            Me._colorPanel.CustomColors = New System.Drawing.Color() {System.Drawing.Color.White}
            Me._colorPanel.Name = "_colorPanel"
            Me._colorPanel.Size = New System.Drawing.Size(292, 132)
            Me._colorPanel.TabIndex = 0
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this._colorPanel.ColorChanged += new EventHandler<ColorChangedEventArgs>(this.colorPanel_ColorChanged);
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this._colorPanel.PanelClosing += new EventHandler(this.colorPanel_PanelClosing);
'INSTANT VB NOTE: The following InitializeComponent event wireup was converted to a 'Handles' clause:
'ORIGINAL LINE: this._colorPanel.Resize += new System.EventHandler(this.colorPanel_Resize);
            ' 
            ' ColorPanelForm
            ' 
            Me.AutoScaleBaseSize = New System.Drawing.Size(5, 13)
            Me.ClientSize = New System.Drawing.Size(360, 176)
            Me.ControlBox = False
            Me.Controls.AddRange(New System.Windows.Forms.Control() {Me._colorPanel})
            Me.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None
            Me.Name = "ColorPanelForm"
            Me.ShowInTaskbar = False
            Me.StartPosition = System.Windows.Forms.FormStartPosition.Manual
            Me.Text = "ColorPanelForm"
            Me.ResumeLayout(False)
        End Sub

#End Region
    End Class
End Namespace