#include "OutlineItem.h"
#include "OutlineItemCollection.h"
#include "PDFWrapper.h"
#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif

	OutlineItem::OutlineItem(void* ptr, PDFWrapper ^pdfDoc)
		: _outline(new OutlineItemInterop((void *)ptr,pdfDoc->_pdfDoc))
		, _pdfDoc(pdfDoc)
		, _childrens(nullptr)
		, _title(nullptr)
		, _dest(nullptr)
	{
	}


	PdfLibNetLibrary::LinkActionKind OutlineItem::GetKind(void){
		long kind =_outline->GetKind();
		return (PdfLibNetLibrary::LinkActionKind)Enum::ToObject(PdfLibNetLibrary::LinkActionKind::typeid,kind);
	}

	  void* OutlineItem::GetKidPtr(long i){
		return _outline->GetKidPtr(i);
	}

	void OutlineItem::LoadChildrens()
	{
		if(_childrens==nullptr){
			_childrens = gcnew OutlineItemCollection<OutlineItem ^>();
			for(long i=1;i<=this->KidsCount;i++)
				_childrens->Add(gcnew OutlineItem(this->GetKidPtr(i),_pdfDoc));
		}
	}

	long OutlineItem::DoAction()
	{
		void* lptr = _outline->GetLinkAction();
		return _pdfDoc->PerfomLinkAction((IntPtr)lptr);
	}

};