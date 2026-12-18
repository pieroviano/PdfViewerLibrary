// Port of: agg_array.h
// Project: PdfViewerLibrary.Engine (C# port of the AGG 2.3 rasterizer as vendored by PDFium).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2,
//   third_party/agg23 (AGG 2.3 with PDFium's patches) and core/fxge/agg.
// License: Anti-Grain Geometry permission notice (below) for the AGG parts; PDFium parts:
//   Copyright The PDFium Authors, BSD-3-Clause.
//
// Anti-Grain Geometry - Version 2.3
// Copyright (C) 2002-2005 Maxim Shemanarev (http://www.antigrain.com)
//
// Permission to copy, use, modify, sell and distribute this software
// is granted provided this copyright notice appears in all copies.
// This software is provided "as is" without express or implied
// warranty, and with no claim as to its suitability for any purpose.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>
    /// pod_deque: an append-only sequence with random access. AGG implements it with a
    /// table of fixed-size blocks; here a growable array provides the same behaviour
    /// (indexes stay valid, remove_all keeps the storage). Methods are non-virtual on
    /// purpose: like in AGG, vertex_sequence hides add/modify_last.
    /// </summary>
    public class PodDeque<T>
    {
        private T[] _items = new T[64];
        private int _size;

        public int Size
        {
            get { return _size; }
        }

        public void RemoveAll()
        {
            _size = 0;
        }

        public void FreeAll()
        {
            _items = new T[64];
            _size = 0;
        }

        public void FreeTail(int size)
        {
            if (size < _size)
            {
                _size = size;
            }
        }

        public void Add(T val)
        {
            if (_size == _items.Length)
            {
                Array.Resize(ref _items, _items.Length * 2);
            }
            _items[_size++] = val;
        }

        public void ModifyLast(T val)
        {
            RemoveLast();
            Add(val);
        }

        public void RemoveLast()
        {
            if (_size != 0)
            {
                --_size;
            }
        }

        public void AddArray(T[] items, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Add(items[i]);
            }
        }

        public void CutAt(int size)
        {
            if (size < _size)
            {
                _size = size;
            }
        }

        public T this[int i]
        {
            get { return _items[i]; }
            set { _items[i] = value; }
        }

        public T At(int i)
        {
            return _items[i];
        }

        public T ValueAt(int i)
        {
            return _items[i];
        }

        public T Curr(int idx)
        {
            return _items[idx];
        }

        public T Prev(int idx)
        {
            return _items[(int)(((uint)idx + (uint)_size - 1) % (uint)_size)];
        }

        public T Next(int idx)
        {
            return _items[(int)(((uint)idx + 1) % (uint)_size)];
        }

        public T Last()
        {
            return _items[_size - 1];
        }
    }

    public static class AggArray
    {
        public const int QuickSortThreshold = 9;

        public static void SwapElements<T>(ref T a, ref T b)
        {
            T temp = a;
            a = b;
            b = temp;
        }
    }
}
