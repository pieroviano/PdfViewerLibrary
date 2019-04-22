Imports System
Imports System.Drawing
Imports System.Runtime.InteropServices
Imports PdfViewerLibrary.Model.Enums

' to be example to the xoring problem 
' * i ve written a simple namespace to referance to standat GDI.
' * But the GDIDraw namespace 
' * doesnt referance to whole methots such as drawing 
' * rectangles or other shapes
' * but can easily be enhanged if necessary 
Namespace PdfViewerLibrary.Utility
	''' <summary>
	'''     GdiInterop class
	''' </summary>
	Public Class GdiInterop
		Private ReadOnly grp As Graphics
		Private ReadOnly hdc As IntPtr

		''' <summary>
		'''     Initializes a new instance of the <see cref="GdiInterop" /> class.
		''' </summary>
		''' <param name="ptrHdc">The PTR HDC.</param>
		Public Sub New(ByVal ptrHdc As IntPtr)
			grp = Nothing
			hdc = ptrHdc
		End Sub

		''' <summary>
		'''     Initializes a new instance of the <see cref="GdiInterop" /> class.
		''' </summary>
		''' <param name="g">The g.</param>
		Public Sub New(ByVal g As Graphics)
			grp = g
			hdc = grp.GetHdc()
		End Sub

		''' <summary>
		'''     Creates the pen.
		''' </summary>
		''' <param name="fnPenStyle">The function pen style.</param>
		''' <param name="nWidth">Width of the n.</param>
		''' <param name="crColor">Color of the cr.</param>
		''' <returns></returns>
		<DllImport("gdi32.dll")>
		Public Shared Function CreatePen(ByVal fnPenStyle As PenStyles, ByVal nWidth As Integer, ByVal crColor As Integer) As IntPtr
		End Function

        ''' <summary>
        '''     Creates the pen.
        ''' </summary>
        ''' <param name="fnPenStyle">The function pen style.</param>
        ''' <param name="nWidth">Width of the n.</param>
        ''' <param name="crColor">Color of the cr.</param>
        ''' <returns></returns>
        Public Function CreatePenFunction(ByVal fnPenStyle As PenStyles, ByVal nWidth As Integer, ByVal crColor As Integer) As IntPtr
            Return CreatePen(fnPenStyle, nWidth, crColor)
        End Function

        ''' <summary>
        '''     Deletes the object.
        ''' </summary>
        ''' <param name="hObject">The h object.</param>
        ''' <returns></returns>
        <DllImport("gdi32.dll")>
        Public Shared Function DeleteObject(ByVal hObject As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     Draws the line.
        ''' </summary>
        ''' <param name="color">The color.</param>
        ''' <param name="p1">The p1.</param>
        ''' <param name="p2">The p2.</param>
        Public Sub DrawLine(ByVal color As Color, ByVal p1 As Point, ByVal p2 As Point)
            SetROP2(DrawingMode.R2_XORPEN)
            Dim gdipen = CreatePenFunction(PenStyles.PS_SOLID, 2, Rgb(color.R, color.G, color.B))
            Dim oldpen As IntPtr
			oldpen = SelectObject(gdipen)
			MoveTo(p1.X, p1.Y)
			LineTo(p2.X, p2.X)
			SelectObject(oldpen)
			PublicDeleteObject(gdipen)
		End Sub

		''' <summary>
		'''     Lines to.
		''' </summary>
		''' <param name="X">The x.</param>
		''' <param name="Y">The y.</param>
		Public Sub LineTo(ByVal X As Integer, ByVal Y As Integer)
			LineTo(hdc, X, Y)
		End Sub

		''' <summary>
		'''     Lines to.
		''' </summary>
		''' <param name="hdc">The HDC.</param>
		''' <param name="nXEnd">The n x end.</param>
		''' <param name="nYEnd">The n y end.</param>
		''' <returns></returns>
		<DllImport("gdi32.dll")>
		Public Shared Function LineTo(ByVal hdc As IntPtr, ByVal nXEnd As Integer, ByVal nYEnd As Integer) As Boolean
		End Function

		''' <summary>
		'''     Moves to.
		''' </summary>
		''' <param name="X">The x.</param>
		''' <param name="Y">The y.</param>
		Public Sub MoveTo(ByVal X As Integer, ByVal Y As Integer)
			MoveToEx(hdc, X, Y, 0)
		End Sub

		''' <summary>
		'''     Moves to ex.
		''' </summary>
		''' <param name="hdc">The HDC.</param>
		''' <param name="X">The x.</param>
		''' <param name="Y">The y.</param>
		''' <param name="oldp">The oldp.</param>
		''' <returns></returns>
		<DllImport("gdi32.dll")>
		Public Shared Function MoveToEx(ByVal hdc As IntPtr, ByVal X As Integer, ByVal Y As Integer, ByVal oldp As Integer) As Boolean
		End Function

		''' <summary>
		'''     Deletes the object.
		''' </summary>
		''' <param name="hObject">The h object.</param>
		''' <returns></returns>
		Public Function PublicDeleteObject(ByVal hObject As IntPtr) As Boolean
			Return DeleteObject(hObject)
		End Function

		''' <summary>
		'''     RGBs the specified r.
		''' </summary>
		''' <param name="r">The r.</param>
		''' <param name="g">The g.</param>
		''' <param name="b">The b.</param>
		''' <returns></returns>
		Public Shared Function Rgb(ByVal r As Integer, ByVal g As Integer, ByVal b As Integer) As Integer
			Return r Or (g << 8) Or (b << 16)
		End Function

		''' <summary>
		'''     Selects the object.
		''' </summary>
		''' <param name="hgdiobj">The hgdiobj.</param>
		''' <returns></returns>
		Public Function SelectObject(ByVal hgdiobj As IntPtr) As IntPtr
			Return SelectObject(hdc, hgdiobj)
		End Function

		''' <summary>
		'''     Selects the object.
		''' </summary>
		''' <param name="hdc">The HDC.</param>
		''' <param name="hgdiobj">The hgdiobj.</param>
		''' <returns></returns>
		<DllImport("gdi32.dll")>
		Public Shared Function SelectObject(ByVal hdc As IntPtr, ByVal hgdiobj As IntPtr) As IntPtr
		End Function

		''' <summary>
		'''     Sets the ro p2.
		''' </summary>
		''' <param name="fnDrawMode">The function draw mode.</param>
		''' <returns></returns>
		Public Function SetROP2(ByVal fnDrawMode As DrawingMode) As Integer
			Return SetROP2(hdc, fnDrawMode)
		End Function

		''' <summary>
		'''     Sets the ro p2.
		''' </summary>
		''' <param name="hdc">The HDC.</param>
		''' <param name="fnDrawMode">The function draw mode.</param>
		''' <returns></returns>
		<DllImport("gdi32.dll")>
		Public Shared Function SetROP2(ByVal hdc As IntPtr, ByVal fnDrawMode As DrawingMode) As Integer
		End Function

		''' <summary>
		'''     Finalizes an instance of the <see cref="GdiInterop" /> class.
		''' </summary>
		Protected Overrides Sub Finalize()
			If grp IsNot Nothing Then
				grp.ReleaseHdc(hdc)
			End If
		End Sub
	End Class
End Namespace