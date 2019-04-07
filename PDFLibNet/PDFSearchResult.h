#pragma once
#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	
	public ref class PDFSearchResult
	{
	private:
		System::Drawing::Rectangle _position;
		long _pageNumber;
	public:
		PDFSearchResult(long page, int left, int top, int right, int bottom);

		property System::Drawing::Rectangle Position{
			 System::Drawing::Rectangle get(){
				 return _position;
			}
		}
		property long Page{
			long get(){
				return _pageNumber;
			}
		}
	};

}