#pragma once
#include "OutlineItemInterop.h"
#include "PageLink.h"
#include "LinkDest.h"
using namespace System;
using namespace System::Collections;
using namespace System::Collections::Generic;

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	ref class PDFWrapper;

	public ref class OutlineItem
	{
	private:
		System::String ^_title;
		OutlineItemInterop *_outline;
		PDFWrapper ^_pdfDoc;
		LinkDest ^_dest;
		System::Collections::Generic::IList<OutlineItem^> ^_childrens;
	private:
		void LoadChildrens();
		!OutlineItem(){
			_outline=nullptr;
			_title = nullptr;
			_dest = nullptr;
		}

		void* OutlineItem::GetKidPtr(long i);
	public:
		OutlineItem(void* ptr, PDFWrapper ^pdfDoc);

		long DoAction();


		PdfLibNetLibrary::LinkActionKind GetKind(void);
		//System::Int32  GetLinkAction(void);

		property LinkDest ^Destination{
			LinkDest ^get(){
				if(_dest==nullptr)
					if (_outline != nullptr)
					{
						_dest = gcnew LinkDest(_outline->getDest());
					}
					else
					{
						_dest = gcnew LinkDest(nullptr);
					}
				
				return _dest;
			}
		}
		property System::Int32 KidsCount
		{
			System::Int32 get(){
				if(_outline!=nullptr)
					return _outline->GetKidsCount();
				return 0;
			}
			
		}
		property  System::Collections::Generic::IList<OutlineItem^> ^Childrens{
			System::Collections::Generic::IList<OutlineItem^> ^get(){
				if(_childrens==nullptr)
					LoadChildrens();
				return _childrens;
			}
		}
		property System::String ^Title{
			System::String ^get()
			{
				if(_title==nullptr){
					if (_outline != nullptr)
					{
						wchar_t *title = _outline->GetTitle();
						_title = gcnew String(title);
						delete title;
					}
					else
					{
						_title = String::Empty;
					}
				}
				return _title;
			}
		}
		

		
		
	};

};