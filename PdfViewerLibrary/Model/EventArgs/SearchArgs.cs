// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="SearchArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// Class SearchArgs.
    /// Implements the <see cref="PdfViewerLibrary.Model.EventArgs.ReturnValueArgs{System.Int32}" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Model.EventArgs.ReturnValueArgs{System.Int32}" />
    /// <seealso cref="System.EventArgs" />
    public class SearchArgs : ReturnValueArgs<int>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SearchArgs" /> class.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="frombegin">if set to <c>true</c> [frombegin].</param>
        /// <param name="exact">if set to <c>true</c> [exact].</param>
        /// <param name="wholedoc">if set to <c>true</c> [wholedoc].</param>
        /// <param name="findnext">if set to <c>true</c> [findnext].</param>
        /// <param name="up">if set to <c>true</c> [up].</param>
        /// <param name="wholeword">if set to <c>true</c> [wholeword].</param>
        internal SearchArgs(string text, bool frombegin, bool exact, bool wholedoc, bool findnext, bool up,
            bool wholeword)
        {
            Text = text;
            FromBegin = frombegin;
            Exact = exact;
            WholeDoc = wholedoc;
            FindNext = findnext;
            WholeWord = wholeword;
            Up = up;
        }

        /// <summary>
        /// Gets a value indicating whether this <see cref="SearchArgs" /> is exact.
        /// </summary>
        /// <value><c>true</c> if exact; otherwise, <c>false</c>.</value>
        public bool Exact { get; }

        /// <summary>
        /// Gets a value indicating whether [find next].
        /// </summary>
        /// <value><c>true</c> if [find next]; otherwise, <c>false</c>.</value>
        public bool FindNext { get; }

        /// <summary>
        /// Gets a value indicating whether [from begin].
        /// </summary>
        /// <value><c>true</c> if [from begin]; otherwise, <c>false</c>.</value>
        public bool FromBegin { get; }

        /// <summary>
        /// Gets the text.
        /// </summary>
        /// <value>The text.</value>
        public string Text { get; }

        /// <summary>
        /// Gets a value indicating whether this <see cref="SearchArgs" /> is up.
        /// </summary>
        /// <value><c>true</c> if up; otherwise, <c>false</c>.</value>
        public bool Up { get; }

        /// <summary>
        /// Gets a value indicating whether [whole document].
        /// </summary>
        /// <value><c>true</c> if [whole document]; otherwise, <c>false</c>.</value>
        public bool WholeDoc { get; }

        /// <summary>
        /// Gets a value indicating whether [whole word].
        /// </summary>
        /// <value><c>true</c> if [whole word]; otherwise, <c>false</c>.</value>
        public bool WholeWord { get; }
    }
}