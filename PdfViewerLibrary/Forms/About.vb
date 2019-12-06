Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Forms
    ''' <summary>
    '''     About class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.Form" />
    Partial Friend Class About
        Inherits Form

        Public Sub New()
            InitializeComponent()
        End Sub

        Public Property AssemblyTitle As String = GetAssemblyTitle()

        Public Shared Property Assembly As Assembly = Assembly.GetExecutingAssembly()

        Public Property AssemblyVersion As String = Assembly.GetName().Version.ToString()

        Public Property AssemblyDescription As String = GetAssemblyDescription()

        Public Property AssemblyProduct As String = GetAssemblyProduct()

        Public Property AssemblyCopyright As String = GetAssemblyCopyright()

        Public Property AssemblyCompany As String = GetAssemblyCompany()

        Private Sub frmAbout_Load(sender As Object, e As EventArgs) Handles Me.Load
            Initialize()
        End Sub

        Private Shared Function GetAssemblyCompany() As String
' Get all Company attributes on this assembly
            Dim attributes = Assembly.GetCustomAttributes(GetType(AssemblyCompanyAttribute), False)
            ' If there aren't any Company attributes, return an empty string
            If attributes.Length = 0 Then
                Return ""
            End If

            ' If there is a Company attribute, return its value
            Return DirectCast(attributes(0), AssemblyCompanyAttribute).Company
        End Function

        Private Shared Function GetAssemblyCopyright() As String
' Get all Copyright attributes on this assembly
            Dim attributes = Assembly.GetCustomAttributes(GetType(AssemblyCopyrightAttribute), False)
            ' If there aren't any Copyright attributes, return an empty string
            If attributes.Length = 0 Then
                Return ""
            End If

            ' If there is a Copyright attribute, return its value
            Return DirectCast(attributes(0), AssemblyCopyrightAttribute).Copyright
        End Function


        Private Shared Function GetAssemblyDescription() As String
' Get all Description attributes on this assembly
            Dim attributes = Assembly.GetCustomAttributes(GetType(AssemblyDescriptionAttribute), False)
            ' If there aren't any Description attributes, return an empty string
            If attributes.Length = 0 Then
                Return ""
            End If

            ' If there is a Description attribute, return its value
            Return DirectCast(attributes(0), AssemblyDescriptionAttribute).Description
        End Function

        Private Shared Function GetAssemblyProduct() As String
' Get all Product attributes on this assembly
            Dim attributes = Assembly.GetCustomAttributes(GetType(AssemblyProductAttribute), False)
            ' If there aren't any Product attributes, return an empty string
            If attributes.Length = 0 Then
                Return ""
            End If

            ' If there is a Product attribute, return its value
            Return DirectCast(attributes(0), AssemblyProductAttribute).Product
        End Function

        Private Shared Function GetAssemblyTitle() As String
' Get all Title attributes on this assembly
            Dim attributes = Assembly.GetCustomAttributes(GetType(AssemblyTitleAttribute), False)
            ' If there is at least one Title attribute
            If attributes.Length > 0 Then
                ' Select the first one
                Dim titleAttribute = DirectCast(attributes(0), AssemblyTitleAttribute)
                ' If it is not an empty string, return it
                If titleAttribute.Title <> "" Then
                    Return titleAttribute.Title
                End If
            End If

            ' If there was no Title attribute, or if the Title attribute was the empty string, return the .exe name
            Return Path.GetFileNameWithoutExtension(Assembly.CodeBase)
        End Function

        Private Sub Initialize()
            Text = String.Format(Text & " {0}", AssemblyTitle)
            labelProductName.Text = AssemblyProduct
            labelVersion.Text = $"Version {AssemblyVersion}"
            labelCopyright.Text = AssemblyCopyright
            labelCompanyName.Text = AssemblyCompany
            textBoxDescription.Text = AssemblyDescription
        End Sub
    End Class
End Namespace