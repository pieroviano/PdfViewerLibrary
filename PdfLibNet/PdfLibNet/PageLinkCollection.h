#pragma once
#include "PageLink.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif

	ref class PDFWrapper;

	generic<class T>
	where T:PageLink
	public ref class PageLinkCollection 
		:public System::Collections::Generic::List<T>
	{
	private:
		PDFWrapper ^_pdfDoc;
	internal:
		PageLinkCollection(PDFWrapper ^wrapper);
	
	};
};