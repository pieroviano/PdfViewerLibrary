#include "LinkDest.h"
#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	LinkDest::LinkDest(LinkDestInterop * ptr)
	: _ptr(ptr)
	{
	}

}