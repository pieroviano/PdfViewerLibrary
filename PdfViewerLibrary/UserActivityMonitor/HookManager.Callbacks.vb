Imports System
Imports System.ComponentModel
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Namespace PdfViewerLibrary.UserActivityMonitor
    Public Module HookManager
        ''' <summary>
        '''     The CallWndProc hook procedure is an application-defined or library-defined callback
        '''     function used with the SetWindowsHookEx function. The HOOKPROC type defines a pointer
        '''     to this callback function. CallWndProc is a placeholder for the application-defined
        '''     or library-defined function name.
        ''' </summary>
        ''' <param name="nCode">
        '''     [in] Specifies whether the hook procedure must process the message.
        '''     If nCode is HC_ACTION, the hook procedure must process the message.
        '''     If nCode is less than zero, the hook procedure must pass the message to the
        '''     CallNextHookEx function without further processing and must return the
        '''     value returned by CallNextHookEx.
        ''' </param>
        ''' <param name="wParam">
        '''     [in] Specifies whether the message was sent by the current thread.
        '''     If the message was sent by the current thread, it is nonzero; otherwise, it is zero.
        ''' </param>
        ''' <param name="lParam">
        '''     [in] Pointer to a CWPSTRUCT structure that contains details about the message.
        ''' </param>
        ''' <returns>
        '''     If nCode is less than zero, the hook procedure must return the value returned by CallNextHookEx.
        '''     If nCode is greater than or equal to zero, it is highly recommended that you call CallNextHookEx
        '''     and return the value it returns; otherwise, other applications that have installed WH_CALLWNDPROC
        '''     hooks will not receive hook notifications and may behave incorrectly as a result. If the hook
        '''     procedure does not call CallNextHookEx, the return value should be zero.
        ''' </returns>
        ''' <remarks>
        '''     http://msdn.microsoft.com/library/default.asp?url=/library/en-us/winui/winui/windowsuserinterface/windowing/hooks/hookreference/hookfunctions/callwndproc.asp
        ''' </remarks>
        Private Delegate Function HookProc(nCode As Integer, wParam As Integer, lParam As IntPtr) As Integer

        '##############################################################################

#Region "Mouse hook processing"

        ''' <summary>
        '''     This field is not objectively needed but we need to keep a reference on a delegate which will be
        '''     passed to unmanaged code. To avoid GC to clean it up.
        '''     When passing delegates to unmanaged code, they must be kept alive by the managed application
        '''     until it is guaranteed that they will never be called.
        ''' </summary>
        Private s_MouseDelegate As HookProc

        ''' <summary>
        '''     Stores the handle to the mouse hook procedure.
        ''' </summary>
        Private s_MouseHookHandle As Integer

        Private m_OldX As Integer
        Private m_OldY As Integer

        ''' <summary>
        '''     A callback function which will be called every Time a mouse activity detected.
        ''' </summary>
        ''' <param name="nCode">
        '''     [in] Specifies whether the hook procedure must process the message.
        '''     If nCode is HC_ACTION, the hook procedure must process the message.
        '''     If nCode is less than zero, the hook procedure must pass the message to the
        '''     CallNextHookEx function without further processing and must return the
        '''     value returned by CallNextHookEx.
        ''' </param>
        ''' <param name="wParam">
        '''     [in] Specifies whether the message was sent by the current thread.
        '''     If the message was sent by the current thread, it is nonzero; otherwise, it is zero.
        ''' </param>
        ''' <param name="lParam">
        '''     [in] Pointer to a CWPSTRUCT structure that contains details about the message.
        ''' </param>
        ''' <returns>
        '''     If nCode is less than zero, the hook procedure must return the value returned by CallNextHookEx.
        '''     If nCode is greater than or equal to zero, it is highly recommended that you call CallNextHookEx
        '''     and return the value it returns; otherwise, other applications that have installed WH_CALLWNDPROC
        '''     hooks will not receive hook notifications and may behave incorrectly as a result. If the hook
        '''     procedure does not call CallNextHookEx, the return value should be zero.
        ''' </returns>
        Private Function MouseHookProc(nCode As Integer, wParam As Integer, lParam As IntPtr) As Integer
            If nCode >= 0 Then
                'Marshall the data from callback.
                Dim mouseHookStruct = DirectCast(Marshal.PtrToStructure(lParam, GetType(MouseLLHookStruct)),
                                                 MouseLLHookStruct)

                'detect button clicked
                Dim button = MouseButtons.None
                Dim mouseDelta As Short = 0
                Dim clickCount = 0
                Dim mouseDown = False
                Dim mouseUp = False

                Select Case wParam
                    Case WM_LBUTTONDOWN
                        mouseDown = True
                        button = MouseButtons.Left
                        clickCount = 1
                    Case WM_LBUTTONUP
                        mouseUp = True
                        button = MouseButtons.Left
                        clickCount = 1
                    Case WM_LBUTTONDBLCLK
                        button = MouseButtons.Left
                        clickCount = 2
                    Case WM_RBUTTONDOWN
                        mouseDown = True
                        button = MouseButtons.Right
                        clickCount = 1
                    Case WM_RBUTTONUP
                        mouseUp = True
                        button = MouseButtons.Right
                        clickCount = 1
                    Case WM_RBUTTONDBLCLK
                        button = MouseButtons.Right
                        clickCount = 2
                    Case WM_MOUSEWHEEL
                        'If the message is WM_MOUSEWHEEL, the high-order word of MouseData member is the wheel delta. 
                        'One wheel click is defined as WHEEL_DELTA, which is 120. 
                        '(value >> 16) & 0xffff; retrieves the high-order word from the given 32-bit value
                        Try
                            mouseDelta = CShort((mouseHookStruct.MouseData >> 16) And &Hffff)
                        Catch e1 As Exception
                        End Try


                        'TODO: X BUTTONS (I havent them so was unable to test)
                        'If the message is WM_XBUTTONDOWN, WM_XBUTTONUP, WM_XBUTTONDBLCLK, WM_NCXBUTTONDOWN, WM_NCXBUTTONUP, 
                        'or WM_NCXBUTTONDBLCLK, the high-order word specifies which X button was pressed or released, 
                        'and the low-order word is reserved. This value can be one or more of the following values. 
                        'Otherwise, MouseData is not used. 
                End Select

                'generate event 
                Dim e = New MouseEventExtArgs(button, clickCount, mouseHookStruct.Point.X, mouseHookStruct.Point.Y,
                                              mouseDelta)

                'Mouse up
                If s_MouseUpEvent IsNot Nothing AndAlso mouseUp Then
                    s_MouseUpEvent.Invoke(Nothing, e)
                End If

                'Mouse down
                If s_MouseDownEvent IsNot Nothing AndAlso mouseDown Then
                    s_MouseDownEvent.Invoke(Nothing, e)
                End If

                'If someone listens to click and a click is heppened
                If s_MouseClickEvent IsNot Nothing AndAlso clickCount > 0 Then
                    s_MouseClickEvent.Invoke(Nothing, e)
                End If

                'If someone listens to click and a click is heppened
                If s_MouseClickExtEvent IsNot Nothing AndAlso clickCount > 0 Then
                    s_MouseClickExtEvent.Invoke(Nothing, e)
                End If

                'If someone listens to double click and a click is heppened
                If s_MouseDoubleClickEvent IsNot Nothing AndAlso clickCount = 2 Then
                    s_MouseDoubleClickEvent.Invoke(Nothing, e)
                End If

                'Wheel was moved
                If s_MouseWheelEvent IsNot Nothing AndAlso mouseDelta <> 0 Then
                    s_MouseWheelEvent.Invoke(Nothing, e)
                End If

                'If someone listens to move and there was a change in coordinates raise move event
                If _
                    (s_MouseMoveEvent IsNot Nothing OrElse s_MouseMoveExtEvent IsNot Nothing) AndAlso
                    (m_OldX <> mouseHookStruct.Point.X OrElse m_OldY <> mouseHookStruct.Point.Y) Then
                    m_OldX = mouseHookStruct.Point.X
                    m_OldY = mouseHookStruct.Point.Y
                    If s_MouseMoveEvent IsNot Nothing Then
                        s_MouseMoveEvent.Invoke(Nothing, e)
                    End If

                    If s_MouseMoveExtEvent IsNot Nothing Then
                        s_MouseMoveExtEvent.Invoke(Nothing, e)
                    End If
                End If

                If e.Handled Then
                    Return - 1
                End If
            End If

            'call next hook
            Return CallNextHookEx(s_MouseHookHandle, nCode, wParam, lParam)
        End Function

        Private Sub EnsureSubscribedToGlobalMouseEvents()
            ' install Mouse hook only if it is not installed and must be installed
            If s_MouseHookHandle = 0 Then
                'See comment of this field. To avoid GC to clean it up.
                s_MouseDelegate = AddressOf MouseHookProc
                'install hook
                s_MouseHookHandle = SetWindowsHookEx(WH_MOUSE_LL, s_MouseDelegate, Hinstance, 0)
                'If SetWindowsHookEx fails.
                If s_MouseHookHandle = 0 Then
                    'Returns the error code returned by the last unmanaged function called using platform invoke that has the DllImportAttribute.SetLastError flag set. 
                    Dim errorCode = Marshal.GetLastWin32Error()
                    'do cleanup

                    'Initializes and throws a new instance of the Win32Exception class with the specified error. 
                    Throw New Win32Exception(errorCode)
                End If
            End If
        End Sub

        ''' <summary>
        '''     Gets or sets the hinstance.
        ''' </summary>
        ''' <value>
        '''     The hinstance.
        ''' </value>
        Public Property Hinstance As IntPtr

        Private Sub TryUnsubscribeFromGlobalMouseEvents()
            'if no subsribers are registered unsubsribe from hook
            If _
                s_MouseClickEvent Is Nothing AndAlso s_MouseDownEvent Is Nothing AndAlso s_MouseMoveEvent Is Nothing AndAlso
                s_MouseUpEvent Is Nothing AndAlso s_MouseClickExtEvent Is Nothing AndAlso s_MouseMoveExtEvent Is Nothing AndAlso
                s_MouseWheelEvent Is Nothing Then
                ForceUnsunscribeFromGlobalMouseEvents()
            End If
        End Sub

        Private Sub ForceUnsunscribeFromGlobalMouseEvents()
            If s_MouseHookHandle <> 0 Then
                'uninstall hook
                Dim result = UnhookWindowsHookEx(s_MouseHookHandle)
                'reset invalid handle
                s_MouseHookHandle = 0
                'Free up for GC
                s_MouseDelegate = Nothing
                'if failed and exception must be thrown
                If result = 0 Then
                    'Returns the error code returned by the last unmanaged function called using platform invoke that has the DllImportAttribute.SetLastError flag set. 
                    Dim errorCode = Marshal.GetLastWin32Error()
                    'Initializes and throws a new instance of the Win32Exception class with the specified error. 
                    Throw New Win32Exception(errorCode)
                End If
            End If
        End Sub

#End Region

        '##############################################################################

#Region "Keyboard hook processing"

        ''' <summary>
        '''     This field is not objectively needed but we need to keep a reference on a delegate which will be
        '''     passed to unmanaged code. To avoid GC to clean it up.
        '''     When passing delegates to unmanaged code, they must be kept alive by the managed application
        '''     until it is guaranteed that they will never be called.
        ''' </summary>
        Private s_KeyboardDelegate As HookProc

        ''' <summary>
        '''     Stores the handle to the Keyboard hook procedure.
        ''' </summary>
        Private s_KeyboardHookHandle As Integer

        ''' <summary>
        '''     Initializes the <see cref="HookManager" /> class.
        ''' </summary>
        Sub New()
            If EntryAssembly IsNot Nothing Then
                Hinstance = Marshal.GetHINSTANCE(EntryAssembly.GetModules()(0))
            End If
        End Sub

        ''' <summary>
        '''     A callback function which will be called every Time a keyboard activity detected.
        ''' </summary>
        ''' <param name="nCode">
        '''     [in] Specifies whether the hook procedure must process the message.
        '''     If nCode is HC_ACTION, the hook procedure must process the message.
        '''     If nCode is less than zero, the hook procedure must pass the message to the
        '''     CallNextHookEx function without further processing and must return the
        '''     value returned by CallNextHookEx.
        ''' </param>
        ''' <param name="wParam">
        '''     [in] Specifies whether the message was sent by the current thread.
        '''     If the message was sent by the current thread, it is nonzero; otherwise, it is zero.
        ''' </param>
        ''' <param name="lParam">
        '''     [in] Pointer to a CWPSTRUCT structure that contains details about the message.
        ''' </param>
        ''' <returns>
        '''     If nCode is less than zero, the hook procedure must return the value returned by CallNextHookEx.
        '''     If nCode is greater than or equal to zero, it is highly recommended that you call CallNextHookEx
        '''     and return the value it returns; otherwise, other applications that have installed WH_CALLWNDPROC
        '''     hooks will not receive hook notifications and may behave incorrectly as a result. If the hook
        '''     procedure does not call CallNextHookEx, the return value should be zero.
        ''' </returns>
        Private Function KeyboardHookProc(nCode As Integer, wParam As Integer, lParam As IntPtr) As Integer
            'indicates if any of underlaing events set e.Handled flag
            Dim handled = False

            If nCode >= 0 Then
                'read structure KeyboardHookStruct at lParam
                Dim MyKeyboardHookStruct = DirectCast(Marshal.PtrToStructure(lParam, GetType(KeyboardHookStruct)),
                                                      KeyboardHookStruct)
                'raise KeyDown
                If s_KeyDownEvent IsNot Nothing AndAlso (wParam = WM_KEYDOWN OrElse wParam = WM_SYSKEYDOWN) Then
                    Dim keyData = CType(MyKeyboardHookStruct.VirtualKeyCode, Keys)
                    Dim e = New KeyEventArgs(keyData)
                    s_KeyDownEvent.Invoke(Nothing, e)
                    handled = e.Handled
                End If

                ' raise KeyPress
                If s_KeyPressEvent IsNot Nothing AndAlso wParam = WM_KEYDOWN Then
                    Dim isDownShift = If((GetKeyState(VK_SHIFT) And &H80) = &H80, True, False)
                    Dim isDownCapslock = If(GetKeyState(VK_CAPITAL) <> 0, True, False)

                    Dim keyState = New Byte(255) {}
                    GetKeyboardState(keyState)
                    Dim inBuffer = New Byte(1) {}
                    If _
                        ToAscii(MyKeyboardHookStruct.VirtualKeyCode, MyKeyboardHookStruct.ScanCode, keyState, inBuffer,
                                MyKeyboardHookStruct.Flags) = 1 Then
                        Dim key = ChrW(inBuffer(0))
                        If isDownCapslock Xor isDownShift AndAlso Char.IsLetter(key) Then
                            key = Char.ToUpper(key)
                        End If

                        Dim e = New KeyPressEventArgs(key)
                        s_KeyPressEvent.Invoke(Nothing, e)
                        handled = handled OrElse e.Handled
                    End If
                End If

                ' raise KeyUp
                If s_KeyUpEvent IsNot Nothing AndAlso (wParam = WM_KEYUP OrElse wParam = WM_SYSKEYUP) Then
                    Dim keyData = CType(MyKeyboardHookStruct.VirtualKeyCode, Keys)
                    Dim e = New KeyEventArgs(keyData)
                    s_KeyUpEvent.Invoke(Nothing, e)
                    handled = handled OrElse e.Handled
                End If
            End If

            'if event handled in application do not handoff to other listeners
            If handled Then
                Return - 1
            End If

            'forward to other application
            Return CallNextHookEx(s_KeyboardHookHandle, nCode, wParam, lParam)
        End Function

        Private Sub EnsureSubscribedToGlobalKeyboardEvents()
            ' install Keyboard hook only if it is not installed and must be installed
            If s_KeyboardHookHandle = 0 Then
                'See comment of this field. To avoid GC to clean it up.
                s_KeyboardDelegate = AddressOf KeyboardHookProc
                'install hook
                s_KeyboardHookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, s_KeyboardDelegate, Hinstance, 0)
                'If SetWindowsHookEx fails.
                If s_KeyboardHookHandle = 0 Then
                    'Returns the error code returned by the last unmanaged function called using platform invoke that has the DllImportAttribute.SetLastError flag set. 
                    Dim errorCode = Marshal.GetLastWin32Error()
                    'do cleanup

                    'Initializes and throws a new instance of the Win32Exception class with the specified error. 
                    Throw New Win32Exception(errorCode)
                End If
            End If
        End Sub

        ''' <summary>
        '''     Gets or sets the entry assembly.
        ''' </summary>
        ''' <value>
        '''     The entry assembly.
        ''' </value>
        Public Property EntryAssembly As Assembly = Assembly.GetEntryAssembly()

        Private Sub TryUnsubscribeFromGlobalKeyboardEvents()
            'if no subsribers are registered unsubsribe from hook
            If s_KeyDownEvent Is Nothing AndAlso s_KeyUpEvent Is Nothing AndAlso s_KeyPressEvent Is Nothing Then
                ForceUnsunscribeFromGlobalKeyboardEvents()
            End If
        End Sub

        Private Sub ForceUnsunscribeFromGlobalKeyboardEvents()
            If s_KeyboardHookHandle <> 0 Then
                'uninstall hook
                Dim result = UnhookWindowsHookEx(s_KeyboardHookHandle)
                'reset invalid handle
                s_KeyboardHookHandle = 0
                'Free up for GC
                s_KeyboardDelegate = Nothing
                'if failed and exception must be thrown
                If result = 0 Then
                    'Returns the error code returned by the last unmanaged function called using platform invoke that has the DllImportAttribute.SetLastError flag set. 
                    Dim errorCode = Marshal.GetLastWin32Error()
                    'Initializes and throws a new instance of the Win32Exception class with the specified error. 
                    Throw New Win32Exception(errorCode)
                End If
            End If
        End Sub

#End Region
    End Module
End Namespace