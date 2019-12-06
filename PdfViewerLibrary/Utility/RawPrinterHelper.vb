Imports System
Imports System.Drawing.Printing
Imports System.IO
Imports System.Runtime.InteropServices

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     RawPrinterHelper class
    ''' </summary>
    Public Class RawPrinterHelper
        ''' <summary>
        '''     Closes the printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "ClosePrinter", SetLastError := True, ExactSpelling := True,
                 CallingConvention := CallingConvention.StdCall)>
        Public Shared Function ClosePrinter(hPrinter As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     Dots per mm.
        ''' </summary>
        ''' <param name="pr">The pr.</param>
        ''' <returns></returns>
        Public Shared Function DotsPerMm(pr As PrinterSettings) As Integer
'            
'            Graphics g=null;
'            IntPtr hdc= IntPtr.Zero;
'            try
'            {
'
'                if (pr != null)
'                {
'                    g = pr.CreateMeasurementGraphics();
'                    hdc = g.GetHdc();
'                    return (int)(GetDeviceCaps(hdc, 8)/25.375f);
'                }
'                else
'                    return 8;
'            }
'            finally
'            {
'                if(g!=null)
'                    g.ReleaseHdc(hdc);
'            }
            If pr IsNot Nothing Then
                Return CInt(Math.Truncate(pr.DefaultPageSettings.PrinterResolution.X/25.375F))
            End If

            Return 8
        End Function

        ''' <summary>
        '''     Ends the document printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "EndDocPrinter", SetLastError := True, ExactSpelling := True,
                 CallingConvention := CallingConvention.StdCall)>
        Public Shared Function EndDocPrinter(hPrinter As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     Ends the page printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "EndPagePrinter", SetLastError := True, ExactSpelling := True,
                 CallingConvention := CallingConvention.StdCall)>
        Public Shared Function EndPagePrinter(hPrinter As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     Opens the printer.
        ''' </summary>
        ''' <param name="szPrinter">The sz printer.</param>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <param name="pd">The pd.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "OpenPrinterA", SetLastError := True, CharSet := CharSet.Ansi,
                 ExactSpelling := True, CallingConvention := CallingConvention.StdCall)>
        Public Shared Function OpenPrinter(szPrinter As String, <Out> ByRef hPrinter As IntPtr, pd As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     SendBytesToPrinter()
        '''     When the function is given a printer name and an unmanaged array
        '''     of bytes, the function sends those bytes to the print queue.
        '''     Returns true on success, false on failure.
        ''' </summary>
        ''' <param name="szPrinterName">Name of the sz printer.</param>
        ''' <param name="pBytes">The p bytes.</param>
        ''' <param name="dwCount">The dw count.</param>
        ''' <returns></returns>
        Public Shared Function SendBytesToPrinter(szPrinterName As String, pBytes As IntPtr, dwCount As Integer) _
            As Boolean
            Dim di = New DocInfoA()
            Dim bSuccess = False ' Assume failure unless you specifically succeed.

            di.DocName = "My C#.NET RAW Document"
            di.DataType = "RAW"

            ' Open the printer.
            Dim hPrinter As Object
            If OpenPrinter(szPrinterName.Normalize(), hPrinter, IntPtr.Zero) Then
                ' Start a document.
                If StartDocPrinter(hPrinter, 1, di) Then
                    ' Start a page.
                    If StartPagePrinter(hPrinter) Then
                        ' Write your bytes.
'INSTANT VB NOTE: An underscore by itself is not a valid identifier in VB:
'ORIGINAL LINE: bSuccess = WritePrinter(hPrinter, pBytes, dwCount, out _);
                        bSuccess = WritePrinter(hPrinter, pBytes, dwCount, underscore)
                        EndPagePrinter(hPrinter)
                    End If

                    EndDocPrinter(hPrinter)
                End If

                ClosePrinter(hPrinter)
            End If

            ' If you did not succeed, GetLastError may give more information
            ' about why not.
            If bSuccess = False Then
                Marshal.GetLastWin32Error()
            End If

            Return bSuccess
        End Function

        ''' <summary>
        '''     Sends the file to printer.
        ''' </summary>
        ''' <param name="szPrinterName">Name of the sz printer.</param>
        ''' <param name="szFileName">Name of the sz file.</param>
        ''' <returns></returns>
        Public Shared Function SendFileToPrinter(szPrinterName As String, szFileName As String) As Boolean
            ' Open the file.
            Dim fs = New FileStream(szFileName, FileMode.Open)
            ' Create a BinaryReader on the file.
            Dim br = New BinaryReader(fs)
            ' Dim an array of bytes big enough to hold the file's contents.
            Dim bytes = New Byte(fs.Length - 1) {}
            Dim bSuccess = False
            ' Your unmanaged pointer.
            Dim pUnmanagedBytes = New IntPtr(0)
            Dim nLength As Integer

            nLength = Convert.ToInt32(fs.Length)

            ' Read the contents of the file into the array.
            bytes = br.ReadBytes(nLength)
            ' Allocate some unmanaged memory for those bytes.
            pUnmanagedBytes = Marshal.AllocCoTaskMem(nLength)
            ' Copy the managed byte array into the unmanaged array.
            Marshal.Copy(bytes, 0, pUnmanagedBytes, nLength)
            ' Send the unmanaged bytes to the printer.
            bSuccess = SendBytesToPrinter(szPrinterName, pUnmanagedBytes, nLength)
            ' Free the unmanaged memory that you allocated earlier.
            Marshal.FreeCoTaskMem(pUnmanagedBytes)
            Return bSuccess
        End Function

        ''' <summary>
        '''     Sends the string to printer.
        ''' </summary>
        ''' <param name="szPrinterName">Name of the sz printer.</param>
        ''' <param name="szString">The sz string.</param>
        ''' <returns></returns>
        Public Shared Function SendStringToPrinter(szPrinterName As String, szString As String) As Boolean
            Dim pBytes As IntPtr
            Dim dwCount As Integer
            ' How many characters are in the string?
            dwCount = szString.Length
            ' Assume that the printer is expecting ANSI text, and then convert
            ' the string to ANSI text.
            pBytes = Marshal.StringToCoTaskMemAnsi(szString)
            ' Send the converted ANSI string to the printer.
            SendBytesToPrinter(szPrinterName, pBytes, dwCount)
            Marshal.FreeCoTaskMem(pBytes)
            Return True
        End Function

        ''' <summary>
        '''     Starts the document printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <param name="level">The level.</param>
        ''' <param name="di">The di.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "StartDocPrinterA", SetLastError := True, CharSet := CharSet.Ansi,
                 ExactSpelling := True, CallingConvention := CallingConvention.StdCall)>
        Public Shared Function StartDocPrinter(hPrinter As IntPtr, level As Integer,
                                               <[In]><MarshalAs(UnmanagedType.LPStruct)> di As DocInfoA) As Boolean
        End Function

        ''' <summary>
        '''     Starts the page printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "StartPagePrinter", SetLastError := True, ExactSpelling := True,
                 CallingConvention := CallingConvention.StdCall)>
        Public Shared Function StartPagePrinter(hPrinter As IntPtr) As Boolean
        End Function

        ''' <summary>
        '''     Writes the printer.
        ''' </summary>
        ''' <param name="hPrinter">The h printer.</param>
        ''' <param name="pBytes">The p bytes.</param>
        ''' <param name="dwCount">The dw count.</param>
        ''' <param name="dwWritten">The dw written.</param>
        ''' <returns></returns>
        <
            DllImport _
                ("winspool.Drv", EntryPoint := "WritePrinter", SetLastError := True, ExactSpelling := True,
                 CallingConvention := CallingConvention.StdCall)>
        Public Shared Function WritePrinter(hPrinter As IntPtr, pBytes As IntPtr, dwCount As Integer,
                                            <Out> ByRef dwWritten As Integer) As Boolean
        End Function

        ''' <summary>
        '''     Gets the device caps.
        ''' </summary>
        ''' <param name="hdc">The HDC.</param>
        ''' <param name="capindex">The capindex.</param>
        ''' <returns></returns>
        <DllImport("gdi32.dll")>
        Private Shared Function GetDeviceCaps(hdc As IntPtr, capindex As Integer) As Integer
        End Function
    End Class
End Namespace