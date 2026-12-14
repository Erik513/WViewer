using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Styles;
using WViewer.Localization;
using Button = System.Windows.Forms.Button;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>The pieces the library pages are built from.</summary>
    internal static class LibraryControls
    {
        internal const int ButtonSize = 32;

        internal static void Setup(TableLayoutPanel table, params float[] percentColumns)
        {
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.Dock = DockStyle.Top;
            table.Margin = Padding.Empty;
            table.BackColor = Color.Transparent;
            foreach (float percent in percentColumns)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
            table.ColumnCount = percentColumns.Length;
        }

        internal static TableLayoutPanel CreateTable(params float[] percentColumns)
        {
            var table = UIStyles.TableLayoutPanels.CreateTransparent(Math.Max(1, percentColumns.Length), 1);
            table.ColumnStyles.Clear();
            Setup(table, percentColumns);
            return table;
        }

        // A row: its fields share the width, the buttons behind them take what they need.
        internal static TableLayoutPanel CreateRow(Control[] fields, float[] shares, params Control[] buttons)
        {
            var row = CreateTable(shares);
            foreach (var _ in buttons)
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnCount = shares.Length + buttons.Length;
            row.RowCount = 1;
            row.Margin = new Padding(0, 0, 0, 6);

            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].Anchor = AnchorStyles.Left | AnchorStyles.Right;
                fields[i].Margin = new Padding(0, 0, 8, 0);
                row.Controls.Add(fields[i], i, 0);
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Anchor = AnchorStyles.None;
                buttons[i].Margin = new Padding(0, 0, 4, 0);
                row.Controls.Add(buttons[i], shares.Length + i, 0);
            }

            return row;
        }

        internal static TextBox CreateField(string text, string english)
        {
            var field = UIStyles.TextBoxes.CreateStandard(text, Loc.S(english));
            UIStyles.Localize(field, f => ((ErikwnkWFUI.Controls.TextField)f).Placeholder = Loc.S(english));
            PlaceholderRefit.Apply(field);
            return field;
        }

        internal static Label CreateText(string text)
        {
            var label = UIStyles.Labels.CreateStandard(text);
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            return label;
        }

        internal static Button Symbol(UIButtonPreset preset, string english, Action action)
        {
            var button = UIStyles.Buttons.CreateSymbol(preset, Loc.S(english), new Size(ButtonSize, ButtonSize));
            Loc.BindButtonToolTip(button, english);
            button.AccessibleName = Loc.S(english);
            button.Click += (sender, args) => action();
            return button;
        }

        internal static Button TextButton(string text, Action action, bool primary = false)
        {
            var button = primary ? UIStyles.Buttons.CreatePrimary(text) : UIStyles.Buttons.CreateStandard(text);
            button.Size = new Size(Math.Max(100, TextRenderer.MeasureText(text, button.Font).Width + 32), ButtonSize);
            button.Margin = new Padding(0, 0, 8, 0);
            button.Click += (sender, args) => action();
            return button;
        }

        internal static void OnEnter(TextBox field, Action action)
        {
            field.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter)
                    return;

                args.SuppressKeyPress = true;
                action();
            };
        }

        internal static void Clear(Control container)
        {
            var old = container.Controls.Cast<Control>().ToList();
            container.Controls.Clear();
            foreach (var control in old)
                SafeDispose.Run(control);
        }

        /// <summary>Puts <paramref name="replacement"/> where <paramref name="row"/> is and hides the row.</summary>
        internal static void Replace(Control row, Control replacement)
        {
            var parent = row.Parent;
            int index = parent.Controls.GetChildIndex(row);
            row.Visible = false;
            parent.Controls.Add(replacement);
            parent.Controls.SetChildIndex(replacement, index);
        }

        /// <summary>Takes one control out of its container; the others stay as they are.</summary>
        internal static void Remove(Control control)
        {
            control.Parent?.Controls.Remove(control);
            SafeDispose.Run(control);
        }

        /// <summary>A small heading above a field.</summary>
        internal static Label CreateHeading(string english)
        {
            var text = CreateText(Loc.S(english));
            text.Margin = new Padding(0, 0, 0, 4);
            UIStyles.Colors.Follow(text, () => text.ForeColor = UIStyles.Colors.TextSecondary);
            return text;
        }

        /// <summary>The outline of a rectangle with rounded corners.</summary>
        internal static System.Drawing.Drawing2D.GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>A button that opens a menu of the quick links; <paramref name="pick"/> gets the address of the chosen one.</summary>
        /// <remarks>The menu is filled when it is opened: the quick links may have changed since.</remarks>
        internal static Button SitePicker(WViewer.Logic.Interfaces.IStreamSiteService sites, Action<string> pick)
        {
            var menu = UIStyles.ContextMenuStrips.CreateStandard();
            menu.ShowImageMargin = false;
            var toggle = new MenuToggle();
            Button button = null;
            button = Symbol(UIStyles.Buttons.Presets.Down.WithColors(null), "Insert quick link", () =>
            {
                if (!toggle.ShouldOpen())
                    return;

                menu.Items.Clear();
                foreach (var site in sites.LoadSites())
                {
                    string url = site.Url;
                    menu.Items.Add(site.Name.Replace("&", "&&"), null, (sender, args) => pick(url));
                }

                if (menu.Items.Count > 0)
                    menu.Show(button, new Point(0, button.Height));
            });
            toggle.Watch(menu, button);
            button.Disposed += (sender, args) => menu.Dispose();
            return button;
        }
    }
}
