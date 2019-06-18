Imports System.Text
Imports ConfigurationLibrary.Arguments
Imports System.Runtime.CompilerServices

Namespace PdfViewerLibrary.Utility

    ''' <summary>
    ''' StringUtilityExtension class
    ''' </summary>
    Public class StringUtilityExtension

        ''' <summary>
        ''' Replaces the tabs with spaces.
        ''' </summary>
        ''' <param name="text">The text.</param>
        ''' <returns></returns>
        Public Shared Function ReplaceTabsWithSpaces(ByVal text As String) As String
            Dim lines = text.Replace(Encoding.ASCII.GetString({CByte(13), CByte(10)}), Encoding.ASCII.GetString({CByte(10)})).Split(Encoding.ASCII.GetString({CByte(10)})(0))
            Dim tabSize = If(ArgumentGetter.Instance.GetIntegerFromArguments("TabSize"), 8)

            For index = 0 To lines.Length - 1
                Dim line = lines(index)

                For i = 0 To line.Length - 1
                    Dim character = line(i)

                    If character = Encoding.ASCII.GetString({CByte(9)})(0) Then
                        Dim [module] = i Mod tabSize
                        Dim substring As String = ""

                        If i + 1 < line.Length Then
                            substring = line.Substring(i + 1)
                        End If

                        line = line.Substring(0, i).PadRight([module]) & substring
                        lines(index) = line
                    End If
                Next
            Next

            text = String.Join(Encoding.ASCII.GetString({CByte(13), CByte(10)}), lines)
            Return text
        End Function
    End class
End Namespace
