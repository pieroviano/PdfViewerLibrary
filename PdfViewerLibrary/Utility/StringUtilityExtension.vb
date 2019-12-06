Imports System.Runtime.CompilerServices
Imports System.Text

Namespace PdfViewerLibrary.Utility
    Public Module StringUtilityExtension
        ''' <summary>
        '''     Replaces the tabs with spaces.
        ''' </summary>
        ''' <param name="text">The text.</param>
        ''' <returns></returns>
        <Extension>
        Public Function ReplaceTabsWithSpaces(text As String) As String
            Dim lines =
                    text.Replace(Encoding.ASCII.GetString({CByte(13), CByte(10)}), Encoding.ASCII.GetString({CByte(10)})) _
                    .Split(Encoding.ASCII.GetString({CByte(10)}).Chars(0))
            Dim tabSize = If(ArgumentGetter.Instance.GetIntegerFromArguments("TabSize"), 8)
            For index = 0 To lines.Length - 1
                Dim line = lines(index)
                Dim i = 0
                Do While i < line.Length
                    Dim character = line.Chars(i)
                    If character = Encoding.ASCII.GetString({CByte(9)}).Chars(0) Then
                        Dim [module] = i Mod tabSize
                        Dim substring = ""
                        If i + 1 < line.Length Then
                            substring = line.Substring(i + 1)
                        End If

                        line = line.Substring(0, i).PadRight([module]) & substring
                        lines(index) = line
                    End If
                    i += 1
                Loop
            Next index

            text = String.Join(Encoding.ASCII.GetString({CByte(13), CByte(10)}), lines)
            Return text
        End Function
    End Module
End Namespace
