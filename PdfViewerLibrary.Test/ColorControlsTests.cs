using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PdfViewerLibrary.ColorControls;
using PdfViewerLibrary.ColorControls.Model;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the color panel, its drop-down form and the color picker.
    /// </summary>
    public class ColorControlsTests
    {
        private const int WmKeyDown = 0x0100;

        // Unsorted custom palette laid out in two columns:  Red  Lime / Blue  Yellow.
        private static readonly Color[] Palette = { Color.Red, Color.Lime, Color.Blue, Color.Yellow };

#if !GTK
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
#endif

        [Fact]
        public void ClickingAColorWell_PicksTheColorPaintedThere()
        {
            WithPanel((panel, changes) =>
            {
                var blue = WellCenter(panel, 1, 0);

                panel.Hover(blue);
                panel.ClickIt();

                Assert.Equal(Color.Blue, panel.Color);
                Assert.Equal(new[] { Color.Blue }, changes);
                using (var bitmap = Render(panel))
                {
                    Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(blue.X, blue.Y).ToArgb());
                }
            });
        }

        [Fact]
        public void ArrowKeysAndEnter_MoveAcrossTheWellsAndPick()
        {
            WithPanel((panel, changes) =>
            {
                panel.Hover(WellCenter(panel, 0, 0));

                panel.Key(Keys.Right);
                panel.Key(Keys.Enter);
                Assert.Equal(Color.Lime, panel.Color);

                panel.Key(Keys.Down);
                panel.Key(Keys.Enter);
                Assert.Equal(Color.Yellow, panel.Color);

                panel.Key(Keys.Left);
                panel.Key(Keys.Enter);
                Assert.Equal(Color.Blue, panel.Color);

                panel.Key(Keys.Up);
                panel.Key(Keys.Enter);
                Assert.Equal(Color.Red, panel.Color);

                // Moving past the edges wraps around.
                panel.Key(Keys.Left);
                panel.Key(Keys.Up);
                panel.Key(Keys.Enter);
                Assert.Equal(Color.Yellow, panel.Color);

                Assert.Equal(new[] { Color.Lime, Color.Yellow, Color.Blue, Color.Red, Color.Yellow }, changes);
            });
        }

        [Fact]
        public void KeysWithoutAHoveredWell_StartFromTheEnds()
        {
            WithPanel((panel, changes) =>
            {
                panel.Color = Color.Lime;
                panel.LeaveIt();

                panel.Key(Keys.Right);
                panel.Key(Keys.Enter);

                // From the picked Lime well, Right wraps to the start of the row.
                Assert.Equal(Color.Red, panel.Color);
            });
        }

        [Fact]
        public void ADisabledPanel_IgnoresTheKeyboard()
        {
            WithPanel((panel, changes) =>
            {
                panel.Enabled = false;

                panel.Key(Keys.Right);
                panel.Key(Keys.Enter);
                panel.Hover(WellCenter(panel, 0, 0));
                panel.LeaveIt();

                Assert.Empty(changes);
            });
        }

        [Fact]
        public void ArrowKeys_AreInputKeys()
        {
            WithPanel((panel, changes) =>
            {
                Assert.True(panel.IsInput(Keys.Left));
                Assert.True(panel.IsInput(Keys.Right));
                Assert.True(panel.IsInput(Keys.Up));
                Assert.True(panel.IsInput(Keys.Down));
                Assert.False(panel.IsInput(Keys.A));
            });
        }

        [Fact]
        public void Color_NotInThePalette_FallsBackToTheFirstWell()
        {
            WithPanel((panel, changes) =>
            {
                panel.Color = Color.Purple;

                Assert.Equal(Color.Red, panel.Color);
            });
        }

        [Fact]
        public void Columns_SizeThePanel()
        {
            WithPanel((panel, changes) =>
            {
                var border = panel.ClientSize.Width - 2 * 16;

                panel.Columns = 1;
                Assert.Equal(new Size(16 + border, 4 * 16 + border), panel.ClientSize);

                // More columns than wells is capped.
                panel.Columns = 10;
                Assert.Equal(4, panel.Columns);
                Assert.Equal(new Size(4 * 16 + border, 16 + border), panel.ClientSize);

                // Zero fits the columns to the panel width.
                panel.Columns = 0;
                Assert.Equal(0, panel.Columns);
            });
        }

        [Fact]
        public void ColorWellSize_SmallerThanTheBorders_Throws()
        {
            WithPanel((panel, changes) =>
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => panel.ColorWellSize = new Size(2, 2));

                panel.ColorWellSize = new Size(20, 20);
                Assert.Equal(new Size(20, 20), panel.ColorWellSize);
                Assert.True(panel.ShouldSerializeColorWellSize());

                panel.ResetColorWellSize();
                Assert.False(panel.ShouldSerializeColorWellSize());
            });
        }

        [Fact]
        public void ResetAndShouldSerialize_ReflectTheDefaults()
        {
            WithPanel((panel, changes) =>
            {
                Assert.True(panel.ShouldSerializeCustomColors());
                panel.ResetCustomColors();
                Assert.False(panel.ShouldSerializeCustomColors());
                Assert.Equal(32, panel.CustomColors.Length);

                panel.CustomColors = null;
                Assert.Equal(new[] { Color.White }, panel.CustomColors);

                panel.ColorSet = ColorSet.Web;
                panel.Color = Color.Red;
                Assert.True(panel.ShouldSerializeColor());
                panel.ResetColor();
                Assert.Equal(Color.Black, panel.Color);
                Assert.False(panel.ShouldSerializeColor());
            });
        }

        [Theory]
        [InlineData(ColorSortOrder.Name)]
        [InlineData(ColorSortOrder.Brightness)]
        [InlineData(ColorSortOrder.Hue)]
        [InlineData(ColorSortOrder.Saturation)]
        [InlineData(ColorSortOrder.Distance)]
        [InlineData(ColorSortOrder.Unsorted)]
        public void SortingTheWebPalette_KeepsThePickedColor(ColorSortOrder order)
        {
            WithPanel((panel, changes) =>
            {
                panel.ColorSet = ColorSet.Web;
                panel.Color = Color.Orange;

                panel.ColorSortOrder = order;

                Assert.Equal(order, panel.ColorSortOrder);
                Assert.Equal(Color.Orange, panel.Color);
                using (var bitmap = Render(panel))
                {
                    Assert.False(ImageAssert.IsUniform(bitmap, new Rectangle(Point.Empty, bitmap.Size), Color.White));
                }
            });
        }

        [Fact]
        public void SystemPalette_ContainsTheSystemColors()
        {
            WithPanel((panel, changes) =>
            {
                panel.ColorSet = ColorSet.System;
                panel.Color = SystemColors.Control;

                Assert.Equal(ColorSet.System, panel.ColorSet);
                Assert.Equal(SystemColors.Control, panel.Color);
                panel.SystemColorsChange();
                Assert.Equal(SystemColors.Control, panel.Color);
            });
        }

        [Theory]
        [InlineData(BorderStyle.None)]
        [InlineData(BorderStyle.FixedSingle)]
        [InlineData(BorderStyle.Fixed3D)]
        public void BorderStyle_IsPaintedAroundTheWells(BorderStyle style)
        {
            WithPanel((panel, changes) =>
            {
                panel.BorderStyle = style;
                panel.Focus();

                Assert.Equal(style, panel.BorderStyle);
                using (var bitmap = Render(panel))
                {
                    Assert.Equal(Color.Red.ToArgb(),
                        bitmap.GetPixel(WellCenter(panel, 0, 0).X, WellCenter(panel, 0, 0).Y).ToArgb());
                }
            });
        }

        [Fact]
        public void PanelWithCapture_ClosesOnEscapeOrAClickOutside()
        {
            Ui.Run(() =>
            {
                var panel = new TestPanelWithCapture { ParentWidth = 200 };
                var form = Ui.Host(panel);
                panel.Dock = DockStyle.None;
                var closing = 0;
                panel.PanelClosing += (s, e) => closing++;

                Assert.Equal(200, panel.PreferredWidth);
                panel.Key(Keys.Escape);
                panel.Capture = true;
                panel.MouseAt(MouseButtons.Left, -5, -5, down: true);
                panel.MouseAt(MouseButtons.Left, -5, -5, down: false);

                Assert.Equal(2, closing);
                Assert.True(panel.Capture);
                form.Close();
            });
        }

        [Fact]
        public void PanelForm_ForwardsItsPropertiesToThePanel()
        {
            Ui.Run(() =>
            {
                using (var form = new ColorPanelForm())
                {
                    form.ColorSortOrder = ColorSortOrder.Unsorted;
                    form.ColorSet = ColorSet.Custom;
                    form.CustomColors = Palette;
                    form.ColorWellSize = new Size(20, 20);
                    form.Columns = 2;
                    form.PanelBorderStyle = BorderStyle.Fixed3D;
                    form.Color = Color.Blue;
                    form.ParentWidth = 120;

                    Assert.Equal(ColorSortOrder.Unsorted, form.ColorSortOrder);
                    Assert.Equal(ColorSet.Custom, form.ColorSet);
                    Assert.Equal(Palette, form.CustomColors);
                    Assert.Equal(new Size(20, 20), form.ColorWellSize);
                    Assert.Equal(2, form.Columns);
                    Assert.Equal(BorderStyle.Fixed3D, form.PanelBorderStyle);
                    Assert.Equal(Color.Blue, form.Color);
                }
            });
        }

        [Fact]
        public void Picker_DropDownPicksTheColorChosenInThePanel()
        {
            WithPicker((picker, changes) =>
            {
                var seen = Ui.WhenShown<ColorPanelForm>(dropDown =>
                {
                    Assert.Equal(Color.Red, dropDown.Color);
                    dropDown.Color = Color.Blue;
                    dropDown.DialogResult = DialogResult.OK;
                });
                picker.Color = Color.Red;

                picker.ShowDropdown();

                Assert.True(seen());
                Assert.Equal(Color.Blue, picker.Color);
                Assert.Equal(new[] { Color.Blue }, changes);
            });
        }

        [Fact]
        public void Picker_DropDownClosedWithEscape_KeepsTheColor()
        {
            WithPicker((picker, changes) =>
            {
                var seen = Ui.WhenShown<ColorPanelForm>(dropDown =>
                {
                    var panel = Ui.Find<ColorPanel>(dropDown, "_colorPanel");
#if GTK
                    Gtk.Windows.Forms.Automation.UiAutomation.Attach(dropDown).PressKey(panel, Keys.Escape);
#else
                    SendMessage(panel.Handle, WmKeyDown, (IntPtr)Keys.Escape, IntPtr.Zero);
#endif
                });
                picker.Color = Color.Red;

                picker.ShowDropdown();

                Assert.True(seen());
                Assert.Equal(Color.Red, picker.Color);
                Assert.Empty(changes);
            });
        }

        [Fact]
        public void Picker_ClickingTheComboButtonOpensTheDropDown()
        {
            WithPicker((picker, changes) =>
            {
                var seen = Ui.WhenShown<ColorPanelForm>(dropDown => dropDown.DialogResult = DialogResult.Cancel);
                var button = new Point(picker.ClientSize.Width - 4, picker.ClientSize.Height / 2);

                picker.MouseAt(MouseButtons.Left, button, down: true);
                picker.MouseAt(MouseButtons.Left, button, down: false);

                Assert.True(seen());
            });
        }

        [Fact]
        public void Picker_PaintsTheColorSwatchAndOptionallyItsName()
        {
            WithPicker((picker, changes) =>
            {
                picker.Color = Color.Blue;
                picker.DisplayColorName = true;
                picker.Focus();

                using (var bitmap = Render(picker))
                {
                    Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(10, picker.Height / 2).ToArgb());
                }

                picker.DisplayColor = false;
                picker.Enabled = false;
                using (var bitmap = Render(picker))
                {
                    Assert.NotEqual(Color.Blue.ToArgb(), bitmap.GetPixel(10, picker.Height / 2).ToArgb());
                }
            });
        }

        [Fact]
        public void Picker_PropertiesRoundTrip()
        {
            WithPicker((picker, changes) =>
            {
                picker.BorderStyle = BorderStyle.Fixed3D;
                picker.PanelBorderStyle = BorderStyle.None;
                picker.ColorSet = ColorSet.System;
                picker.ColorSortOrder = ColorSortOrder.Hue;
                picker.ColorWellSize = new Size(12, 12);
                picker.Columns = -3;
                picker.CustomColors = new Color[0];
                picker.TextRefresh = "Pick";
                picker.Font = new Font(picker.Font.FontFamily, 14);

                Assert.Equal(BorderStyle.Fixed3D, picker.BorderStyle);
                Assert.Equal(BorderStyle.None, picker.PanelBorderStyle);
                Assert.Equal(ColorSet.System, picker.ColorSet);
                Assert.Equal(ColorSortOrder.Hue, picker.ColorSortOrder);
                Assert.Equal(new Size(12, 12), picker.ColorWellSize);
                Assert.Equal(0, picker.Columns);
                Assert.Equal(new[] { Color.White }, picker.CustomColors);
                Assert.Equal("Pick", picker.TextRefresh);
                Assert.True(picker.ShouldSerialize_Text());
                Assert.True(picker.ShouldSerializeColorWellSize());
                Assert.Throws<System.ComponentModel.InvalidEnumArgumentException>(
                    () => picker.BorderStyle = (BorderStyle)42);

                picker.Reset_Text();
                picker.ResetColor();
                picker.ResetColorWellSize();
                picker.ResetCustomColors();
                Assert.False(picker.ShouldSerialize_Text());
                Assert.False(picker.ShouldSerializeColor());
                Assert.False(picker.ShouldSerializeColorWellSize());
                Assert.False(picker.ShouldSerializeCustomColors());
            });
        }

        private static Point WellCenter(ColorPanel panel, int row, int column)
        {
            var border = (panel.ClientSize.Width - 2 * panel.ColorWellSize.Width) / 2;
            return new Point(border + column * 16 + 8, border + row * 16 + 8);
        }

        private static Bitmap Render(Control control)
        {
#if GTK
            return Ui.Capture(control);
#else
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        private static void WithPanel(Action<TestColorPanel, List<Color>> test)
        {
            Ui.Run(() =>
            {
                var panel = new TestColorPanel();
                var form = Ui.Host(panel);
                panel.Dock = DockStyle.None;
                panel.ColorSortOrder = ColorSortOrder.Unsorted;
                panel.ColorSet = ColorSet.Custom;
                panel.CustomColors = Palette;
                panel.Columns = 2;
                Ui.Pump();
                var changes = new List<Color>();
                panel.ColorChanged += (s, e) => changes.Add(e.Color);
                try
                {
                    test(panel, changes);
                }
                finally
                {
                    form.Close();
                }
            });
        }

        private static void WithPicker(Action<TestColorPicker, List<Color>> test)
        {
            Ui.Run(() =>
            {
                var picker = new TestColorPicker();
                var form = Ui.Host(picker);
                picker.Dock = DockStyle.None;
                picker.Width = 180;
                var changes = new List<Color>();
                picker.ColorChanged += (s, e) => changes.Add(e.Color);
                try
                {
                    test(picker, changes);
                }
                finally
                {
                    form.Close();
                }
            });
        }

        /// <summary>
        /// Exposes the input handlers the window would otherwise call.
        /// </summary>
        private sealed class TestColorPanel : ColorPanel
        {
            public void Hover(Point point)
            {
                OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, point.X, point.Y, 0));
            }

            public void ClickIt()
            {
                OnClick(EventArgs.Empty);
            }

            public void LeaveIt()
            {
                OnMouseLeave(EventArgs.Empty);
            }

            public void Key(Keys key)
            {
                OnKeyDown(new KeyEventArgs(key));
            }

            public bool IsInput(Keys key)
            {
                return IsInputKey(key);
            }

            public void SystemColorsChange()
            {
                OnSystemColorsChanged(EventArgs.Empty);
            }
        }

        private sealed class TestPanelWithCapture : ColorPanelWithCapture
        {
            public int PreferredWidth => GetPreferredWidth();

            public void Key(Keys key)
            {
                OnKeyDown(new KeyEventArgs(key));
            }

            public void MouseAt(MouseButtons button, int x, int y, bool down)
            {
                var args = new MouseEventArgs(button, 1, x, y, 0);
                if (down)
                {
                    OnMouseDown(args);
                }
                else
                {
                    OnMouseUp(args);
                }
            }
        }

        private sealed class TestColorPicker : ColorPicker
        {
            public void MouseAt(MouseButtons button, Point point, bool down)
            {
                var args = new MouseEventArgs(button, 1, point.X, point.Y, 0);
                if (down)
                {
                    OnMouseDown(args);
                }
                else
                {
                    OnMouseUp(args);
                }
            }
        }
    }
}
