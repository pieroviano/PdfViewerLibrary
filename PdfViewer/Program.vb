Imports System
Imports System.Globalization
Imports System.Threading
Imports System.Windows.Forms
Imports ConfigurationLibrary.Arguments
Imports PdfViewerLibrary
Imports PdfViewerLibrary.Utility

Namespace PdfViewer
    ''' <summary>
    '''     Program class
    ''' </summary>
    Friend Class Program
        ''' <summary>
        '''     The main entry point for the application.
        ''' </summary>
        <STAThread>
        Public Shared Sub Main()
            Dim valueFromArguments = ArgumentGetter.Instance.GetValueFromArguments("Culture")
            Thread.CurrentThread.CurrentUICulture = New CultureInfo(valueFromArguments)
            Thread.CurrentThread.CurrentCulture = New CultureInfo(valueFromArguments)
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)
            Dim pdfViewer = PdfViewerUtility.CreateMainForm()
            pdfViewer.Text = "Visualizzatore Pdf Cartabianca"
            Application.Run(DirectCast(pdfViewer, Form))
        End Sub
    End Class
End Namespace