// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-31-2019
// ***********************************************************************
// <copyright file="OutlineItem.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using CoreLibrary.Logging;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// OutlineItem class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IOutlineItem" />
    public class OutlineItem : IOutlineItem
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFLibNet32.OutlineItem _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="OutlineItem" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public OutlineItem(PDFLibNet32.OutlineItem item)
        {
            _item = item;
        }

        /// <summary>
        /// Does the action.
        /// </summary>
        /// <returns>System.Int32.</returns>
        public int DoAction()
        {
            try
            {
                return Item.DoAction();
            }
            catch (Exception e)
            {
                LoggerFactory.Instance.GetLogger().Fatal(e.ToString());
                return -1;
            }
        }

        /// <summary>
        /// Gets the kind.
        /// </summary>
        /// <returns>LinkActionKind.</returns>
        public LinkActionKind GetKind()
        {
            return (LinkActionKind) (int) Item.GetKind();
        }

        /// <summary>
        /// Gets the title.
        /// </summary>
        /// <value>The title.</value>
        public string Title => Item?.Title;

        /// <summary>
        /// Gets the children.
        /// </summary>
        /// <value>The children.</value>
        public IList<IOutlineItem> Children
        {
            get
            {
                var outlineItems = new List<IOutlineItem>();
                var itemChildrens = Item.Childrens;
                foreach (var itemChildren in itemChildrens)
                {
                    outlineItems.Add(new OutlineItem(itemChildren));
                }

                return outlineItems;
            }
        }

        /// <summary>
        /// Gets the kids count.
        /// </summary>
        /// <value>The kids count.</value>
        public int KidsCount => Item.KidsCount;

        /// <summary>
        /// Gets the destination.
        /// </summary>
        /// <value>The destination.</value>
        public ILinkDest Destination => new LinkDest(Item.Destination);

        /// <summary>
        /// Gets the item.
        /// </summary>
        /// <value>The item.</value>
        public PDFLibNet32.OutlineItem Item
        {
            get { return _item; }
        }
    }
}