Imports System.ComponentModel
Imports System.Drawing
Imports System.Windows.Forms

Namespace PdfViewerLibrary.Controls
    ''' <summary>
    '''     PdfImagesThumbView class
    ''' </summary>
    ''' <seealso cref="System.Windows.Forms.ListView" />
    Partial Public Class PdfImagesThumbView
        Inherits ListView

        Private ReadOnly _largeImages As ImageList

        ''' <summary>
        '''     Initializes a new instance of the <see cref="PdfImagesThumbView" /> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            _largeImages = New ImageList()
            _largeImages.ImageSize = New Size(64, 64)
            _largeImages.ColorDepth = ColorDepth.Depth24Bit
            LargeImageList = _largeImages
            View = View.LargeIcon
        End Sub

        ''' <summary>
        '''     Loads the image list.
        ''' </summary>
        ''' <param name="pdfDoc">The PDF document.</param>
        ''' <param name="pageNumber">The page number.</param>
        Public Sub LoadImageList(pdfDoc As IPdfWrapper, pageNumber As Integer)
            'while (pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            Dim bg = New BackgroundWorker()
            AddHandler bg.DoWork, AddressOf bg_DoWork
            AddHandler bg.ProgressChanged, AddressOf bg_ProgressChanged
            AddHandler bg.RunWorkerCompleted, AddressOf bg_RunWorkerCompleted

            'bg.RunWorkerAsync(new procData(this,_largeImages, pdfDoc,pageNumber));
            AddImages(New procData(Me, _largeImages, pdfDoc, pageNumber))
        End Sub

        Private Sub AddImages(st As procData)
            'while (st.pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            Dim imgCount = st.pdfDoc.Pages(st.pageNumber).ImagesCount
            st.imageList.Images.Clear()
            st.listView.Items.Clear()
            For i = 0 To imgCount - 1
                Dim img = st.pdfDoc.Pages(st.pageNumber).GetImage(i)
                If img IsNot Nothing Then
                    Dim thumb = GdiUtils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                                              AnchorPosition.Center)
                    st.imageList.Images.Add(thumb)
                    st.listView.Items.Add("Img" & i, i)
                End If
            Next i
        End Sub

        Private Sub bg_DoWork(sender As Object, e As DoWorkEventArgs)
            Dim st = TryCast(e.Argument, procData)
            'while (st.pdfDoc.IsBusy) System.Threading.Thread.Sleep(50);
            Dim imgCount = st.pdfDoc.Pages(st.pageNumber).ImagesCount
            st.imageList.Images.Clear()
            st.listView.Items.Clear()
            For i = 0 To imgCount - 1
                Dim img = st.pdfDoc.Pages(st.pageNumber).GetImage(i)
                Dim thumb = GdiUtils.Crop(img, st.imageList.ImageSize.Width, st.imageList.ImageSize.Height,
                                          AnchorPosition.Center)
                st.imageList.Images.Add(thumb)
                st.listView.Items.Add("Img" & i, i)
            Next i
        End Sub

        Private Sub bg_ProgressChanged(sender As Object, e As ProgressChangedEventArgs)
        End Sub

        Private Sub bg_RunWorkerCompleted(sender As Object, e As RunWorkerCompletedEventArgs)
        End Sub

        Private Class procData
            Public ReadOnly imageList As ImageList
            Public ReadOnly listView As ListView
            Public ReadOnly pageNumber As Integer
            Public ReadOnly pdfDoc As IPdfWrapper

            Public Sub New(lv As ListView, iml As ImageList, doc As IPdfWrapper, page As Integer)
                pdfDoc = doc
                pageNumber = page
                listView = lv
                imageList = iml
            End Sub
        End Class
    End Class
End Namespace