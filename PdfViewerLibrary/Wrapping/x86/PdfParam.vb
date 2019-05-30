Imports PdfViewerLibrary.Interfaces


Namespace PdfViewerLibrary.Wrapping.x86
	''' <summary>
	'''     PdfParam class
	''' </summary>
	''' <seealso cref="PdfViewerLibrary.Interfaces.IPdfParam" />
	Public Class PdfParam
		Implements IPdfParam

		''' <summary>
		'''     Gets or sets the error file.
		''' </summary>
		''' <value>
		'''     The error file.
		''' </value>
		Public Overridable Property ErrorFile() As String Implements IPdfParam.ErrorFile
			Get
                Return PDFLibNet32.xPDFParams.ErrorFile
            End Get
			Set(ByVal value As String)
                PDFLibNet32.xPDFParams.ErrorFile = value
            End Set
		End Property

		''' <summary>
		'''     Gets or sets a value indicating whether [error quiet].
		''' </summary>
		''' <value>
		'''     <c>true</c> if [error quiet]; otherwise, <c>false</c>.
		''' </value>
		Public Overridable Property ErrorQuiet() As Boolean Implements IPdfParam.ErrorQuiet
			Get
                Return PDFLibNet32.xPDFParams.ErrorQuiet
            End Get
			Set(ByVal value As Boolean)
                PDFLibNet32.xPDFParams.ErrorQuiet = value
            End Set
		End Property

		''' <summary>
		'''     Gets or sets a value indicating whether [vector anti alias].
		''' </summary>
		''' <value>
		'''     <c>true</c> if [vector anti alias]; otherwise, <c>false</c>.
		''' </value>
		Public Overridable Property VectorAntiAlias() As Boolean Implements IPdfParam.VectorAntiAlias
			Get
                Return PDFLibNet32.xPDFParams.VectorAntialias
            End Get
			Set(ByVal value As Boolean)
                PDFLibNet32.xPDFParams.VectorAntialias = value
            End Set
		End Property

		''' <summary>
		'''     Gets or sets a value indicating whether [anti alias].
		''' </summary>
		''' <value>
		'''     <c>true</c> if [anti alias]; otherwise, <c>false</c>.
		''' </value>
		Public Overridable Property AntiAlias() As Boolean Implements IPdfParam.AntiAlias
			Get
                Return PDFLibNet32.xPDFParams.Antialias
            End Get
			Set(ByVal value As Boolean)
                PDFLibNet32.xPDFParams.Antialias = value
            End Set
		End Property

		''' <summary>
		'''     Gets or sets the name of the file.
		''' </summary>
		''' <value>
		'''     The name of the file.
		''' </value>
		Public Overridable Property FileName() As String Implements IPdfParam.FileName
			Get
                Return PDFLibNet32.xPDFParams.FileName
            End Get
			Set(ByVal value As String)
                PDFLibNet32.xPDFParams.FileName = value
            End Set
		End Property
	End Class
End Namespace