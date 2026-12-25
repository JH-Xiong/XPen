/* Copyright (c) 2006-2007, Peter Golde
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or without
 * modification, are permitted provided that the following conditions are
 * met:
 *
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 *
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 *
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PurplePen
{
    // Flat chrome for the existing main window. Menu order, toolbar contents,
    // and the description sheet are left exactly as they are.
    static class XPenTheme
    {
        public static readonly Color Ink = Color.FromArgb(31, 26, 34);
        public static readonly Color Muted = Color.FromArgb(107, 98, 112);
        public static readonly Color Line = Color.FromArgb(227, 220, 230);
        public static readonly Color Pen = Color.FromArgb(176, 65, 145);
        public static readonly Color PenSoft = Color.FromArgb(247, 238, 244);
        public static readonly Color Bar = Color.FromArgb(251, 250, 252);
        public static readonly Color Map = Color.FromArgb(217, 217, 217);
        public static readonly Color Icon = Color.FromArgb(72, 64, 78);
        public static readonly Color IconDisabled = Color.FromArgb(168, 160, 174);

        static string uiFontFamily;
        static bool uiFontChecked;
        static readonly Dictionary<string, Font> uiFontCache = new Dictionary<string, Font>();

        public static string UiFontFamily
        {
            get
            {
                if (!uiFontChecked)
                {
                    uiFontChecked = true;
                    // Prefer Microsoft YaHei UI for WinForms (compact vertical metrics matching controls).
                    string[] candidates = { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑" };
                    foreach (string name in candidates)
                    {
                        if (PurplePen.MapModel.GdiplusFontLoader.FontFamilyIsInstalled(name))
                        {
                            uiFontFamily = name;
                            break;
                        }
                    }
                }
                return uiFontFamily;
            }
        }

        // Replace default Chinese Windows SimSun / Microsoft Sans Serif UI fonts with Microsoft YaHei UI
        // after InitializeComponent so AutoScaleMode.Font layout dimensions are preserved.
        public static void ApplyUiFont(Control root)
        {
            if (root == null || string.IsNullOrEmpty(UiFontFamily))
                return;

            Font replacement = GetReplacementUiFont(root.Font);
            if (replacement != null)
                root.Font = replacement;

            ToolStrip toolStrip = root as ToolStrip;
            if (toolStrip != null)
                ApplyUiFontToToolStripItems(toolStrip.Items);

            foreach (Control child in root.Controls)
                ApplyUiFont(child);
        }

        static void ApplyUiFontToToolStripItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                Font replacement = GetReplacementUiFont(item.Font);
                if (replacement != null)
                    item.Font = replacement;

                ToolStripDropDownItem dropDown = item as ToolStripDropDownItem;
                if (dropDown != null && dropDown.HasDropDownItems)
                    ApplyUiFontToToolStripItems(dropDown.DropDownItems);
            }
        }

        static Font GetReplacementUiFont(Font current)
        {
            if (current == null)
                return null;

            string fam = current.FontFamily.Name;
            bool shouldReplace =
                string.Equals(fam, "SimSun", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fam, "宋体", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fam, "NSimSun", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fam, "新宋体", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fam, "Microsoft Sans Serif", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fam, "MS Sans Serif", StringComparison.OrdinalIgnoreCase);

            if (!shouldReplace)
                return null;

            string targetFamily = UiFontFamily;
            string key = targetFamily + "|" + current.SizeInPoints.ToString("R") + "|" + ((int)current.Style).ToString();
            Font cached;
            if (!uiFontCache.TryGetValue(key, out cached))
            {
                cached = new Font(targetFamily, current.SizeInPoints, current.Style, GraphicsUnit.Point);
                uiFontCache[key] = cached;
            }
            return cached;
        }

        internal enum MenuIconKind
        {
            Open,
            Save
        }

        static Bitmap openIconBitmap;
        static Bitmap saveIconBitmap;

        public static void Apply(MenuStrip menu, ToolStrip toolbar, StatusStrip status, Control mapCanvas, SplitContainer split, params RadioButton[] choices)
        {
            XPenToolStripRenderer renderer = new XPenToolStripRenderer();
            menu.Renderer = toolbar.Renderer = status.Renderer = renderer;

            ApplyModernMenuIcons(menu.Items);
            ApplyModernMenuIcons(toolbar.Items);

            menu.BackColor = Color.White;
            menu.ForeColor = Ink;
            toolbar.BackColor = Bar;
            toolbar.ForeColor = Ink;
            toolbar.Padding = new Padding(6, 4, 6, 4);
            toolbar.ImageScalingSize = new Size(16, 16);
            toolbar.AutoSize = true;
            foreach (ToolStripItem item in toolbar.Items)
            {
                ToolStripButton button = item as ToolStripButton;
                ToolStripDropDownButton drop = item as ToolStripDropDownButton;
                if (button == null && drop == null)
                    continue;

                item.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
                item.TextImageRelation = TextImageRelation.ImageBeforeText;
                item.Margin = new Padding(2, 1, 2, 1);
                item.Padding = new Padding(6, 3, 6, 3);
            }
            status.BackColor = Bar;
            status.ForeColor = Muted;

            if (mapCanvas != null)
                mapCanvas.BackColor = Map;
            if (split != null)
                split.BackColor = Line;

            foreach (RadioButton choice in choices)
            {
                choice.FlatStyle = FlatStyle.Flat;
                choice.FlatAppearance.BorderSize = 0;
                choice.FlatAppearance.CheckedBackColor = PenSoft;
                choice.FlatAppearance.MouseOverBackColor = PenSoft;
                choice.ForeColor = Ink;
            }
        }

        static void ApplyModernMenuIcons(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                MenuIconKind kind;
                if (TryGetMenuIcon(item, out kind))
                    item.Image = GetCachedMenuIcon(kind);

                ToolStripDropDownItem dropDownItem = item as ToolStripDropDownItem;
                if (dropDownItem != null && dropDownItem.HasDropDownItems)
                    ApplyModernMenuIcons(dropDownItem.DropDownItems);
            }
        }

        static Bitmap GetCachedMenuIcon(MenuIconKind kind)
        {
            if (kind == MenuIconKind.Open)
            {
                if (openIconBitmap == null)
                    openIconBitmap = CreateMenuIconBitmap(MenuIconKind.Open, 32, Icon);
                return openIconBitmap;
            }

            if (saveIconBitmap == null)
                saveIconBitmap = CreateMenuIconBitmap(MenuIconKind.Save, 32, Icon);
            return saveIconBitmap;
        }

        static Bitmap CreateMenuIconBitmap(MenuIconKind kind, int size, Color color)
        {
            Bitmap bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                DrawMenuIcon(g, new Rectangle(0, 0, size, size), kind, color);
            }
            return bitmap;
        }

        internal static bool TryGetMenuIcon(ToolStripItem item, out MenuIconKind kind)
        {
            if (item != null)
            {
                string name = item.Name;
                if (string.Equals(name, "openMenu", StringComparison.Ordinal) ||
                    string.Equals(name, "openToolStripButton", StringComparison.Ordinal))
                {
                    kind = MenuIconKind.Open;
                    return true;
                }
                if (string.Equals(name, "saveMenu", StringComparison.Ordinal) ||
                    string.Equals(name, "saveToolStripButton", StringComparison.Ordinal))
                {
                    kind = MenuIconKind.Save;
                    return true;
                }
            }

            kind = MenuIconKind.Open;
            return false;
        }

        internal static void DrawMenuIcon(Graphics g, Rectangle bounds, MenuIconKind kind, Color color)
        {
            float s = Math.Min(bounds.Width, bounds.Height);
            if (s <= 2f)
                return;

            float ox = bounds.X + (bounds.Width - s) * 0.5f;
            float oy = bounds.Y + (bounds.Height - s) * 0.5f;
            float u = s / 16f;
            float stroke = Math.Max(1.25f, 1.4f * u);

            SmoothingMode savedSmoothing = g.SmoothingMode;
            PixelOffsetMode savedPixelOffset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            try
            {
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;

                    if (kind == MenuIconKind.Open)
                        DrawOpenIcon(g, pen, color, ox, oy, u);
                    else
                        DrawSaveIcon(g, pen, color, ox, oy, u);
                }
            }
            finally
            {
                g.SmoothingMode = savedSmoothing;
                g.PixelOffsetMode = savedPixelOffset;
            }
        }

        static void DrawOpenIcon(Graphics g, Pen pen, Color color, float ox, float oy, float u)
        {
            float r = 1.2f * u;
            float d = r * 2f;

            using (GraphicsPath back = new GraphicsPath())
            {
                back.AddLine(ox + 2.0f * u, oy + 13.0f * u, ox + 1.8f * u, oy + 3.2f * u + r);
                back.AddArc(ox + 1.8f * u, oy + 3.2f * u, d, d, 180f, 90f);
                back.AddLine(ox + 1.8f * u + r, oy + 3.2f * u, ox + 5.8f * u, oy + 3.2f * u);
                back.AddLine(ox + 5.8f * u, oy + 3.2f * u, ox + 7.2f * u, oy + 4.9f * u);
                back.AddLine(ox + 7.2f * u, oy + 4.9f * u, ox + 12.6f * u - r, oy + 4.9f * u);
                back.AddArc(ox + 12.6f * u - d, oy + 4.9f * u, d, d, 270f, 90f);
                back.AddLine(ox + 12.6f * u, oy + 4.9f * u + r, ox + 12.6f * u, oy + 6.9f * u);
                g.DrawPath(pen, back);
            }

            PointF[] flapPoints = new[]
            {
                new PointF(ox + 3.4f * u, oy + 6.9f * u),
                new PointF(ox + 14.2f * u, oy + 6.9f * u),
                new PointF(ox + 12.8f * u, oy + 13.0f * u),
                new PointF(ox + 2.0f * u, oy + 13.0f * u)
            };

            using (GraphicsPath flap = new GraphicsPath())
            {
                flap.AddPolygon(flapPoints);
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(24, color)))
                    g.FillPath(fill, flap);
                g.DrawPath(pen, flap);
            }
        }

        static void DrawSaveIcon(Graphics g, Pen pen, Color color, float ox, float oy, float u)
        {
            float r = 1.2f * u;
            float d = r * 2f;

            using (GraphicsPath body = new GraphicsPath())
            {
                body.AddArc(ox + 2.4f * u, oy + 2.3f * u, d, d, 180f, 90f);
                body.AddLine(ox + 2.4f * u + r, oy + 2.3f * u, ox + 11.0f * u, oy + 2.3f * u);
                body.AddLine(ox + 11.0f * u, oy + 2.3f * u, ox + 13.6f * u, oy + 4.9f * u);
                body.AddLine(ox + 13.6f * u, oy + 4.9f * u, ox + 13.6f * u, oy + 13.7f * u - r);
                body.AddArc(ox + 13.6f * u - d, oy + 13.7f * u - d, d, d, 0f, 90f);
                body.AddLine(ox + 13.6f * u - r, oy + 13.7f * u, ox + 2.4f * u + r, oy + 13.7f * u);
                body.AddArc(ox + 2.4f * u, oy + 13.7f * u - d, d, d, 90f, 90f);
                body.CloseFigure();

                using (SolidBrush fill = new SolidBrush(Color.FromArgb(20, color)))
                    g.FillPath(fill, body);
                g.DrawPath(pen, body);
            }

            g.DrawLines(pen, new[]
            {
                new PointF(ox + 5.0f * u, oy + 2.3f * u),
                new PointF(ox + 5.0f * u, oy + 5.5f * u),
                new PointF(ox + 10.0f * u, oy + 5.5f * u),
                new PointF(ox + 10.0f * u, oy + 2.3f * u)
            });

            g.DrawLines(pen, new[]
            {
                new PointF(ox + 4.6f * u, oy + 13.7f * u),
                new PointF(ox + 4.6f * u, oy + 8.9f * u),
                new PointF(ox + 11.4f * u, oy + 8.9f * u),
                new PointF(ox + 11.4f * u, oy + 13.7f * u)
            });
        }
    }

    sealed class XPenToolStripRenderer : ToolStripProfessionalRenderer
    {
        public XPenToolStripRenderer()
            : base(new XPenColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Color color = e.ToolStrip is StatusStrip || e.ToolStrip is ToolStripDropDown ? Color.White : e.ToolStrip.BackColor;
            if (e.ToolStrip is MenuStrip)
                color = Color.White;
            using (SolidBrush brush = new SolidBrush(color))
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle bounds = e.AffectedBounds;
            using (Pen pen = new Pen(XPenTheme.Line))
            {
                if (e.ToolStrip is ToolStripDropDown)
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                else if (e.ToolStrip is StatusStrip)
                    e.Graphics.DrawLine(pen, 0, 0, bounds.Width, 0);
                else
                    e.Graphics.DrawLine(pen, 0, bounds.Height - 1, bounds.Width, bounds.Height - 1);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed)
                return;

            Rectangle bounds = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 3);
            FillRound(e.Graphics, XPenTheme.PenSoft, bounds, 6);
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Owner is ToolStripDropDown)
            {
                OnRenderMenuItemBackground(e);
                return;
            }

            ToolStripButton button = e.Item as ToolStripButton;
            bool pressed = e.Item.Pressed || (button != null && button.Checked) || (e.Item.Tag is bool && (bool)e.Item.Tag);
            if (!pressed && !e.Item.Selected)
                return;

            Rectangle bounds = new Rectangle(1, 2, e.Item.Width - 3, e.Item.Height - 5);
            FillRound(e.Graphics, pressed ? XPenTheme.PenSoft : Color.White, bounds, 8);
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            OnRenderButtonBackground(e);
        }

        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
        {
            OnRenderButtonBackground(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Rectangle bounds = e.Item.ContentRectangle;
            using (Pen pen = new Pen(XPenTheme.Line))
            {
                if (e.Vertical)
                    e.Graphics.DrawLine(pen, bounds.Left + bounds.Width / 2, bounds.Top + 6, bounds.Left + bounds.Width / 2, bounds.Bottom - 6);
                else
                    e.Graphics.DrawLine(pen, bounds.Left + 8, bounds.Top + bounds.Height / 2, bounds.Right - 8, bounds.Top + bounds.Height / 2);
            }
        }

        static bool IsPressedItem(ToolStripItem item)
        {
            ToolStripButton button = item as ToolStripButton;
            return item.Pressed || (button != null && button.Checked) || (item.Tag is bool && (bool)item.Tag);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool pressed = IsPressedItem(e.Item);
            if (!e.Item.Enabled)
                e.TextColor = XPenTheme.Muted;
            else if (e.Item.Selected || pressed)
                e.TextColor = XPenTheme.Pen;
            else if (!(e.Item.Owner is StatusStrip))
                e.TextColor = XPenTheme.Ink;

            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            XPenTheme.MenuIconKind kind;
            if (XPenTheme.TryGetMenuIcon(e.Item, out kind))
            {
                bool pressed = IsPressedItem(e.Item);
                Color color;
                if (!e.Item.Enabled)
                    color = XPenTheme.IconDisabled;
                else if (e.Item.Selected || pressed)
                    color = XPenTheme.Pen;
                else
                    color = XPenTheme.Icon;

                XPenTheme.DrawMenuIcon(e.Graphics, e.ImageRectangle, kind, color);
                return;
            }

            base.OnRenderItemImage(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle bounds = new Rectangle(e.ImageRectangle.X, e.ImageRectangle.Y, e.ImageRectangle.Width, e.ImageRectangle.Height);
            FillRound(e.Graphics, XPenTheme.PenSoft, bounds, 4);
            using (Pen pen = new Pen(XPenTheme.Pen, 2))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(pen, new[]
                {
                    new Point(bounds.Left + 3, bounds.Top + bounds.Height / 2),
                    new Point(bounds.Left + bounds.Width / 2 - 1, bounds.Bottom - 4),
                    new Point(bounds.Right - 3, bounds.Top + 4)
                });
            }
        }

        static void FillRound(Graphics graphics, Color color, Rectangle bounds, int radius)
        {
            SmoothingMode saved = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush brush = new SolidBrush(color))
            using (GraphicsPath path = Round(bounds, radius))
                graphics.FillPath(brush, path);
            graphics.SmoothingMode = saved;
        }

        static void DrawRound(Graphics graphics, Color color, Rectangle bounds, int radius)
        {
            SmoothingMode saved = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(color))
            using (GraphicsPath path = Round(bounds, radius))
                graphics.DrawPath(pen, path);
            graphics.SmoothingMode = saved;
        }

        static GraphicsPath Round(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = radius * 2;
            if (bounds.Width < diameter || bounds.Height < diameter)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    sealed class XPenColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return XPenTheme.PenSoft; } }
        public override Color MenuItemBorder { get { return XPenTheme.PenSoft; } }
        public override Color MenuBorder { get { return XPenTheme.Line; } }
        public override Color ToolStripDropDownBackground { get { return Color.White; } }
        public override Color ImageMarginGradientBegin { get { return Color.White; } }
        public override Color ImageMarginGradientMiddle { get { return Color.White; } }
        public override Color ImageMarginGradientEnd { get { return Color.White; } }
        public override Color SeparatorDark { get { return XPenTheme.Line; } }
        public override Color SeparatorLight { get { return XPenTheme.Line; } }
        public override Color MenuStripGradientBegin { get { return Color.White; } }
        public override Color MenuStripGradientEnd { get { return Color.White; } }
        public override Color ToolStripGradientBegin { get { return XPenTheme.Bar; } }
        public override Color ToolStripGradientMiddle { get { return XPenTheme.Bar; } }
        public override Color ToolStripGradientEnd { get { return XPenTheme.Bar; } }
        public override Color StatusStripGradientBegin { get { return XPenTheme.Bar; } }
        public override Color StatusStripGradientEnd { get { return XPenTheme.Bar; } }
        public override Color ButtonSelectedHighlight { get { return Color.White; } }
        public override Color ButtonSelectedBorder { get { return Color.White; } }
        public override Color ButtonPressedHighlight { get { return XPenTheme.PenSoft; } }
        public override Color ButtonCheckedHighlight { get { return Color.White; } }
        public override Color CheckBackground { get { return XPenTheme.PenSoft; } }
        public override Color CheckSelectedBackground { get { return XPenTheme.PenSoft; } }
        public override Color CheckPressedBackground { get { return XPenTheme.PenSoft; } }
    }
}
