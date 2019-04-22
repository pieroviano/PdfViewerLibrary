Imports System
Imports System.ComponentModel

Namespace PdfViewerLibrary.ColorControls.Utility
	''' <summary>
	'''     Utility class.
	''' </summary>
	Public Module ColorUtility
		''' <summary>
		'''     Check that the supplied enum value belongs to the supplied System.Type.<br></br>
		'''     If not throw an InvalidEnumArgumentException.
		''' </summary>
		''' <param name="argumentName">The name of the argument.</param>
		''' <param name="enumValue">The enum value.</param>
		''' <param name="enumClass">The type of the enum that 'enumValue' should belong to.</param>
		Public Sub CheckValidEnumValue(ByVal argumentName As String, ByVal enumValue As Object, ByVal enumClass As Type)
			If Not System.Enum.IsDefined(enumClass, enumValue) Then
				Throw New InvalidEnumArgumentException(argumentName, DirectCast(enumValue, Integer), enumClass)
			End If
		End Sub
	End Module
End Namespace