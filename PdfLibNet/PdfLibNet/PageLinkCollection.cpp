#include "PageLinkCollection.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	generic<class T>
	PageLinkCollection<T>::PageLinkCollection(PDFWrapper ^wrapper)
	: _pdfDoc(wrapper)
	{
	}
}