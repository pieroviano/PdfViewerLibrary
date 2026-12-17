// Test cases ported from pdf.js test/unit/primitives_spec.js (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Linq;
using NSubstitute;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests
{
    public class PrimitivesTests
    {
        [Fact]
        public void Name_RetainsGivenName()
        {
            Assert.Equal("Font", Name.Get("Font").Value);
        }

        [Fact]
        public void Name_IsInterned()
        {
            Assert.Same(Name.Get("Font"), Name.Get("Font"));
            Assert.Same(Name.Get("Subtype"), Name.Get("Subtype"));
            Assert.NotSame(Name.Get("Font"), Name.Get("Subtype"));
        }

        [Fact]
        public void Name_EmptyNameIsInterned()
        {
            Assert.Same(Name.Get(""), Name.Get(""));
            Assert.NotSame(Name.Get(""), Name.Get("string"));
        }

        [Fact]
        public void Name_NullIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => Name.Get(null));
        }

        [Fact]
        public void Cmd_RetainsAndInterns()
        {
            Assert.Equal("BT", Cmd.Get("BT").Value);
            Assert.Same(Cmd.Get("BT"), Cmd.Get("BT"));
            Assert.Same(Cmd.Get("ET"), Cmd.Get("ET"));
            Assert.NotSame(Cmd.Get("BT"), Cmd.Get("ET"));
            Assert.Throws<ArgumentNullException>(() => Cmd.Get(null));
        }

        private static Dict DictWithManyKeys()
        {
            var d = new Dict();
            d.Set("FontFile", "file1");
            d.Set("FontFile2", "file2");
            return d;
        }

        [Fact]
        public void Dict_AssignXrefAfterCreation()
        {
            var dict = new Dict(null);
            Assert.Null(dict.Xref);
            var xref = Substitute.For<IXRef>();
            dict.AssignXref(xref);
            Assert.Same(xref, dict.Xref);
        }

        [Fact]
        public void Dict_Size()
        {
            var dict = new Dict(null);
            Assert.Equal(0, dict.Size);
            dict.Set("Type", Name.Get("Page"));
            Assert.Equal(1, dict.Size);
            dict.Set("Type", Name.Get("Pages")); // overwrite keeps the size
            Assert.Equal(1, dict.Size);
        }

        [Fact]
        public void Dict_UnknownKeysAreNull()
        {
            var d = new Dict();
            Assert.False(d.Has(null));
            Assert.False(d.Has("Prev"));
            Assert.Null(d.Get(null));
            Assert.Null(d.Get("Prev"));
            Assert.Null(d.Get("D", "Decode"));
            Assert.Null(d.Get("FontFile", "FontFile2"));
        }

        [Fact]
        public void Dict_StoredValuesAndSecondKeyFallback()
        {
            var size = new Dict();
            size.Set("Size", 42);
            Assert.True(size.Has("Size"));
            Assert.Equal(42, size.Get("Size"));
            Assert.Null(size.Get("Prev"));
            Assert.Null(size.Get("D", "Decode"));

            var many = DictWithManyKeys();
            Assert.Equal("file1", many.Get("FontFile", "FontFile2"));
            Assert.Equal("file2", many.Get("FontFile2", "FontFile3"));
            Assert.Equal("file2", many.Get("Missing", "FontFile2"));
        }

        [Fact]
        public void Dict_NullKeyIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new Dict().Set(null, 1));
        }

        [Fact]
        public void Dict_ResolvesIndirectObjects()
        {
            Ref fontRef = Ref.Get(1, 0);
            var xref = Substitute.For<IXRef>();
            xref.Fetch(fontRef, false).Returns("file1");
            var fontDict = new Dict(xref);
            fontDict.Set("FontFile", fontRef);

            Assert.Same(fontRef, fontDict.GetRaw("FontFile"));
            Assert.Equal("file1", fontDict.Get("FontFile", "FontFile2"));
        }

        [Fact]
        public void Dict_PassesSuppressEncryptionToXref()
        {
            Ref r = Ref.Get(7, 0);
            var xref = Substitute.For<IXRef>();
            var d = new Dict(xref) { SuppressEncryption = true };
            d.Set("A", r);
            d.Get("A");
            xref.Received(1).Fetch(r, true);
        }

        [Fact]
        public void Dict_ArraysWithIndirectObjects()
        {
            Ref minRef = Ref.Get(1, 0), maxRef = Ref.Get(2, 0);
            var xref = Substitute.For<IXRef>();
            xref.Fetch(minRef, false).Returns(0);
            xref.Fetch(maxRef, false).Returns(1);
            var d = new Dict(xref);
            d.Set("BBox", new List<object> { 0, 1, minRef, maxRef });

            Assert.Equal(new object[] { 0, 1, minRef, maxRef }, (List<object>)d.Get("BBox"));
            Assert.Equal(new object[] { 0, 1, 0, 1 }, (List<object>)d.GetArray("BBox"));
            // The stored array is not modified.
            Assert.Same(minRef, ((List<object>)d.GetRaw("BBox"))[2]);
        }

        [Fact]
        public void Dict_KeysValuesEntriesKeepInsertionOrder()
        {
            var d = DictWithManyKeys();
            Assert.Equal(new[] { "FontFile", "FontFile2" }, d.GetKeys().ToArray());
            Assert.Equal(new object[] { "file1", "file2" }, d.GetRawValues().ToArray());
            Assert.Equal(new[] { "FontFile", "FontFile2" }, d.GetRawEntries().Select(e => e.Key).ToArray());
            Assert.Equal(new object[] { "file1", "file2" }, d.GetRawEntries().Select(e => e.Value).ToArray());

            d.Delete("FontFile");
            Assert.Equal(new[] { "FontFile2" }, d.GetKeys().ToArray());
        }

        [Fact]
        public void Dict_EnumerationResolvesRefs()
        {
            Ref r = Ref.Get(3, 0);
            var xref = Substitute.For<IXRef>();
            xref.Fetch(r, false).Returns("resolved");
            var d = new Dict(xref);
            d.Set("A", r);
            d.Set("B", 5);
            var entries = d.ToList();
            Assert.Equal("resolved", entries[0].Value);
            Assert.Equal(5, entries[1].Value);
        }

        [Fact]
        public void Dict_EmptyIsSharedAndImmutable()
        {
            Assert.Same(Dict.Empty, Dict.Empty);
            Assert.Equal(0, Dict.Empty.Size);
            Assert.Throws<InvalidOperationException>(() => Dict.Empty.Set("Key", "value"));
        }

        [Fact]
        public void Dict_MergeShallow()
        {
            var size = new Dict();
            size.Set("Size", 42);
            var fontFile = new Dict();
            fontFile.Set("FontFile", "Type1 font file");

            Dict merged = Dict.Merge(null, new object[] { DictWithManyKeys(), size, fontFile });
            Assert.Equal(new[] { "FontFile", "FontFile2", "Size" }, merged.GetKeys().OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.Equal("file1", merged.Get("FontFile"));
        }

        [Fact]
        public void Dict_MergeSubDicts()
        {
            var localFont = new Dict();
            localFont.Set("F1", "Local font one");
            var globalFont = new Dict();
            globalFont.Set("F1", "Global font one");
            globalFont.Set("F2", "Global font two");
            globalFont.Set("F3", "Global font three");
            var local = new Dict();
            local.Set("Font", localFont);
            var global = new Dict();
            global.Set("Font", globalFont);

            var merged = (Dict)Dict.Merge(null, new object[] { local, global }).Get("Font");
            var mergedSub = (Dict)Dict.Merge(null, new object[] { local, global }, true).Get("Font");

            Assert.Equal(new[] { "F1" }, merged.GetKeys().ToArray());
            Assert.Equal(new[] { "F1", "F2", "F3" }, mergedSub.GetKeys().ToArray());
            Assert.Equal(new object[] { "Local font one" }, merged.GetRawValues().ToArray());
            Assert.Equal(new object[] { "Local font one", "Global font two", "Global font three" },
                mergedSub.GetRawValues().ToArray());
        }

        [Fact]
        public void Dict_MergeOfNothingIsEmpty()
        {
            Assert.Same(Dict.Empty, Dict.Merge(null, new object[] { null, "x" }));
        }

        [Fact]
        public void Dict_ConditionalSetters()
        {
            var d = new Dict();
            d.SetIfNotExists("a", 1);
            d.SetIfNotExists("a", 2);
            Assert.Equal(1, d.Get("a"));

            d.SetIfNumber("n", 3.5);
            d.SetIfNumber("bad", "x");
            Assert.Equal(3.5, d.Get("n"));
            Assert.False(d.Has("bad"));

            d.SetIfArray("arr", new List<object>());
            d.SetIfArray("bad2", "x");
            Assert.True(d.Has("arr"));
            Assert.False(d.Has("bad2"));

            d.SetIfDefined("def", null);
            d.SetIfDefined("def2", 1);
            Assert.False(d.Has("def"));
            Assert.True(d.Has("def2"));

            d.SetIfName("nm", "Foo");
            d.SetIfName("nm2", Name.Get("Bar"));
            d.SetIfName("nm3", 5);
            Assert.Same(Name.Get("Foo"), d.Get("nm"));
            Assert.Same(Name.Get("Bar"), d.Get("nm2"));
            Assert.False(d.Has("nm3"));

            d.SetIfDict("d", new Dict());
            d.SetIfDict("d2", "x");
            Assert.True(d.Has("d"));
            Assert.False(d.Has("d2"));
        }

        [Fact]
        public void Dict_CloneIsIndependent()
        {
            var d = DictWithManyKeys();
            Dict c = d.Clone();
            c.Set("New", 1);
            Assert.Equal(2, d.Size);
            Assert.Equal(3, c.Size);
        }

        [Fact]
        public void Ref_StringRepresentation()
        {
            Assert.Equal("4R2", Ref.Get(4, 2).ToString());
            Assert.Equal("4R", Ref.Get(4, 0).ToString());
        }

        [Fact]
        public void Ref_RetainsValuesAndIsInterned()
        {
            Ref r = Ref.Get(4, 2);
            Assert.Equal(4, r.Num);
            Assert.Equal(2, r.Gen);
            Assert.Same(r, Ref.Get(4, 2));
            Assert.NotSame(r, Ref.Get(5, 2));
        }

        [Fact]
        public void Ref_FromString()
        {
            Assert.Same(Ref.Get(4, 0), Ref.FromString("4R"));
            Assert.Same(Ref.Get(4, 2), Ref.FromString("4R2"));
            Assert.Same(Ref.Get(4, 8), Ref.FromString("4R8"));
            Assert.Same(Ref.Get(4, 8), Ref.FromString("4R8"));
            Assert.Same(Ref.Get(200, 0), Ref.FromString("200R"));
            Assert.Same(Ref.Get(200, 10), Ref.FromString("200R10"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("4")]
        [InlineData("4R0")]
        [InlineData("R2")]
        [InlineData("0R2")]
        [InlineData("04R08")]
        [InlineData("fourRtwo")]
        [InlineData("abc")]
        public void Ref_FromInvalidStringIsNull(string str)
        {
            Assert.Null(Ref.FromString(str));
        }

        [Fact]
        public void RefSet_PutHasRemove()
        {
            Ref ref1 = Ref.Get(1, 0), ref2 = Ref.Get(2, 0);
            var set = new RefSet();
            set.Put(ref1);
            Assert.True(set.Has(ref1));
            Assert.True(set.Has("1R"));
            Assert.False(set.Has(ref2));
            set.Remove(ref1);
            Assert.False(set.Has(ref1));
        }

        [Fact]
        public void RefSet_RejectsInvalidValues()
        {
            var set = new RefSet();
            Assert.Throws<ArgumentException>(() => set.Put(123));
            Assert.Throws<ArgumentException>(() => set.Has(null));
        }

        [Fact]
        public void RefSet_IterationAndParent()
        {
            var parent = new RefSet();
            parent.Put(Ref.Get(1, 0));
            parent.Put(Ref.Get(2, 0));
            var child = new RefSet(parent);
            Assert.True(child.Has(Ref.Get(1, 0)));
            Assert.Equal(new[] { "1R", "2R" }, child.ToArray());
            child.Put(Ref.Get(3, 0));
            Assert.False(parent.Has(Ref.Get(3, 0)));
        }

        [Fact]
        public void RefMap_Basics()
        {
            Ref r1 = Ref.Get(1, 0), r2 = Ref.Get(2, 0), alias = Ref.Get(9, 0);
            var map = new RefMap<string>();
            map.Put(r1, "one");
            map.Put(r2, "two");
            Assert.True(map.Has(r1));
            Assert.Equal("one", map.Get(r1));
            Assert.Null(map.Get(alias));
            Assert.Equal(2, map.Size);

            map.PutAlias(alias, r1);
            Assert.Equal("one", map.Get(alias));

            Assert.Equal(new[] { "one", "two", "one" }, map.ToArray());
            Assert.Equal(new[] { r1, r2, alias }, map.Keys.ToArray());
            Assert.Equal("two", map.Items.First(kv => kv.Key == r2).Value);

            map.Remove(alias);
            Assert.False(map.Has(alias));
            map.Clear();
            Assert.Equal(0, map.Size);
        }

        [Fact]
        public void RefMap_GetOrPutComputed()
        {
            var map = new RefMap<int>();
            Ref r = Ref.Get(5, 0);
            int calls = 0;
            Assert.Equal(7, map.GetOrPutComputed(r, x => { calls++; return 7; }));
            Assert.Equal(7, map.GetOrPutComputed(r, x => { calls++; return 8; }));
            Assert.Equal(1, calls);
        }

        [Fact]
        public void IsName()
        {
            Assert.False(Primitives.IsName(null));
            Assert.False(Primitives.IsName("Font"));
            Assert.True(Primitives.IsName(Name.Get("Font")));
            Assert.True(Primitives.IsName(Name.Get("Font"), "Font"));
            Assert.False(Primitives.IsName(Name.Get("Font"), "Other"));
            Assert.True(Primitives.IsName(Name.Get(""), ""));
            Assert.False(Primitives.IsName(Name.Get("Font"), ""));
        }

        [Fact]
        public void IsCmd()
        {
            Assert.False(Primitives.IsCmd(null));
            Assert.False(Primitives.IsCmd("BT"));
            Assert.True(Primitives.IsCmd(Cmd.Get("BT")));
            Assert.True(Primitives.IsCmd(Cmd.Get("BT"), "BT"));
            Assert.False(Primitives.IsCmd(Cmd.Get("BT"), "ET"));
        }

        [Fact]
        public void IsDict()
        {
            Assert.False(Primitives.IsDict(null));
            Assert.False(Primitives.IsDict(Name.Get("Page")));
            var empty = new Dict();
            Assert.True(Primitives.IsDict(empty));
            Assert.False(Primitives.IsDict(empty, "Page"));
            var typed = new Dict();
            typed.Set("Type", Name.Get("Page"));
            Assert.True(Primitives.IsDict(typed, "Page"));
            Assert.False(Primitives.IsDict(typed, "Pages"));
        }

        [Fact]
        public void IsRefsEqual()
        {
            Assert.True(Primitives.IsRefsEqual(Ref.Get(1, 0), Ref.FromString("1R")));
            Assert.False(Primitives.IsRefsEqual(Ref.Get(1, 0), Ref.Get(1, 1)));
            Assert.False(Primitives.IsRefsEqual(Ref.Get(1, 0), Ref.Get(2, 0)));
        }
    }
}
