// Test cases ported from pdf.js test/unit/name_number_tree_spec.js (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation. Lookup tests (/Kids, /Limits) are additional.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class NameNumberTreeTests
    {
        [Fact]
        public void NameTree_EmptyMapWhenRootIsNull()
        {
            Assert.Equal(0, new NameTree(null, new FakeXRef()).GetAll().Count);
        }

        [Fact]
        public void NameTree_FlatTree()
        {
            var xref = new FakeXRef();
            var root = xref.D("Names", L("alpha", "value_a", "beta", "value_b"));
            PdfMap map = new NameTree(root, xref).GetAll();
            Assert.Equal(2, map.Count);
            Assert.Equal("value_a", map.Get("alpha"));
            Assert.Equal("value_b", map.Get("beta"));
        }

        [Fact]
        public void NameTree_RefBasedKids()
        {
            var xref = new FakeXRef();
            Ref leaf = xref.Add(10, xref.D("Names", L("key1", "val1", "key2", "val2")));
            var root = xref.D("Kids", L(leaf));
            PdfMap map = new NameTree(root, xref).GetAll();
            Assert.Equal(2, map.Count);
            Assert.Equal("val1", map.Get("key1"));
            Assert.Equal("val2", map.Get("key2"));
        }

        [Fact]
        public void NameTree_InlineDictKids()
        {
            var xref = new FakeXRef();
            var root = xref.D("Kids", L(xref.D("Names", L("key1", "val1", "key2", "val2"))));
            PdfMap map = new NameTree(root, xref).GetAll();
            Assert.Equal(2, map.Count);
            Assert.Equal("val2", map.Get("key2"));
        }

        [Fact]
        public void NameTree_DuplicateRefInKidsThrows()
        {
            var xref = new FakeXRef();
            Ref leaf = xref.Add(20, xref.D("Names", L("a", "b")));
            var root = xref.D("Kids", L(leaf, leaf));
            var ex = Assert.Throws<FormatError>(() => new NameTree(root, xref).GetAll());
            Assert.Equal("Duplicate entry in \"Names\" tree.", ex.Message);
        }

        [Fact]
        public void NameTree_RootRefInKidsIsDuplicate()
        {
            var xref = new FakeXRef();
            Ref rootRef = Ref.Get(21, 0);
            xref.Add(21, xref.D("Kids", L(rootRef)));
            Assert.Throws<FormatError>(() => new NameTree(rootRef, xref).GetAll());
        }

        [Fact]
        public void NameTree_ResolvesRefValuesUnlessRaw()
        {
            var xref = new FakeXRef();
            Ref val = xref.Add(30, "resolved_value");
            var root = xref.D("Names", L("mykey", val));
            var tree = new NameTree(root, xref);
            Assert.Equal("resolved_value", tree.GetAll().Get("mykey"));
            Assert.Same(val, tree.GetAll(true).Get("mykey"));
        }

        [Fact]
        public void NumberTree_FlatTree()
        {
            var xref = new FakeXRef();
            var root = xref.D("Nums", L(1, "one", 2, "two"));
            PdfMap map = new NumberTree(root, xref).GetAll();
            Assert.Equal(2, map.Count);
            Assert.Equal("one", map.Get(1));
            Assert.Equal("two", map.Get(2));
        }

        [Fact]
        public void NumberTree_InlineDictKids()
        {
            var xref = new FakeXRef();
            var root = xref.D("Kids", L(xref.D("Nums", L(0, "zero", 1, "one"))));
            PdfMap map = new NumberTree(root, xref).GetAll();
            Assert.Equal(2, map.Count);
            Assert.Equal("zero", map.Get(0));
        }

        [Fact]
        public void NumberTree_DuplicateRefInKidsThrows()
        {
            var xref = new FakeXRef();
            Ref leaf = xref.Add(40, xref.D("Nums", L(5, "five")));
            var root = xref.D("Kids", L(leaf, leaf));
            var ex = Assert.Throws<FormatError>(() => new NumberTree(root, xref).GetAll());
            Assert.Equal("Duplicate entry in \"Nums\" tree.", ex.Message);
        }

        private static NameTree TwoLevelNameTree(FakeXRef xref)
        {
            Ref a = xref.Add(1, xref.D("Limits", L("a", "c"), "Names", L("a", 1, "b", 2, "c", 3)));
            Ref b = xref.Add(2, xref.D("Limits", L("d", "f"), "Names", L("d", 4, "e", 5, "f", 6)));
            Ref c = xref.Add(3, xref.D("Limits", L("g", "g"), "Names", L("g", 7)));
            return new NameTree(xref.D("Kids", L(a, b, c)), xref);
        }

        [Fact]
        public void NameTree_GetUsesLimitsAndBinarySearch()
        {
            var xref = new FakeXRef();
            NameTree tree = TwoLevelNameTree(xref);
            Assert.Equal(1, tree.Get("a"));
            Assert.Equal(3, tree.Get("c"));
            Assert.Equal(5, tree.Get("e"));
            Assert.Equal(6, tree.Get("f"));
            Assert.Equal(7, tree.Get("g"));
        }

        [Fact]
        public void NameTree_GetMissingKeys()
        {
            var xref = new FakeXRef();
            NameTree tree = TwoLevelNameTree(xref);
            Assert.Null(tree.Get("0"));   // before every kid
            Assert.Null(tree.Get("h"));   // after every kid
            Assert.Null(tree.Get("bb"));  // inside a kid's limits but not present
            Assert.Null(new NameTree(null, xref).Get("a"));
        }

        [Fact]
        public void NameTree_GetResolvesValueRef()
        {
            var xref = new FakeXRef();
            Ref v = xref.Add(9, "resolved");
            var tree = new NameTree(xref.D("Names", L("k", v)), xref);
            Assert.Equal("resolved", tree.Get("k"));
            Assert.Same(v, tree.GetRaw("k"));
        }

        [Fact]
        public void NameTree_GetUsesOrdinalOrder()
        {
            var xref = new FakeXRef();
            var tree = new NameTree(xref.D("Names", L("Z", 1, "a", 2)), xref);
            Assert.Equal(1, tree.Get("Z"));
            Assert.Equal(2, tree.Get("a"));
        }

        [Fact]
        public void NameTree_SearchDepthLimit()
        {
            var xref = new FakeXRef();
            // 12 nested levels of /Kids exceed the 10-level search limit.
            Ref inner = xref.Add(100, xref.D("Limits", L("a", "z"), "Names", L("m", 1)));
            Ref current = inner;
            for (int i = 0; i < 11; i++)
            {
                current = xref.Add(101 + i, xref.D("Limits", L("a", "z"), "Kids", L(current)));
            }
            var tree = new NameTree(xref.D("Kids", L(current)), xref);
            Assert.Null(tree.Get("m"));
        }

        [Fact]
        public void NumberTree_GetWithKidsAndLimits()
        {
            var xref = new FakeXRef();
            Ref k1 = xref.Add(1, xref.D("Limits", L(0, 9), "Nums", L(0, "a", 5, "b", 9, "c")));
            Ref k2 = xref.Add(2, xref.D("Limits", L(10, 20), "Nums", L(10, "d", 20, "e")));
            var tree = new NumberTree(xref.D("Kids", L(k1, k2)), xref);
            Assert.Equal("b", tree.Get(5));
            Assert.Equal("c", tree.Get(9));
            Assert.Equal("d", tree.Get(10));
            Assert.Equal("e", tree.Get(20));
            Assert.Null(tree.Get(7));
            Assert.Null(tree.Get(21));
            Assert.Null(tree.Get(-1));
        }
    }
}
