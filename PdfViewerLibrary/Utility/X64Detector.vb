Imports System
Imports System.Diagnostics
Imports System.Runtime.InteropServices

Namespace PdfViewerLibrary.Utility
    ''' <summary>
    '''     X64Detector class
    ''' </summary>
    Public Module X64Detector
        ''' <summary>
        '''     Gets a value indicating whether [is64 bit process].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [is64 bit process]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property Is64BitProcess As Boolean = IntPtr.Size = 8

        ''' <summary>
        '''     Gets a value indicating whether [is64 bit].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [is64 bit]; otherwise, <c>false</c>.
        ''' </value>
        Public ReadOnly Property Is64Bit As Boolean = Is64BitProcess OrElse InternalCheckIsWow64

        ''' <summary>
        '''     Gets a value indicating whether [internal check is wow64].
        ''' </summary>
        ''' <value>
        '''     <c>true</c> if [internal check is wow64]; otherwise, <c>false</c>.
        ''' </value>
        Private ReadOnly Property InternalCheckIsWow64 As Boolean
            Get
                If _
                    Environment.OSVersion.Version.Major = 5 AndAlso Environment.OSVersion.Version.Minor >= 1 OrElse
                    Environment.OSVersion.Version.Major >= 6 Then
                    Using p = Process.GetCurrentProcess()
                        Dim retVal As Boolean = Nothing
                        If Not IsWow64Process(p.Handle, retVal) Then
                            Return False
                        End If

                        Return retVal
                    End Using
                End If

                Return False
            End Get
        End Property

        <DllImport("kernel32.dll", SetLastError := True, CallingConvention := CallingConvention.Winapi)>
        Private Function IsWow64Process(<[In]> hProcess As IntPtr, <Out> ByRef wow64Process As Boolean) _
            As <MarshalAs(UnmanagedType.Bool)> Boolean
        End Function
    End Module
End Namespace