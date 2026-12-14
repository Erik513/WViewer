using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.UI.Controls
{
    internal enum LibraryPage
    {
        Presets,
        QuickLinks
    }

    /// <summary>
    /// Covers the views while presets or quick links are edited, each on a page of its own. It only changes what is
    /// stored; the window takes it over when the page is closed.
    /// </summary>
    internal sealed class LibraryView : ErikwnkWFUI.Controls.Panel
    {
        private const int MaximumWidth = 900;
        private const int Edge = 24;

        private readonly TableLayoutPanel content;
        private readonly Label heading;
        private readonly PresetsPage presets;
        private Control editor;
        private string editorTitle;

        internal event EventHandler CloseRequested;
        /// <summary>Load the preset; true: in a window of its own.</summary>
        internal event Action<string, bool> LoadRequested;
        /// <summary>Layout or addresses of the preset changed, or it was deleted.</summary>
        internal event Action<string> PresetChanged;
        internal event Action<string, string> PresetRenamed;

        internal LibraryView(IPresetService presetService, IStreamSiteService siteService, IEnumerable<StreamLayoutOption> layouts,
            Data.Repositories.ViewSettingsStore settings = null)
        {
            AutoScroll = true;
            Dock = DockStyle.Fill;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDark);

            presets = new PresetsPage(presetService, siteService, layouts.ToList(), settings);
            presets.LoadRequested += (name, newWindow) => LoadRequested?.Invoke(name, newWindow);
            presets.PresetChanged += name => PresetChanged?.Invoke(name);
            presets.PresetRenamed += (oldName, newName) => PresetRenamed?.Invoke(oldName, newName);
            Sites = new QuickLinksPage(siteService, settings);
            foreach (var page in new LibraryPageControl[] { presets, Sites })
            {
                page.EditorRequested += ShowEditor;
                page.EditorClosed += CloseEditor;
            }

            heading = UIStyles.Labels.CreateStandard("");
            heading.Font = UIStyles.Fonts.Title;
            heading.AutoSize = true;
            UIStyles.Localize(heading, l => l.Text = Title);
            var close = LibraryControls.Symbol(UIStyles.Buttons.Presets.Close, "Close", () =>
            {
                if (editor != null)
                    CloseEditor();
                else
                    CloseRequested?.Invoke(this, EventArgs.Empty);
            });
            var header = LibraryControls.CreateRow(new Control[] { heading }, new[] { 100f }, close);
            heading.Anchor = AnchorStyles.Left;
            header.Margin = new Padding(0, 0, 0, 16);

            content = LibraryControls.CreateTable(100f);
            content.Dock = DockStyle.None;
            content.Location = new Point(Edge, Edge);
            content.Controls.Add(header);
            content.Controls.Add(presets);
            content.Controls.Add(Sites);
            Controls.Add(content);

            ShowPage(LibraryPage.Presets);
        }

        internal LibraryPage Page { get; private set; }

        internal PresetsPage Presets => presets;

        internal QuickLinksPage Sites { get; }

        private string Title => editor != null ? editorTitle : Loc.S(Page == LibraryPage.Presets ? "Presets" : "Quick links");

        /// <summary>True while a preset or a quick link is edited in the place of the list.</summary>
        internal bool IsEditing => editor != null;

        // The editor takes the place of the page; closing it brings the page back, filled anew.
        private void ShowEditor(Control control, string title)
        {
            CloseEditor();
            editor = control;
            editorTitle = Loc.S(title);
            presets.Visible = false;
            Sites.Visible = false;
            control.Margin = Padding.Empty;
            content.Controls.Add(control);
            heading.Text = Title;
            AutoScrollPosition = Point.Empty;
        }

        internal void CloseEditor()
        {
            if (editor == null)
                return;

            var old = editor;
            editor = null;
            LibraryControls.Remove(old);
            ShowPage(Page);
            Current.Reload();
        }

        private LibraryPageControl Current => Page == LibraryPage.Presets ? presets : (LibraryPageControl)Sites;

        internal void ShowPage(LibraryPage page)
        {
            Page = page;
            CloseEditorQuietly();
            heading.Text = Title;
            presets.Visible = page == LibraryPage.Presets;
            Sites.Visible = page == LibraryPage.QuickLinks;
            AutoScrollPosition = Point.Empty;
        }

        /// <summary>
        /// Fills the shown page. The loaded preset <paramref name="active"/> is selected; a new preset starts with
        /// what the window shows.
        /// </summary>
        internal void Reload(string active, string layout, IReadOnlyList<string> addresses)
        {
            presets.Show(active, layout, addresses);
            Current.Reload();
        }

        /// <summary>The presets were changed elsewhere: the shown page follows and keeps its selection.</summary>
        internal void PresetsChanged(string oldName, string newName)
        {
            presets.Follow(oldName, newName);
            if (Page == LibraryPage.Presets)
                presets.Reload();
        }

        /// <summary>Saves what was typed and not confirmed yet.</summary>
        internal void Commit()
        {
            Current.Commit();
            CloseEditorQuietly();
        }

        private void CloseEditorQuietly()
        {
            if (editor == null)
                return;

            LibraryControls.Remove(editor);
            editor = null;
        }

        /// <summary>Brings a quick link up for editing, or the row for a new one when <paramref name="site"/> is null.</summary>
        internal void FocusSite(StreamSite site, bool delete) => Sites.FocusSite(this, site, delete);

        // The page is as wide as the window allows, up to a limit, and stands in the middle.
        protected override void OnLayout(LayoutEventArgs levent)
        {
            if (content != null)
            {
                int width = Math.Max(0, Math.Min(MaximumWidth, ClientSize.Width - 2 * Edge));
                if (content.MaximumSize.Width != width)
                {
                    content.MinimumSize = Size.Empty;
                    content.MaximumSize = new Size(width, 0);
                    content.MinimumSize = new Size(width, 0);
                }

                content.Left = Math.Max(Edge, (ClientSize.Width - width) / 2);
            }

            base.OnLayout(levent);
        }
    }
}
