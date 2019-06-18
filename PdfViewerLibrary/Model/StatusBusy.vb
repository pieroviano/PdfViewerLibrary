Imports System
Imports System.Windows.Forms
Imports PdfViewerLibrary.Controls
Imports PdfViewerLibrary.Forms

Namespace PdfViewerLibrary.Model
	Friend Class StatusBusy
		Implements IDisposable

		Private ReadOnly _oldCursor As Cursor
		Private ReadOnly _oldStatus As String

		Private _disposedValue As Boolean


		Public Sub New(ByVal statusText As String)
			_oldStatus = PdfViewerControl.Instance.StatusLabel.Text
			_oldCursor = PdfViewerControl.Instance.Cursor

			PdfViewerControl.Instance.StatusLabel.Text = statusText
			PdfViewerControl.Instance.Cursor = Cursors.WaitCursor
			Application.DoEvents()
		End Sub

		Public Sub Dispose() Implements IDisposable.Dispose
			Dispose(True)
			GC.SuppressFinalize(Me)
		End Sub

		Protected Sub Dispose(ByVal disposing As Boolean)
			If Not _disposedValue Then
				If disposing Then
					PdfViewerControl.Instance.StatusLabel.Text = _oldStatus
					PdfViewerControl.Instance.Cursor = _oldCursor
				End If
			End If

			_disposedValue = True
		End Sub
	End Class
End Namespace