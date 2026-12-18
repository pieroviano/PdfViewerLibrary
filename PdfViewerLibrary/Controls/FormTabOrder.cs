using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// The Tab order of the widgets of a page, following its /Tabs entry: <c>R</c> is row order and <c>C</c> column order,
    /// both as the page is displayed; <c>S</c> (structure order) and a missing entry keep the widget (/Annots) order.
    /// </summary>
    internal static class FormTabOrder
    {
        public static IList<FormWidgetInfo> Order(IList<FormWidgetInfo> widgets, string tabs, FormHitTester tester)
        {
            if (widgets == null)
            {
                return new List<FormWidgetInfo>();
            }

            if (tabs == "R")
            {
                return Group(widgets, tester, false);
            }

            if (tabs == "C")
            {
                return Group(widgets, tester, true);
            }

            return widgets.ToList();
        }

        // Rows (or columns) are formed from the widgets whose centres fall within the extent of the first one of the row.
        private static IList<FormWidgetInfo> Group(IList<FormWidgetInfo> widgets, FormHitTester tester, bool columns)
        {
            var items = widgets
                .Select((w, index) => new { Widget = w, Rect = tester.ToDevice(w), Index = index })
                .OrderBy(i => columns ? i.Rect.Left : i.Rect.Top)
                .ThenBy(i => columns ? i.Rect.Top : i.Rect.Left)
                .ThenBy(i => i.Index)
                .ToList();
            var result = new List<FormWidgetInfo>();
            while (items.Count > 0)
            {
                var leader = items[0].Rect;
                var line = items.Where(i =>
                {
                    var centre = columns ? i.Rect.Left + i.Rect.Width / 2 : i.Rect.Top + i.Rect.Height / 2;
                    var start = columns ? leader.Left : leader.Top;
                    var end = columns ? leader.Right : leader.Bottom;
                    return centre >= start && centre <= end;
                }).ToList();
                foreach (var item in line.OrderBy(i => columns ? i.Rect.Top : i.Rect.Left).ThenBy(i => i.Index))
                {
                    result.Add(item.Widget);
                }

                items.RemoveAll(i => line.Contains(i));
            }

            return result;
        }
    }
}
