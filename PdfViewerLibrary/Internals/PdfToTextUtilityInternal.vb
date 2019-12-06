Imports System
Imports System.Collections.Generic
Imports PdfViewerLibrary.Interfaces
Imports PdfViewerLibrary.Utility

Namespace PdfViewerLibrary.Internals
	Public Class PdfToTextUtilityInternal
		Implements IPdfToTextUtility

		Private _output As String

		Public Function RecognizeFiles(ByVal fileNames() As String) As String() Implements IPdfToTextUtility.RecognizeFiles
			Dim texts = New List(Of String)()
			For Each fileName In fileNames
				texts.Add(RecognizeFile(fileName))
			Next fileName

			Return texts.ToArray()
		End Function

		Public Function RecognizeFile(ByVal fileName As String) As String Implements IPdfToTextUtility.RecognizeFile
			Dim pdfViewerPageText As String
			Using pdfViewer = PdfViewerUtility.CreateMainForm()
				pdfViewer.PdfFileName = fileName
				AddHandler pdfViewer.Load, AddressOf PdfViewer_Load
				pdfViewer.ShowDialog()
			End Using

			Return _output
		End Function

		Private Sub PdfViewer_Load(ByVal sender As Object, ByVal e As EventArgs)
			Dim pdfViewer = DirectCast(sender, IPdfViewer)
			Dim pdf = False
			AddHandler pdfViewer.PdfLoadCompeted, AddressOf PdfViewer_PdfLoadCompeted
			pdfViewer.LoadPdf(pdfViewer.PdfFileName, False, pdf)
		End Sub

		Private Sub PdfViewer_PdfLoadCompeted(ByVal sender As Object, ByVal e As EventArgs)
			Dim pdfViewer = DirectCast(sender, IPdfViewer)
			_output = String.Join(vbLf, pdfViewer.PdfToText())
			pdfViewer.Close()
		End Sub
	End Class
End Namespace