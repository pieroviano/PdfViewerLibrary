Imports System
Imports System.Drawing

Namespace PdfViewerLibrary.ColorControls.Model
    ''' <summary>
    '''     Provides data for the <c>ColorChanged</c> event.
    ''' </summary>
    ''' <remarks>
    '''     The ColorChanged event occurs when a user selects a new color in the
    '''     ColorPicker, ColorPanel or CustomColorPicker controls.
    ''' </remarks>
    Public Class ColorChangedEventArgs
        Inherits EventArgs

        ''' <summary>
        '''     Initializes a new instance of the <c>ColorChangedEventArgs</c> class.
        ''' </summary>
        ''' <param name="color">
        '''     The selected color.
        ''' </param>
        Public Sub New(color As Color)
            Me.Color = color
        End Sub

        ''' <summary>
        '''     Gets the selected color.
        ''' </summary>
        Public ReadOnly Property Color As Color
    End Class
End Namespace