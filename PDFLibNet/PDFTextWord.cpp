
#include "PDFTextWord.h"

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	PDFTextWord::PDFTextWord(PDFTextWordInterop *word)
		: _word(word)
		, _text(nullptr)
	{
	}
}