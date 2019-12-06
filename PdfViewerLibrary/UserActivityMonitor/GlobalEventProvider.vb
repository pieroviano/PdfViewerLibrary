Imports System
Imports System.ComponentModel
Imports System.Windows.Forms

Namespace PdfViewerLibrary.UserActivityMonitor
    ''' <summary>
    '''     This component monitors all mouse activities globally (also outside of the application)
    '''     and provides appropriate events.
    ''' </summary>
    Friend Class GlobalEventProvider
        Inherits Component

        ''' <summary>
        '''     This component raises events. The value is always true.
        ''' </summary>
        Protected Overrides ReadOnly Property CanRaiseEvents As Boolean
            Get
                Return True
            End Get
        End Property

        '################################################################

#Region "Mouse events"

        Private Event m_MouseMove As MouseEventHandler

        ''' <summary>
        '''     Occurs when the mouse pointer is moved.
        ''' </summary>
        Public Custom Event MouseMove As MouseEventHandler
            AddHandler(value As MouseEventHandler)
                If m_MouseMoveEvent Is Nothing Then
                    AddHandler HookManager.MouseMove, AddressOf HookManager_MouseMove
                End If

                AddHandler m_MouseMove, value
            End AddHandler

            RemoveHandler(value As MouseEventHandler)
                RemoveHandler m_MouseMove, value
                If m_MouseMoveEvent Is Nothing Then
                    RemoveHandler HookManager.MouseMove, AddressOf HookManager_MouseMove
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As MouseEventArgs)
                RaiseEvent m_MouseMove(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseMove(sender As Object, e As MouseEventArgs)
            If m_MouseMoveEvent IsNot Nothing Then
                m_MouseMoveEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_MouseClick As MouseEventHandler

        ''' <summary>
        '''     Occurs when a click was performed by the mouse.
        ''' </summary>
        Public Custom Event MouseClick As MouseEventHandler
            AddHandler(value As MouseEventHandler)
                If m_MouseClickEvent Is Nothing Then
                    AddHandler HookManager.MouseClick, AddressOf HookManager_MouseClick
                End If

                AddHandler m_MouseClick, value
            End AddHandler

            RemoveHandler(value As MouseEventHandler)
                RemoveHandler m_MouseClick, value
                If m_MouseClickEvent Is Nothing Then
                    RemoveHandler HookManager.MouseClick, AddressOf HookManager_MouseClick
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As MouseEventArgs)
                RaiseEvent m_MouseClick(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseClick(sender As Object, e As MouseEventArgs)
            If m_MouseClickEvent IsNot Nothing Then
                m_MouseClickEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_MouseDown As MouseEventHandler

        ''' <summary>
        '''     Occurs when the mouse a mouse button is pressed.
        ''' </summary>
        Public Custom Event MouseDown As MouseEventHandler
            AddHandler(value As MouseEventHandler)
                If m_MouseDownEvent Is Nothing Then
                    AddHandler HookManager.MouseDown, AddressOf HookManager_MouseDown
                End If

                AddHandler m_MouseDown, value
            End AddHandler

            RemoveHandler(value As MouseEventHandler)
                RemoveHandler m_MouseDown, value
                If m_MouseDownEvent Is Nothing Then
                    RemoveHandler HookManager.MouseDown, AddressOf HookManager_MouseDown
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As MouseEventArgs)
                RaiseEvent m_MouseDown(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseDown(sender As Object, e As MouseEventArgs)
            If m_MouseDownEvent IsNot Nothing Then
                m_MouseDownEvent.Invoke(Me, e)
            End If
        End Sub


        Private Event m_MouseUp As MouseEventHandler

        ''' <summary>
        '''     Occurs when a mouse button is released.
        ''' </summary>
        Public Custom Event MouseUp As MouseEventHandler
            AddHandler(value As MouseEventHandler)
                If m_MouseUpEvent Is Nothing Then
                    AddHandler HookManager.MouseUp, AddressOf HookManager_MouseUp
                End If

                AddHandler m_MouseUp, value
            End AddHandler

            RemoveHandler(value As MouseEventHandler)
                RemoveHandler m_MouseUp, value
                If m_MouseUpEvent Is Nothing Then
                    RemoveHandler HookManager.MouseUp, AddressOf HookManager_MouseUp
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As MouseEventArgs)
                RaiseEvent m_MouseUp(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseUp(sender As Object, e As MouseEventArgs)
            If m_MouseUpEvent IsNot Nothing Then
                m_MouseUpEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_MouseDoubleClick As MouseEventHandler

        ''' <summary>
        '''     Occurs when a double clicked was performed by the mouse.
        ''' </summary>
        Public Custom Event MouseDoubleClick As MouseEventHandler
            AddHandler(value As MouseEventHandler)
                If m_MouseDoubleClickEvent Is Nothing Then
                    AddHandler HookManager.MouseDoubleClick, AddressOf HookManager_MouseDoubleClick
                End If

                AddHandler m_MouseDoubleClick, value
            End AddHandler

            RemoveHandler(value As MouseEventHandler)
                RemoveHandler m_MouseDoubleClick, value
                If m_MouseDoubleClickEvent Is Nothing Then
                    RemoveHandler HookManager.MouseDoubleClick, AddressOf HookManager_MouseDoubleClick
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As MouseEventArgs)
                RaiseEvent m_MouseDoubleClick(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseDoubleClick(sender As Object, e As MouseEventArgs)
            If m_MouseDoubleClickEvent IsNot Nothing Then
                m_MouseDoubleClickEvent.Invoke(Me, e)
            End If
        End Sub


        Private Event m_MouseMoveExt As EventHandler(Of MouseEventExtArgs)

        ''' <summary>
        '''     Occurs when the mouse pointer is moved.
        ''' </summary>
        ''' <remarks>
        '''     This event provides extended arguments of type <see cref="MouseEventArgs" /> enabling you to
        '''     supress further processing of mouse movement in other applications.
        ''' </remarks>
        Public Custom Event MouseMoveExt As EventHandler(Of MouseEventExtArgs)
            AddHandler(value As EventHandler(Of MouseEventExtArgs))
                If m_MouseMoveExtEvent Is Nothing Then
                    AddHandler HookManager.MouseMoveExt, AddressOf HookManager_MouseMoveExt
                End If

                AddHandler m_MouseMoveExt, value
            End AddHandler

            RemoveHandler(value As EventHandler(Of MouseEventExtArgs))
                RemoveHandler m_MouseMoveExt, value
                If m_MouseMoveExtEvent Is Nothing Then
                    RemoveHandler HookManager.MouseMoveExt, AddressOf HookManager_MouseMoveExt
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As TEventArgs(Of MouseEventExtArgs))
                RaiseEvent m_MouseMoveExt(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseMoveExt(sender As Object, e As MouseEventExtArgs)
            If m_MouseMoveExtEvent IsNot Nothing Then
                m_MouseMoveExtEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_MouseClickExt As EventHandler(Of MouseEventExtArgs)

        ''' <summary>
        '''     Occurs when a click was performed by the mouse.
        ''' </summary>
        ''' <remarks>
        '''     This event provides extended arguments of type <see cref="MouseEventArgs" /> enabling you to
        '''     supress further processing of mouse click in other applications.
        ''' </remarks>
        Public Custom Event MouseClickExt As EventHandler(Of MouseEventExtArgs)
            AddHandler(value As EventHandler(Of MouseEventExtArgs))
                If m_MouseClickExtEvent Is Nothing Then
                    AddHandler HookManager.MouseClickExt, AddressOf HookManager_MouseClickExt
                End If

                AddHandler m_MouseClickExt, value
            End AddHandler

            RemoveHandler(value As EventHandler(Of MouseEventExtArgs))
                RemoveHandler m_MouseClickExt, value
                If m_MouseClickExtEvent Is Nothing Then
                    RemoveHandler HookManager.MouseClickExt, AddressOf HookManager_MouseClickExt
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As TEventArgs(Of MouseEventExtArgs))
                RaiseEvent m_MouseClickExt(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_MouseClickExt(sender As Object, e As MouseEventExtArgs)
            If m_MouseClickExtEvent IsNot Nothing Then
                m_MouseClickExtEvent.Invoke(Me, e)
            End If
        End Sub

#End Region

        '################################################################

#Region "Keyboard events"

        Private Event m_KeyPress As KeyPressEventHandler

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
        Public Custom Event KeyPress As KeyPressEventHandler
            AddHandler(value As KeyPressEventHandler)
                If m_KeyPressEvent Is Nothing Then
                    AddHandler HookManager.KeyPress, AddressOf HookManager_KeyPress
                End If

                AddHandler m_KeyPress, value
            End AddHandler
            RemoveHandler(value As KeyPressEventHandler)
                RemoveHandler m_KeyPress, value
                If m_KeyPressEvent Is Nothing Then
                    RemoveHandler HookManager.KeyPress, AddressOf HookManager_KeyPress
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As KeyPressEventArgs)
                RaiseEvent m_KeyPress(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_KeyPress(sender As Object, e As KeyPressEventArgs)
            If m_KeyPressEvent IsNot Nothing Then
                m_KeyPressEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_KeyUp As KeyEventHandler

        ''' <summary>
        '''     Occurs when a key is released.
        ''' </summary>
        Public Custom Event KeyUp As KeyEventHandler
            AddHandler(value As KeyEventHandler)
                If m_KeyUpEvent Is Nothing Then
                    AddHandler HookManager.KeyUp, AddressOf HookManager_KeyUp
                End If

                AddHandler m_KeyUp, value
            End AddHandler
            RemoveHandler(value As KeyEventHandler)
                RemoveHandler m_KeyUp, value
                If m_KeyUpEvent Is Nothing Then
                    RemoveHandler HookManager.KeyUp, AddressOf HookManager_KeyUp
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As KeyEventArgs)
                RaiseEvent m_KeyUp(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_KeyUp(sender As Object, e As KeyEventArgs)
            If m_KeyUpEvent IsNot Nothing Then
                m_KeyUpEvent.Invoke(Me, e)
            End If
        End Sub

        Private Event m_KeyDown As KeyEventHandler

        ''' <summary>
        '''     Occurs when a key is preseed.
        ''' </summary>
        Public Custom Event KeyDown As KeyEventHandler
            AddHandler(value As KeyEventHandler)
                If m_KeyDownEvent Is Nothing Then
                    AddHandler HookManager.KeyDown, AddressOf HookManager_KeyDown
                End If

                AddHandler m_KeyDown, value
            End AddHandler
            RemoveHandler(value As KeyEventHandler)
                RemoveHandler m_KeyDown, value
                If m_KeyDownEvent Is Nothing Then
                    RemoveHandler HookManager.KeyDown, AddressOf HookManager_KeyDown
                End If
            End RemoveHandler
            RaiseEvent(sender As Object, e As KeyEventArgs)
                RaiseEvent m_KeyDown(sender, e)
            End RaiseEvent
        End Event

        Private Sub HookManager_KeyDown(sender As Object, e As KeyEventArgs)
            m_KeyDownEvent.Invoke(Me, e)
        End Sub

#End Region
    End Class
End Namespace