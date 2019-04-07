#pragma once
#include "OutlineItem.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif	
	generic<class T>
	where T:OutlineItem
	public ref class OutlineItemCollection
	: public System::Collections::Generic::List<T>
	{
	

	};
};