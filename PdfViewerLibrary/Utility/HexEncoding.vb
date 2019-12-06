Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Runtime.InteropServices
Imports System.Text

Namespace PdfViewerLibrary.Utility
    Friend Class HexEncoding
        Private Shared ReadOnly _
            Encode() As String =
                {"G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y"}

        Private Shared ReadOnly Dictionary As New Dictionary(Of Integer, String)()

        ''' <summary>
        '''     Comprime la cadena hexadecimal usando el formato de zebra
        ''' </summary>
        ''' <param name="hexData"></param>
        ''' <returns></returns>
        Public Shared Function CompressHex(hexData As String) As String
            If Dictionary.Count = 0 Then
                Dictionary.Add(20, "g")
                Dictionary.Add(40, "h")
                Dictionary.Add(60, "i")
                Dictionary.Add(80, "j")
                Dictionary.Add(100, "k")
                Dictionary.Add(120, "l")
                Dictionary.Add(140, "m")
                Dictionary.Add(160, "n")
                Dictionary.Add(180, "o")
                Dictionary.Add(200, "p")
                Dictionary.Add(220, "q")
                Dictionary.Add(240, "r")
                Dictionary.Add(260, "s")
                Dictionary.Add(280, "t")
                Dictionary.Add(300, "u")
                Dictionary.Add(320, "v")
                Dictionary.Add(340, "w")
                Dictionary.Add(360, "x")
                Dictionary.Add(380, "y")
                Dictionary.Add(400, "z")
            End If

            Dim sb = New StringBuilder()
            Dim lastChar = hexData.Substring(0, 1)
            Dim countChar = 0
            Dim compressed = ""
            For i = 1 To hexData.Length - 1
                If hexData.Substring(i, 1) = lastChar Then
                    countChar += 1
                ElseIf countChar > 0 Then
                    If countChar > 419 Then
                        Dim div = 2
                        Dim res = countChar
                        Dim num = 0
                        Do While countChar\div > 419
                            div += 1
                        Loop

                        Do
                            If num = 0 Then
                                num = countChar\div
                                res = countChar - div
                            Else
                                If num > res Then
                                    num = res
                                End If

                                res -= num
                            End If

                            compressed &= GetEncodedString(num, lastChar)
                        Loop While res > 0
                    Else
                        compressed = GetEncodedString(countChar, lastChar)
                    End If

                    sb.Append(compressed)
                    countChar = 0
                    lastChar = hexData.Substring(i, 1)
                End If
            Next i

            Return sb.ToString()
        End Function

        Public Shared Function GetByteCount(hexString As String) As Integer
            Dim numHexChars = 0
            Dim c As Char
            ' remove all none A-F, 0-9, characters
            For i = 0 To hexString.Length - 1
                c = hexString.Chars(i)
                If IsHexDigit(c) Then
                    numHexChars += 1
                End If
            Next i

            ' if odd number of characters, discard last character
            If numHexChars Mod 2 <> 0 Then
                numHexChars -= 1
            End If

            Return numHexChars\2 ' 2 characters per byte
        End Function

        ''' <summary>
        '''     Creates a byte array from the hexadecimal string. Each two characters are combined
        '''     to create one byte. First two hexadecimal characters become first byte in returned array.
        '''     Non-hexadecimal characters are ignored.
        ''' </summary>
        ''' <param name="hexString">string to convert to byte array</param>
        ''' <param name="discarded">number of characters in string ignored</param>
        ''' <returns>byte array, in the same left-to-right order as the hexString</returns>
        Public Shared Function GetBytes(hexString As String, <Out> ByRef discarded As Integer) As Byte()
            discarded = 0
            Dim newString = ""
            Dim c As Char
            ' remove all none A-F, 0-9, characters
            For i = 0 To hexString.Length - 1
                c = hexString.Chars(i)
                If IsHexDigit(c) Then
                    newString &= c
                Else
                    discarded += 1
                End If
            Next i

            ' if odd number of characters, discard last character
            If newString.Length Mod 2 <> 0 Then
                discarded += 1
                newString = newString.Substring(0, newString.Length - 1)
            End If

            Dim byteLength = newString.Length\2
            Dim bytes = New Byte(byteLength - 1) {}
            Dim hex As String
            Dim j = 0
            For i = 0 To bytes.Length - 1
                hex = New String({newString.Chars(j), newString.Chars(j + 1)})
                bytes(i) = HexToByte(hex)
                j = j + 2
            Next i

            Return bytes
        End Function

        ''' <summary>
        '''     Determines if given string is in proper hexadecimal string format
        ''' </summary>
        ''' <param name="hexString"></param>
        ''' <returns></returns>
        Public Shared Function InHexFormat(hexString As String) As Boolean
            Dim hexFormat = True

            For Each digit In hexString
                If Not IsHexDigit(digit) Then
                    hexFormat = False
                    Exit For
                End If
            Next digit

            Return hexFormat
        End Function

        ''' <summary>
        '''     Returns true is c is a hexadecimal digit (A-F, a-f, 0-9)
        ''' </summary>
        ''' <param name="c">Character to test</param>
        ''' <returns>true if hex digit, false if not</returns>
        Public Shared Function IsHexDigit(c As Char) As Boolean
            Dim numChar As Integer
            Dim numA = Convert.ToInt32("A"c)
            Dim num1 = Convert.ToInt32("0"c)
            c = Char.ToUpper(c)
            numChar = Convert.ToInt32(c)
            If numChar >= numA AndAlso numChar < numA + 6 Then
                Return True
            End If

            If numChar >= num1 AndAlso numChar < num1 + 10 Then
                Return True
            End If

            Return False
        End Function

        Public Shared Function ToString(bytes() As Byte) As String
            Dim sb = New StringBuilder()
            For i = 0 To bytes.Length - 1
                sb.Append(bytes(i).ToString("X2"))
            Next i

            Return sb.ToString()
        End Function

        Private Shared Function GetEncodedString(countChar As Integer, lastChar As String) As String
            Dim compressed = ""
            Dim modCount = countChar Mod 20
            If countChar - modCount > 0 Then
                compressed = Dictionary(countChar - modCount)
            End If

            If modCount > 0 Then
                compressed &= Encode(modCount - 1)
            End If

            compressed &= lastChar
            Return compressed
        End Function

        ''' <summary>
        '''     Converts 1 or 2 character string into equivalant byte value
        ''' </summary>
        ''' <param name="hex">1 or 2 character string</param>
        ''' <returns>byte</returns>
        Private Shared Function HexToByte(hex As String) As Byte
            If hex.Length > 2 OrElse hex.Length <= 0 Then
                Throw New ArgumentException("hex must be 1 or 2 characters in length")
            End If

            Dim newByte = Byte.Parse(hex, NumberStyles.HexNumber)
            Return newByte
        End Function
    End Class
End Namespace