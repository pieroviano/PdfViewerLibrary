' ReSharper disable InconsistentNaming

Namespace PdfViewerLibrary.Model.Enums
    ''' <summary>
    '''     PenStyles enum
    ''' </summary>
    Public Enum PenStyles
        ''' <summary>
        '''     The ps solid
        ''' </summary>
        PS_SOLID = 0

        ''' <summary>
        '''     The ps dash
        ''' </summary>
        PS_DASH = 1

        ''' <summary>
        '''     The ps dot
        ''' </summary>
        PS_DOT = 2

        ''' <summary>
        '''     The ps dashdot
        ''' </summary>
        PS_DASHDOT = 3

        ''' <summary>
        '''     The ps dashdotdot
        ''' </summary>
        PS_DASHDOTDOT = 4

        ''' <summary>
        '''     The ps null
        ''' </summary>
        PS_NULL = 5

        ''' <summary>
        '''     The ps insideframe
        ''' </summary>
        PS_INSIDEFRAME = 6

        ''' <summary>
        '''     The ps userstyle
        ''' </summary>
        PS_USERSTYLE = 7

        ''' <summary>
        '''     The ps alternate
        ''' </summary>
        PS_ALTERNATE = 8

        ''' <summary>
        '''     The ps style mask
        ''' </summary>
        PS_STYLE_MASK = &HF

        ''' <summary>
        '''     The ps endcap round
        ''' </summary>
        PS_ENDCAP_ROUND = &H0

        ''' <summary>
        '''     The ps endcap square
        ''' </summary>
        PS_ENDCAP_SQUARE = &H100

        ''' <summary>
        '''     The ps endcap flat
        ''' </summary>
        PS_ENDCAP_FLAT = &H200

        ''' <summary>
        '''     The ps endcap mask
        ''' </summary>
        PS_ENDCAP_MASK = &HF00

        ''' <summary>
        '''     The ps join round
        ''' </summary>
        PS_JOIN_ROUND = &H0

        ''' <summary>
        '''     The ps join bevel
        ''' </summary>
        PS_JOIN_BEVEL = &H1000

        ''' <summary>
        '''     The ps join miter
        ''' </summary>
        PS_JOIN_MITER = &H2000

        ''' <summary>
        '''     The ps join mask
        ''' </summary>
        PS_JOIN_MASK = &HF000

        ''' <summary>
        '''     The ps cosmetic
        ''' </summary>
        PS_COSMETIC = &H0

        ''' <summary>
        '''     The ps geometric
        ''' </summary>
        PS_GEOMETRIC = &H10000

        ''' <summary>
        '''     The ps type mask
        ''' </summary>
        PS_TYPE_MASK = &HF0000
    End Enum
End Namespace