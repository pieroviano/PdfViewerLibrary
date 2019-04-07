
#include "PDFSearchResult.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	PDFSearchResult::PDFSearchResult(long page,int left, int top, int right, int bottom)
	: _position(left,top,right-left,bottom-top)
	, _pageNumber(page)
	{
	}
}