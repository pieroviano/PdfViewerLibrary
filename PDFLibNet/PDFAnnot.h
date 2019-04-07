#pragma once
#include "PDFPage.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	ref class PDFAnnot
	{
	internal:
		PDFAnnot(PDFPage ^page);
	public:
		property System::String ^Caption
		{
			System::String ^get(){
				return nullptr;
			}
		}

	};
}