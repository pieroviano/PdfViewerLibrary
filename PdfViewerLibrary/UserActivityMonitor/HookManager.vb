Imports System
Imports System.Windows.Forms

Namespace PdfViewerLibrary.UserActivityMonitor
    ''' <summary>
    '''     This class monitors all mouse activities globally (also outside of the application)
    '''     and provides appropriate events.
    ''' </summary>
    Partial Public Class HookManager
        '################################################################

#Region "Mouse events"

        Private Shared Event s_MouseMove As MouseEventHandler

        ''' <summary>
        '''     Occurs when the mouse pointer is moved.
        ''' </summary>
        Public Shared Custom Event MouseMove As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseMove, value
            End AddHandler

            RemoveHandler(ByVal value As MouseEventHandler)
                RemoveHandler s_MouseMove, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
                RaiseEvent s_MouseMove(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseMoveExt As EventHandler(Of MouseEventExtArgs)

        ''' <summary>
        '''     Occurs when the mouse pointer is moved.
        ''' </summary>
        ''' <remarks>
        '''     This event provides extended arguments of type <see cref="MouseEventArgs" /> enabling you to
        '''     supress further processing of mouse movement in other applications.
        ''' </remarks>
        Public Shared Custom Event MouseMoveExt As EventHandler(Of MouseEventExtArgs)
            AddHandler(ByVal value As EventHandler(Of MouseEventExtArgs))
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseMoveExt, value
            End AddHandler

            RemoveHandler(ByVal value As EventHandler(Of MouseEventExtArgs))
                RemoveHandler s_MouseMoveExt, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As MouseEventExtArgs)
                RaiseEvent s_MouseMoveExt(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseClick As MouseEventHandler

        ''' <summary>
        '''     Occurs when a click was performed by the mouse.
        ''' </summary>
        Public Shared Custom Event MouseClick As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseClick, value
            End AddHandler
            RemoveHandler(ByVal value As MouseEventHandler)
                RemoveHandler s_MouseClick, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
                RaiseEvent s_MouseClick(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseClickExt As EventHandler(Of MouseEventExtArgs)

        ''' <summary>
        '''     Occurs when a click was performed by the mouse.
        ''' </summary>
        ''' <remarks>
        '''     This event provides extended arguments of type <see cref="MouseEventArgs" /> enabling you to
        '''     supress further processing of mouse click in other applications.
        ''' </remarks>
        Public Shared Custom Event MouseClickExt As EventHandler(Of MouseEventExtArgs)
            AddHandler(ByVal value As EventHandler(Of MouseEventExtArgs))
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseClickExt, value
            End AddHandler
            RemoveHandler(ByVal value As EventHandler(Of MouseEventExtArgs))
                RemoveHandler s_MouseClickExt, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As MouseEventExtArgs)
                RaiseEvent s_MouseClickExt(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseDown As MouseEventHandler

        ''' <summary>
        '''     Occurs when the mouse a mouse button is pressed.
        ''' </summary>
        Public Shared Custom Event MouseDown As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseDown, value
            End AddHandler
            RemoveHandler(ByVal value As MouseEventHandler)
                RemoveHandler s_MouseDown, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
                RaiseEvent s_MouseDown(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseUp As MouseEventHandler

        ''' <summary>
        '''     Occurs when a mouse button is released.
        ''' </summary>
        Public Shared Custom Event MouseUp As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseUp, value
            End AddHandler
            RemoveHandler(ByVal value As MouseEventHandler)
                RemoveHandler s_MouseUp, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
                RaiseEvent s_MouseUp(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_MouseWheel As MouseEventHandler

        ''' <summary>
        '''     Occurs when the mouse wheel moves.
        ''' </summary>
        Public Custom Event MouseWheel As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                EnsureSubscribedToGlobalMouseEvents()
                AddHandler s_MouseWheel, value
            End AddHandler
            RemoveHandler(ByVal value As MouseEventHandler)
                RemoveHandler s_MouseWheel, value
                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
                RaiseEvent s_MouseWheel(sender, e)
            End RaiseEvent
        End Event


        Private Shared Event s_MouseDoubleClick As MouseEventHandler

        'The double click event will not be provided directly from hook.
        'To fire the double click event wee need to monitor mouse up event and when it occures 
        'Two times during the time interval which is defined in Windows as a doble click time
        'we fire this event.

        ''' <summary>
        '''     Occurs when a double clicked was performed by the mouse.
        ''' </summary>
        Public Shared Custom Event MouseDoubleClick As MouseEventHandler
            AddHandler(ByVal value As MouseEventHandler)
                '                 EnsureSubscribedToGlobalMouseEvents();
                '                 if (s_MouseDoubleClick == null)
                '                 {
                '                     //We create a timer to monitor interval between two clicks
                '                     s_DoubleClickTimer = new Timer
                '                     {
                '                         //This interval will be set to the value we retrive from windows. This is a windows setting from contro planel.
                '                         Interval = GetDoubleClickTime(),
                '                         //We do not start timer yet. It will be start when the click occures.
                '                         Enabled = false
                '                     };
                '                     //We define the callback function for the timer
                '                     s_DoubleClickTimer.Tick += DoubleClickTimeElapsed;
                '                     //We start to monitor mouse up event.
                '                     MouseUp += OnMouseUp;
                '                 }
                '                 s_MouseDoubleClick += value;
            End AddHandler
            RemoveHandler(ByVal value As MouseEventHandler)
                If s_MouseDoubleClickEvent IsNot Nothing Then
                    RemoveHandler s_MouseDoubleClick, value
                    If s_MouseDoubleClickEvent Is Nothing Then
                        'Stop monitoring mouse up
                        RemoveHandler MouseUp, AddressOf OnMouseUp
                        'Dispose the timer
                        RemoveHandler s_DoubleClickTimer.Tick, AddressOf DoubleClickTimeElapsed
                        s_DoubleClickTimer = Nothing
                    End If
                End If

                TryUnsubscribeFromGlobalMouseEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.MouseEventArgs)
            End RaiseEvent
        End Event

        'This field remembers mouse button pressed because in addition to the short interval it must be also the same button.
        Private Shared s_PrevClickedButton As MouseButtons

        'The timer to monitor time interval between two clicks.
        Private Shared s_DoubleClickTimer As Timer

        Private Shared Sub DoubleClickTimeElapsed(ByVal sender As Object, ByVal e As EventArgs)
            'Timer is alapsed and no second click ocuured
            s_DoubleClickTimer.Enabled = False
            s_PrevClickedButton = MouseButtons.None
        End Sub

        ''' <summary>
        '''     This method is designed to monitor mouse clicks in order to fire a double click event if interval between
        '''     clicks was short enaugh.
        ''' </summary>
        ''' <param name="sender">Is always null</param>
        ''' <param name="e">Some information about click heppened.</param>
        Private Shared Sub OnMouseUp(ByVal sender As Object, ByVal e As MouseEventArgs)
            'This should not heppen
            If e.Clicks < 1 Then
                Return
            End If

            'If the secon click heppened on the same button
            If e.Button.Equals(s_PrevClickedButton) Then
                If s_MouseDoubleClickEvent IsNot Nothing Then
                    s_MouseDoubleClickEvent.Invoke(Nothing, e)
                End If

                'Stop timer
                s_DoubleClickTimer.Enabled = False
                s_PrevClickedButton = MouseButtons.None
            Else
                'If it was the firts click start the timer
                s_DoubleClickTimer.Enabled = True
                s_PrevClickedButton = e.Button
            End If
        End Sub

#End Region

        '################################################################

#Region "Keyboard events"

        Private Shared Event s_KeyPress As KeyPressEventHandler

        ''' <summary>
        '''     Occurs when a key is pressed.
        ''' </summary>
        ''' <remarks>
        '''     Key events occur in the following order:
        '''     <list type="number">
        '''         <item>KeyDown</item>
        '''         <item>KeyPress</item>
        '''         <item>KeyUp</item>
        '''     </list>
        '''     The KeyPress event is not raised by noncharacter keys; however, the noncharacter keys do raise the KeyDown and
        '''     KeyUp events.
        '''     Use the KeyChar property to sample keystrokes at run time and to consume or modify a subset of common keystrokes.
        '''     To handle keyboard events only in your application and not enable other applications to receive keyboard events,
        '''     set the KeyPressEventArgs.Handled property in your form's KeyPress event-handling method to <b>true</b>.
        ''' </remarks>
        Public Shared Custom Event KeyPress As KeyPressEventHandler
            AddHandler(ByVal value As KeyPressEventHandler)
                EnsureSubscribedToGlobalKeyboardEvents()
                AddHandler s_KeyPress, value
            End AddHandler
            RemoveHandler(ByVal value As KeyPressEventHandler)
                RemoveHandler s_KeyPress, value
                TryUnsubscribeFromGlobalKeyboardEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyPressEventArgs)
                RaiseEvent s_KeyPress(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_KeyUp As KeyEventHandler

        ''' <summary>
        '''     Occurs when a key is released.
        ''' </summary>
        Public Shared Custom Event KeyUp As KeyEventHandler
            AddHandler(ByVal value As KeyEventHandler)
                EnsureSubscribedToGlobalKeyboardEvents()
                AddHandler s_KeyUp, value
            End AddHandler
            RemoveHandler(ByVal value As KeyEventHandler)
                RemoveHandler s_KeyUp, value
                TryUnsubscribeFromGlobalKeyboardEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyEventArgs)
                RaiseEvent s_KeyUp(sender, e)
            End RaiseEvent
        End Event

        Private Shared Event s_KeyDown As KeyEventHandler

        ''' <summary>
        '''     Occurs when a key is preseed.
        ''' </summary>
        Public Shared Custom Event KeyDown As KeyEventHandler
            AddHandler(ByVal value As KeyEventHandler)
                EnsureSubscribedToGlobalKeyboardEvents()
                AddHandler s_KeyDown, value
            End AddHandler
            RemoveHandler(ByVal value As KeyEventHandler)
                RemoveHandler s_KeyDown, value
                TryUnsubscribeFromGlobalKeyboardEvents()
            End RemoveHandler
            RaiseEvent(ByVal sender As System.Object, ByVal e As System.Windows.Forms.KeyEventArgs)
                RaiseEvent s_KeyDown(sender, e)
            End RaiseEvent
        End Event

#End Region
    End Class
End Namespace