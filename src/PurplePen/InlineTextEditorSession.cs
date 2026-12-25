using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using PurplePen.Graphics2D;
using PurplePen.MapModel;
using PurplePen.MapView;
using Matrix = PurplePen.Graphics2D.Matrix;

namespace PurplePen
{
    internal struct InlineCharStyle : IEquatable<InlineCharStyle>
    {
        public string FontName;
        public float FontSizePt;
        public bool Bold;
        public bool Italic;
        public SpecialColor Color;

        public bool Equals(InlineCharStyle other)
        {
            return string.Equals(FontName, other.FontName, StringComparison.Ordinal) &&
                   Math.Abs(FontSizePt - other.FontSizePt) < 0.0001F &&
                   Bold == other.Bold &&
                   Italic == other.Italic &&
                   object.Equals(Color, other.Color);
        }

        public override bool Equals(object obj) => obj is InlineCharStyle s && Equals(s);
        public override int GetHashCode() => (FontName?.GetHashCode() ?? 0) ^ FontSizePt.GetHashCode() ^ (Bold ? 1 : 0) ^ (Italic ? 2 : 0) ^ (Color?.GetHashCode() ?? 0);
    }

    internal sealed class InlineTextEditorSession : IDisposable
    {
        private enum DragActionKind { None, TextSelect, ResizeHandle, MoveBox }

        private sealed class EditSnapshot
        {
            public string Text;
            public InlineCharStyle[] Styles;
            public int CaretIndex;
            public int SelectionAnchor;
        }

        private sealed class ImeInputProxy : Control
        {
            private const int WM_GETDLGCODE = 0x0087;
            private const int WM_CHAR = 0x0102;
            private const int WM_IME_STARTCOMPOSITION = 0x010D;
            private const int WM_IME_ENDCOMPOSITION = 0x010E;
            private const int WM_IME_COMPOSITION = 0x010F;
            private const int DLGC_WANTARROWS = 0x0001;
            private const int DLGC_WANTALLKEYS = 0x0004;
            private const int DLGC_WANTCHARS = 0x0080;
            private const int GCS_COMPSTR = 0x0008;
            private const int CFS_POINT = 0x0002;

            [StructLayout(LayoutKind.Sequential)]
            private struct POINT { public int x, y; }

            [StructLayout(LayoutKind.Sequential)]
            private struct RECT { public int left, top, right, bottom; }

            [StructLayout(LayoutKind.Sequential)]
            private struct COMPOSITIONFORM
            {
                public int dwStyle;
                public POINT ptCurrentPos;
                public RECT rcArea;
            }

            [DllImport("imm32.dll")]
            private static extern IntPtr ImmGetContext(IntPtr hWnd);

            [DllImport("imm32.dll")]
            private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);

            [DllImport("imm32.dll")]
            private static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM lpCompForm);

            [DllImport("imm32.dll", CharSet = CharSet.Unicode)]
            private static extern int ImmGetCompositionString(IntPtr hIMC, int dwIndex, byte[] lpBuf, int dwBufLen);

            private readonly InlineTextEditorSession owner;

            public ImeInputProxy(InlineTextEditorSession owner)
            {
                this.owner = owner;
                SetStyle(ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint, true);
                TabStop = true;
                Size = new Size(1, 1);
                BackColor = Color.Transparent;
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
            }

            public void UpdateImePosition(Point clientPt)
            {
                Location = clientPt;
                if (!IsHandleCreated) return;
                IntPtr himc = ImmGetContext(Handle);
                if (himc != IntPtr.Zero) {
                    try {
                        var cf = new COMPOSITIONFORM {
                            dwStyle = CFS_POINT,
                            ptCurrentPos = new POINT { x = 0, y = 0 }
                        };
                        ImmSetCompositionWindow(himc, ref cf);
                    }
                    finally {
                        ImmReleaseContext(Handle, himc);
                    }
                }
            }

            protected override bool IsInputKey(Keys keyData)
            {
                Keys code = keyData & Keys.KeyCode;
                switch (code) {
                    case Keys.Left:
                    case Keys.Right:
                    case Keys.Up:
                    case Keys.Down:
                    case Keys.Home:
                    case Keys.End:
                    case Keys.Enter:
                    case Keys.Escape:
                    case Keys.Tab:
                    case Keys.Delete:
                    case Keys.Back:
                        return true;
                    default:
                        return base.IsInputKey(keyData);
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (owner.HandleKeyDown(e))
                    e.Handled = true;
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_GETDLGCODE) {
                    m.Result = (IntPtr)(DLGC_WANTALLKEYS | DLGC_WANTARROWS | DLGC_WANTCHARS);
                    return;
                }
                if (m.Msg == WM_CHAR) {
                    char ch = (char)m.WParam.ToInt32();
                    if (ch >= ' ') {
                        owner.InsertCharFromIme(ch);
                        return;
                    }
                }
                if (m.Msg == WM_IME_STARTCOMPOSITION) {
                    UpdateImePosition(Location);
                }
                else if (m.Msg == WM_IME_COMPOSITION) {
                    if ((m.LParam.ToInt32() & GCS_COMPSTR) != 0) {
                        IntPtr himc = ImmGetContext(Handle);
                        if (himc != IntPtr.Zero) {
                            try {
                                int bytes = ImmGetCompositionString(himc, GCS_COMPSTR, null, 0);
                                if (bytes > 0) {
                                    byte[] buf = new byte[bytes];
                                    ImmGetCompositionString(himc, GCS_COMPSTR, buf, bytes);
                                    owner.SetImeComposition(Encoding.Unicode.GetString(buf));
                                }
                                else {
                                    owner.SetImeComposition("");
                                }
                            }
                            finally {
                                ImmReleaseContext(Handle, himc);
                            }
                        }
                    }
                }
                else if (m.Msg == WM_IME_ENDCOMPOSITION) {
                    owner.SetImeComposition("");
                }

                base.WndProc(ref m);
            }
        }

        private readonly MapViewer mapViewer;
        private readonly ImeInputProxy inputProxy;
        private readonly Timer caretTimer;
        private readonly Stack<EditSnapshot> undoStack = new Stack<EditSnapshot>();
        private readonly Stack<EditSnapshot> redoStack = new Stack<EditSnapshot>();

        private string text;
        private List<InlineCharStyle> charStyles;
        private InlineCharStyle typingStyle;
        private int caretIndex;
        private int selectionAnchor;
        private float preferredCaretX = float.NaN;
        private string imeComposition = "";
        private bool caretVisible = true;

        private RectangleF boxRect;
        private TextSymDefHorizAlignment alignment;
        private float outlineWidth;
        private RichTextLayoutResult currentLayout;

        private DragActionKind dragAction = DragActionKind.None;
        private int dragHandleIndex = -1;
        private PointF dragLastWorldPt;
        private DateTime lastClickTime = DateTime.MinValue;
        private int clickStreak = 0;

        public Id<Special> EditingId { get; }
        public Special OriginalSnapshot { get; }
        public bool IsNewBox => EditingId.IsNone;
        public RectangleF BoxRectangle => boxRect;
        public TextSymDefHorizAlignment Alignment => alignment;
        public float OutlineWidth => outlineWidth;
        public string Text => text;
        public bool HasSelection => caretIndex != selectionAnchor;
        public int SelectionStart => Math.Min(caretIndex, selectionAnchor);
        public int SelectionLength => Math.Abs(caretIndex - selectionAnchor);

        public event Action StateChanged;
        public event Action CommitRequested;
        public event Action CancelRequested;

        public InlineTextEditorSession(MapViewer mapViewer, Id<Special> id, Special source, PointF? initialClickWorldPt)
        {
            this.mapViewer = mapViewer ?? throw new ArgumentNullException(nameof(mapViewer));
            this.EditingId = id;
            this.OriginalSnapshot = (Special)source.Clone();

            float defaultPt = ResolveSourcePt(source);
            string defaultFont = string.IsNullOrEmpty(source.fontName) ? "Arial" : source.fontName;
            SpecialColor defaultColor = source.color ?? SpecialColor.UpperPurple;
            typingStyle = new InlineCharStyle {
                FontName = defaultFont,
                FontSizePt = defaultPt,
                Bold = source.fontBold,
                Italic = source.fontItalic,
                Color = defaultColor
            };

            text = TextStyleRun.NormalizeLineEndings(source.text);
            charStyles = new List<InlineCharStyle>(text.Length);
            for (int i = 0; i < text.Length; ++i)
                charStyles.Add(typingStyle);

            if (source.textRuns != null) {
                foreach (TextStyleRun run in source.textRuns) {
                    if (run == null || run.length <= 0 || run.start >= text.Length) continue;
                    int s = Math.Max(0, run.start);
                    int e = Math.Min(text.Length, run.start + run.length);
                    var st = new InlineCharStyle {
                        FontName = string.IsNullOrEmpty(run.fontName) ? defaultFont : run.fontName,
                        FontSizePt = run.fontSizePt > 0 ? run.fontSizePt : defaultPt,
                        Bold = run.bold,
                        Italic = run.italic,
                        Color = run.color ?? defaultColor
                    };
                    for (int i = s; i < e; ++i)
                        charStyles[i] = st;
                }
            }

            PointF[] locs = source.locations;
            boxRect = Geometry.RectFromPoints(locs[0].X, locs[0].Y, locs[1].X, locs[1].Y);
            if (boxRect.Width < RichTextLayoutEngine.MinimumWrapWidthMm)
                boxRect = new RectangleF(boxRect.Left, boxRect.Bottom - 12F, 45F, 12F);

            alignment = source.textAlignment;
            outlineWidth = source.textOutlineWidth;

            inputProxy = new ImeInputProxy(this);
            mapViewer.Controls.Add(inputProxy);
            caretTimer = new Timer { Interval = 530 };
            caretTimer.Tick += (s, e) => { caretVisible = !caretVisible; mapViewer.RefreshOverlay(); };
            caretTimer.Start();

            RebuildLayout();

            if (initialClickWorldPt.HasValue && text.Length > 0) {
                PointF topLeft = new PointF(boxRect.Left, boxRect.Bottom);
                int hit = currentLayout.HitTestCharIndex(new PointF(initialClickWorldPt.Value.X - topLeft.X, initialClickWorldPt.Value.Y - topLeft.Y));
                caretIndex = selectionAnchor = hit;
            }
            else {
                caretIndex = selectionAnchor = text.Length;
            }
            SyncTypingStyleFromCaret();
            UpdateImeCaretLocation();
            FocusInput();
        }

        private static float ResolveSourcePt(Special source)
        {
            if (source.fontSizePt > 0)
                return source.fontSizePt;
            if (source.fontHeight > 0) {
                FontStyle fs = Util.GetFontStyle(source.fontBold, source.fontItalic);
                return RichTextLayoutEngine.EmMmToPt(BasicTextCourseObj.EmHeightToDigitHeightRatio(source.fontName, fs) * source.fontHeight);
            }
            return 14F;
        }

        public void FocusInput()
        {
            if (inputProxy != null && !inputProxy.IsDisposed && inputProxy.CanFocus)
                inputProxy.Focus();
        }

        public void Dispose()
        {
            caretTimer?.Stop();
            caretTimer?.Dispose();
            if (inputProxy != null && !inputProxy.IsDisposed) {
                if (inputProxy.Parent != null)
                    inputProxy.Parent.Controls.Remove(inputProxy);
                inputProxy.Dispose();
            }
        }

        public void UpdateImeCaretLocation()
        {
            if (currentLayout == null || inputProxy == null || inputProxy.IsDisposed)
                return;
            RectangleF relCaret = currentLayout.GetCaretRect(caretIndex, RichTextLayoutEngine.PtToEmMm(typingStyle.FontSizePt));
            PointF worldBottom = new PointF(boxRect.Left + relCaret.X, boxRect.Bottom + relCaret.Top);
            PointF px = mapViewer.WorldToPixel(worldBottom);
            inputProxy.UpdateImePosition(new Point((int)Math.Round(px.X), (int)Math.Round(px.Y)));
        }

        private void RebuildLayout()
        {
            TextStyleRun[] runs = BuildNormalizedRuns(out InlineCharStyle baseStyle);
            currentLayout = RichTextLayoutEngine.Layout(
                text, boxRect.Width, true, alignment,
                baseStyle.FontName, baseStyle.Bold, baseStyle.Italic,
                RichTextLayoutEngine.PtToEmMm(baseStyle.FontSizePt),
                baseStyle.Color, runs, outlineWidth);

            float h = Math.Max(0.5F, currentLayout.TotalHeight);
            float visualTop = boxRect.Bottom;
            boxRect = new RectangleF(boxRect.Left, visualTop - h, Math.Max(RichTextLayoutEngine.MinimumWrapWidthMm, boxRect.Width), h);
            UpdateImeCaretLocation();
        }

        private TextStyleRun[] BuildNormalizedRuns(out InlineCharStyle baseStyle)
        {
            if (charStyles.Count == 0) {
                baseStyle = typingStyle;
                return null;
            }
            baseStyle = charStyles[0];
            var runs = new List<TextStyleRun>();
            int runStart = 0;
            InlineCharStyle active = charStyles[0];
            for (int i = 1; i <= charStyles.Count; ++i) {
                if (i == charStyles.Count || !charStyles[i].Equals(active)) {
                    runs.Add(new TextStyleRun(runStart, i - runStart, active.FontName, active.Bold, active.Italic, active.FontSizePt, active.Color));
                    if (i < charStyles.Count) {
                        runStart = i;
                        active = charStyles[i];
                    }
                }
            }
            return TextStyleRun.NormalizeRuns(text, runs.ToArray(), baseStyle.FontName, baseStyle.Bold, baseStyle.Italic, baseStyle.FontSizePt, baseStyle.Color);
        }

        public Special BuildDraftSpecial()
        {
            Special draft = (Special)OriginalSnapshot.Clone();
            draft.kind = SpecialKind.Text;
            draft.text = text;
            draft.textWrap = true;
            draft.textAlignment = alignment;
            draft.textOutlineWidth = outlineWidth;
            draft.locations = new[] { new PointF(boxRect.Left, boxRect.Bottom), new PointF(boxRect.Right, boxRect.Top) };

            TextStyleRun[] runs = BuildNormalizedRuns(out InlineCharStyle baseStyle);
            draft.fontName = baseStyle.FontName;
            draft.fontSizePt = baseStyle.FontSizePt;
            draft.fontBold = baseStyle.Bold;
            draft.fontItalic = baseStyle.Italic;
            draft.color = baseStyle.Color ?? SpecialColor.UpperPurple;
            FontStyle fs = Util.GetFontStyle(draft.fontBold, draft.fontItalic);
            float ratio = BasicTextCourseObj.EmHeightToDigitHeightRatio(draft.fontName, fs);
            draft.fontHeight = ratio > 0 ? RichTextLayoutEngine.PtToEmMm(draft.fontSizePt) / ratio : RichTextLayoutEngine.PtToEmMm(draft.fontSizePt);
            draft.textRuns = runs;
            return draft;
        }

        public void GetFormatSummary(out string fontName, out float? fontSizePt, out bool bold, out bool italic, out SpecialColor color, out TextSymDefHorizAlignment align, out float outline)
        {
            align = alignment;
            outline = outlineWidth;
            if (!HasSelection || text.Length == 0) {
                fontName = typingStyle.FontName;
                fontSizePt = typingStyle.FontSizePt;
                bold = typingStyle.Bold;
                italic = typingStyle.Italic;
                color = typingStyle.Color;
                return;
            }

            int start = SelectionStart;
            int end = start + SelectionLength;
            InlineCharStyle first = charStyles[start];
            bool sameFont = true, sameSize = true, allBold = first.Bold, allItalic = first.Italic, sameColor = true;
            for (int i = start + 1; i < end; ++i) {
                InlineCharStyle cur = charStyles[i];
                if (!string.Equals(cur.FontName, first.FontName, StringComparison.Ordinal)) sameFont = false;
                if (Math.Abs(cur.FontSizePt - first.FontSizePt) > 0.01F) sameSize = false;
                if (!cur.Bold) allBold = false;
                if (!cur.Italic) allItalic = false;
                if (!object.Equals(cur.Color, first.Color)) sameColor = false;
            }
            fontName = sameFont ? first.FontName : "";
            fontSizePt = sameSize ? (float?)first.FontSizePt : null;
            bold = allBold;
            italic = allItalic;
            color = sameColor ? first.Color : null;
        }

        public void ApplyFormatChange(string fontName, float? fontSizePt, bool? bold, bool? italic, SpecialColor color, TextSymDefHorizAlignment? newAlign, float? newOutlineWidth)
        {
            PushUndo();
            if (newAlign.HasValue)
                alignment = newAlign.Value;
            if (newOutlineWidth.HasValue)
                outlineWidth = Math.Max(0F, newOutlineWidth.Value);

            if (fontName != null || fontSizePt.HasValue || bold.HasValue || italic.HasValue || color != null) {
                if (HasSelection) {
                    int s = SelectionStart;
                    int e = s + SelectionLength;
                    for (int i = s; i < e; ++i) {
                        InlineCharStyle st = charStyles[i];
                        if (fontName != null) st.FontName = fontName;
                        if (fontSizePt.HasValue) st.FontSizePt = fontSizePt.Value;
                        if (bold.HasValue) st.Bold = bold.Value;
                        if (italic.HasValue) st.Italic = italic.Value;
                        if (color != null) st.Color = color;
                        charStyles[i] = st;
                    }
                    if (s < charStyles.Count)
                        typingStyle = charStyles[s];
                }
                else {
                    if (fontName != null) typingStyle.FontName = fontName;
                    if (fontSizePt.HasValue) typingStyle.FontSizePt = fontSizePt.Value;
                    if (bold.HasValue) typingStyle.Bold = bold.Value;
                    if (italic.HasValue) typingStyle.Italic = italic.Value;
                    if (color != null) typingStyle.Color = color;
                }
            }

            RebuildLayout();
            NotifyChanged();
        }

        public void InsertMacro(string macro)
        {
            if (string.IsNullOrEmpty(macro)) return;
            InsertTextAtCaret(macro, pushUndo: true);
            FocusInput();
        }

        private void SyncTypingStyleFromCaret()
        {
            if (charStyles.Count == 0) return;
            int idx = HasSelection ? SelectionStart : Math.Max(0, caretIndex - 1);
            if (idx >= charStyles.Count) idx = charStyles.Count - 1;
            typingStyle = charStyles[idx];
        }

        private void PushUndo()
        {
            undoStack.Push(new EditSnapshot {
                Text = text,
                Styles = charStyles.ToArray(),
                CaretIndex = caretIndex,
                SelectionAnchor = selectionAnchor
            });
            redoStack.Clear();
        }

        private void RestoreSnapshot(EditSnapshot snap)
        {
            text = snap.Text;
            charStyles = new List<InlineCharStyle>(snap.Styles);
            caretIndex = Math.Min(snap.CaretIndex, text.Length);
            selectionAnchor = Math.Min(snap.SelectionAnchor, text.Length);
            SyncTypingStyleFromCaret();
            RebuildLayout();
            NotifyChanged();
        }

        private void InsertCharFromIme(char ch)
        {
            InsertTextAtCaret(ch.ToString(), pushUndo: true);
        }

        private void SetImeComposition(string comp)
        {
            imeComposition = comp ?? "";
            mapViewer.RefreshOverlay();
        }

        private void InsertTextAtCaret(string inserted, bool pushUndo)
        {
            string norm = TextStyleRun.NormalizeLineEndings(inserted);
            if (pushUndo) PushUndo();

            if (HasSelection) {
                int s = SelectionStart;
                int len = SelectionLength;
                text = text.Remove(s, len);
                charStyles.RemoveRange(s, len);
                caretIndex = selectionAnchor = s;
            }

            if (!string.IsNullOrEmpty(norm)) {
                text = text.Insert(caretIndex, norm);
                var insertedStyles = new InlineCharStyle[norm.Length];
                for (int i = 0; i < norm.Length; ++i)
                    insertedStyles[i] = typingStyle;
                charStyles.InsertRange(caretIndex, insertedStyles);
                caretIndex += norm.Length;
                selectionAnchor = caretIndex;
            }

            preferredCaretX = float.NaN;
            ResetCaretBlink();
            RebuildLayout();
            NotifyChanged();
        }

        private void DeleteRange(int start, int length)
        {
            if (length <= 0) return;
            PushUndo();
            text = text.Remove(start, length);
            charStyles.RemoveRange(start, length);
            caretIndex = selectionAnchor = start;
            preferredCaretX = float.NaN;
            SyncTypingStyleFromCaret();
            ResetCaretBlink();
            RebuildLayout();
            NotifyChanged();
        }

        private void ResetCaretBlink()
        {
            caretVisible = true;
            caretTimer.Stop();
            caretTimer.Start();
        }

        private void NotifyChanged()
        {
            mapViewer.RefreshOverlay();
            StateChanged?.Invoke();
        }

        public bool HandleKeyDown(KeyEventArgs e)
        {
            bool ctrl = e.Control;
            bool shift = e.Shift;

            if (e.KeyCode == Keys.Escape) {
                CancelRequested?.Invoke();
                return true;
            }
            if (ctrl && e.KeyCode == Keys.Enter) {
                CommitRequested?.Invoke();
                return true;
            }
            if (e.KeyCode == Keys.Enter) {
                InsertTextAtCaret("\n", pushUndo: true);
                return true;
            }
            if (ctrl && e.KeyCode == Keys.A) {
                selectionAnchor = 0;
                caretIndex = text.Length;
                SyncTypingStyleFromCaret();
                NotifyChanged();
                return true;
            }
            if (ctrl && e.KeyCode == Keys.C) {
                if (HasSelection) Clipboard.SetText(text.Substring(SelectionStart, SelectionLength));
                return true;
            }
            if (ctrl && e.KeyCode == Keys.X) {
                if (HasSelection) {
                    Clipboard.SetText(text.Substring(SelectionStart, SelectionLength));
                    DeleteRange(SelectionStart, SelectionLength);
                }
                return true;
            }
            if (ctrl && e.KeyCode == Keys.V) {
                if (Clipboard.ContainsText())
                    InsertTextAtCaret(Clipboard.GetText(), pushUndo: true);
                return true;
            }
            if (ctrl && e.KeyCode == Keys.Z) {
                if (undoStack.Count > 0) {
                    redoStack.Push(new EditSnapshot { Text = text, Styles = charStyles.ToArray(), CaretIndex = caretIndex, SelectionAnchor = selectionAnchor });
                    RestoreSnapshot(undoStack.Pop());
                }
                return true;
            }
            if (ctrl && e.KeyCode == Keys.Y) {
                if (redoStack.Count > 0) {
                    undoStack.Push(new EditSnapshot { Text = text, Styles = charStyles.ToArray(), CaretIndex = caretIndex, SelectionAnchor = selectionAnchor });
                    RestoreSnapshot(redoStack.Pop());
                }
                return true;
            }
            if (ctrl && e.KeyCode == Keys.B) {
                GetFormatSummary(out _, out _, out bool b, out _, out _, out _, out _);
                ApplyFormatChange(null, null, !b, null, null, null, null);
                return true;
            }
            if (ctrl && e.KeyCode == Keys.I) {
                GetFormatSummary(out _, out _, out _, out bool it, out _, out _, out _);
                ApplyFormatChange(null, null, null, !it, null, null, null);
                return true;
            }
            if (e.KeyCode == Keys.Back) {
                if (HasSelection)
                    DeleteRange(SelectionStart, SelectionLength);
                else if (caretIndex > 0) {
                    int prev = PrevGraphemeBoundary(caretIndex);
                    DeleteRange(prev, caretIndex - prev);
                }
                return true;
            }
            if (e.KeyCode == Keys.Delete) {
                if (HasSelection)
                    DeleteRange(SelectionStart, SelectionLength);
                else if (caretIndex < text.Length) {
                    int next = NextGraphemeBoundary(caretIndex);
                    DeleteRange(caretIndex, next - caretIndex);
                }
                return true;
            }
            if (e.KeyCode == Keys.Left) {
                int target = (!shift && HasSelection) ? SelectionStart : PrevGraphemeBoundary(caretIndex);
                MoveCaretTo(target, shift, clearPrefX: true);
                return true;
            }
            if (e.KeyCode == Keys.Right) {
                int target = (!shift && HasSelection) ? (SelectionStart + SelectionLength) : NextGraphemeBoundary(caretIndex);
                MoveCaretTo(target, shift, clearPrefX: true);
                return true;
            }
            if (e.KeyCode == Keys.Up) {
                int target = currentLayout.MoveCaretVertical(caretIndex, -1, ref preferredCaretX);
                MoveCaretTo(target, shift, clearPrefX: false);
                return true;
            }
            if (e.KeyCode == Keys.Down) {
                int target = currentLayout.MoveCaretVertical(caretIndex, 1, ref preferredCaretX);
                MoveCaretTo(target, shift, clearPrefX: false);
                return true;
            }
            if (e.KeyCode == Keys.Home) {
                int target = ctrl ? 0 : currentLayout.Lines[currentLayout.GetLineIndexForChar(caretIndex)].StartIndex;
                MoveCaretTo(target, shift, clearPrefX: true);
                return true;
            }
            if (e.KeyCode == Keys.End) {
                int target = ctrl ? text.Length : currentLayout.Lines[currentLayout.GetLineIndexForChar(caretIndex)].EndIndex;
                MoveCaretTo(target, shift, clearPrefX: true);
                return true;
            }

            return false;
        }

        private void MoveCaretTo(int target, bool extendSelection, bool clearPrefX)
        {
            caretIndex = Math.Max(0, Math.Min(text.Length, target));
            if (!extendSelection)
                selectionAnchor = caretIndex;
            if (clearPrefX)
                preferredCaretX = float.NaN;
            SyncTypingStyleFromCaret();
            ResetCaretBlink();
            UpdateImeCaretLocation();
            NotifyChanged();
        }

        private int PrevGraphemeBoundary(int index)
        {
            if (index <= 0) return 0;
            int[] starts = StringInfo.ParseCombiningCharacters(text);
            for (int i = starts.Length - 1; i >= 0; --i) {
                if (starts[i] < index)
                    return starts[i];
            }
            return 0;
        }

        private int NextGraphemeBoundary(int index)
        {
            if (index >= text.Length) return text.Length;
            int[] starts = StringInfo.ParseCombiningCharacters(text);
            for (int i = 0; i < starts.Length; ++i) {
                if (starts[i] > index)
                    return starts[i];
            }
            return text.Length;
        }

        private PointF[] GetHandlePoints()
        {
            float midY = (boxRect.Top + boxRect.Bottom) * 0.5F;
            return new[] {
                new PointF(boxRect.Left, boxRect.Bottom),   // 0: visual top-left
                new PointF(boxRect.Right, boxRect.Bottom),  // 1: visual top-right
                new PointF(boxRect.Left, boxRect.Top),      // 2: visual bottom-left
                new PointF(boxRect.Right, boxRect.Top),     // 3: visual bottom-right
                new PointF(boxRect.Left, midY),             // 4: middle-left
                new PointF(boxRect.Right, midY)             // 5: middle-right
            };
        }

        private int HitTestHandleIndex(PointF worldPt, float pixelSize)
        {
            PointF[] handles = GetHandlePoints();
            double tol = pixelSize * 5.0;
            for (int i = 0; i < handles.Length; ++i) {
                if (Geometry.Distance(worldPt, handles[i]) <= tol)
                    return i;
            }
            return -1;
        }

        private bool IsOnBorderEdge(PointF worldPt, float pixelSize)
        {
            float outer = pixelSize * 5.0F;
            float inner = pixelSize * 3.0F;
            RectangleF outerRect = RectangleF.Inflate(boxRect, outer, outer);
            if (!outerRect.Contains(worldPt)) return false;
            RectangleF innerRect = RectangleF.Inflate(boxRect, -inner, -inner);
            return innerRect.Width <= 0 || innerRect.Height <= 0 || !innerRect.Contains(worldPt);
        }

        public Cursor GetCursor(PointF worldPt, float pixelSize)
        {
            int handle = HitTestHandleIndex(worldPt, pixelSize);
            if (handle >= 0) {
                switch (handle) {
                    case 0:
                    case 3: return Cursors.SizeNWSE;
                    case 1:
                    case 2: return Cursors.SizeNESW;
                    default: return Cursors.SizeWE;
                }
            }
            if (IsOnBorderEdge(worldPt, pixelSize))
                return Cursors.SizeAll;
            if (boxRect.Contains(worldPt))
                return Cursors.IBeam;
            return Cursors.Default;
        }

        public bool HandleMouseDown(MouseEventArgs e, PointF worldPt, float pixelSize)
        {
            if (e.Button != MouseButtons.Left)
                return false;

            int handle = HitTestHandleIndex(worldPt, pixelSize);
            if (handle >= 0) {
                dragAction = DragActionKind.ResizeHandle;
                dragHandleIndex = handle;
                dragLastWorldPt = worldPt;
                FocusInput();
                return true;
            }

            if (IsOnBorderEdge(worldPt, pixelSize)) {
                dragAction = DragActionKind.MoveBox;
                dragLastWorldPt = worldPt;
                FocusInput();
                return true;
            }

            if (boxRect.Contains(worldPt)) {
                DateTime now = DateTime.UtcNow;
                if ((now - lastClickTime).TotalMilliseconds <= SystemInformation.DoubleClickTime)
                    clickStreak++;
                else
                    clickStreak = 1;
                lastClickTime = now;

                PointF topLeft = new PointF(boxRect.Left, boxRect.Bottom);
                int hit = currentLayout.HitTestCharIndex(new PointF(worldPt.X - topLeft.X, worldPt.Y - topLeft.Y));

                if (clickStreak >= 3) {
                    selectionAnchor = 0;
                    caretIndex = text.Length;
                }
                else if (clickStreak == 2) {
                    currentLayout.GetWordRange(hit, out int ws, out int wl);
                    selectionAnchor = ws;
                    caretIndex = ws + wl;
                }
                else {
                    dragAction = DragActionKind.TextSelect;
                    if ((Control.ModifierKeys & Keys.Shift) != 0)
                        caretIndex = hit;
                    else
                        caretIndex = selectionAnchor = hit;
                }

                preferredCaretX = float.NaN;
                SyncTypingStyleFromCaret();
                ResetCaretBlink();
                UpdateImeCaretLocation();
                FocusInput();
                NotifyChanged();
                return true;
            }

            // Click outside the active box -> caller commits and closes inline edit.
            return false;
        }

        public bool HandleMouseMove(PointF worldPt)
        {
            if (dragAction == DragActionKind.None)
                return false;

            if (dragAction == DragActionKind.ResizeHandle) {
                float left = boxRect.Left;
                float right = boxRect.Right;
                if (dragHandleIndex == 0 || dragHandleIndex == 2 || dragHandleIndex == 4)
                    left = Math.Min(worldPt.X, right - RichTextLayoutEngine.MinimumWrapWidthMm);
                else
                    right = Math.Max(worldPt.X, left + RichTextLayoutEngine.MinimumWrapWidthMm);

                boxRect = RectangleF.FromLTRB(left, boxRect.Top, right, boxRect.Bottom);
                RebuildLayout();
                NotifyChanged();
                return true;
            }

            if (dragAction == DragActionKind.MoveBox) {
                float dx = worldPt.X - dragLastWorldPt.X;
                float dy = worldPt.Y - dragLastWorldPt.Y;
                dragLastWorldPt = worldPt;
                boxRect.Offset(dx, dy);
                UpdateImeCaretLocation();
                NotifyChanged();
                return true;
            }

            if (dragAction == DragActionKind.TextSelect) {
                PointF topLeft = new PointF(boxRect.Left, boxRect.Bottom);
                int hit = currentLayout.HitTestCharIndex(new PointF(worldPt.X - topLeft.X, worldPt.Y - topLeft.Y));
                if (hit != caretIndex) {
                    caretIndex = hit;
                    preferredCaretX = float.NaN;
                    ResetCaretBlink();
                    UpdateImeCaretLocation();
                    NotifyChanged();
                }
                return true;
            }

            return false;
        }

        public bool HandleMouseUp(MouseEventArgs e)
        {
            if (dragAction == DragActionKind.None)
                return false;
            dragAction = DragActionKind.None;
            dragHandleIndex = -1;
            FocusInput();
            return true;
        }

        public void DrawOverlay(Graphics g, Matrix xformWorldToPixel, CmykColor upperPurple, CmykColor lowerPurple)
        {
            if (currentLayout == null) return;

            PointF topLeft = new PointF(boxRect.Left, boxRect.Bottom);

            // 1. Selection highlight rects (behind text).
            if (HasSelection) {
                List<RectangleF> selRects = currentLayout.GetSelectionRects(SelectionStart, SelectionLength);
                using (Brush selBrush = new SolidBrush(Color.FromArgb(75, XPenTheme.Pen.R, XPenTheme.Pen.G, XPenTheme.Pen.B))) {
                    foreach (RectangleF r in selRects) {
                        RectangleF worldR = new RectangleF(topLeft.X + r.X, topLeft.Y + r.Y, r.Width, r.Height);
                        RectangleF pxR = Geometry.BoundsOfTransformedRectangle(worldR, xformWorldToPixel);
                        g.FillRectangle(selBrush, pxR);
                    }
                }
            }

            // 2. Transparent WYSIWYG text rendering (outlines first, then fills).
            TextRenderingHint saveHint = g.TextRenderingHint;
            SmoothingMode saveSmooth = g.SmoothingMode;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            try {
                StringFormat format = new StringFormat(StringFormat.GenericTypographic);
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Near;
                format.FormatFlags |= StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces;

                if (currentLayout.Fragments != null && currentLayout.Fragments.Length > 0) {
                    if (outlineWidth > 0) {
                        float outlinePx = Math.Max(1.5F, TransformDistance(outlineWidth * 2.0F, xformWorldToPixel));
                        using (Pen whitePen = new Pen(Color.White, outlinePx) { LineJoin = LineJoin.Round }) {
                            foreach (RichTextFragment frag in currentLayout.Fragments) {
                                float emPx = TransformDistance(frag.EmHeight, xformWorldToPixel);
                                if (emPx <= 0.1F || string.IsNullOrEmpty(frag.Text)) continue;
                                PointF[] pts = { new PointF(topLeft.X + frag.Offset.X, topLeft.Y + frag.Offset.Y) };
                                xformWorldToPixel.TransformPoints(pts);
                                using (Font f = GdiplusFontLoader.CreateFont(frag.FontName, emPx, frag.Style))
                                using (GraphicsPath path = new GraphicsPath(FillMode.Winding)) {
                                    path.AddString(frag.Text, f.FontFamily, (int)f.Style, f.Size, pts[0], format);
                                    try { g.DrawPath(whitePen, path); } catch { }
                                }
                            }
                        }
                    }

                    foreach (RichTextFragment frag in currentLayout.Fragments) {
                        float emPx = TransformDistance(frag.EmHeight, xformWorldToPixel);
                        if (emPx <= 0.1F || string.IsNullOrEmpty(frag.Text)) continue;
                        PointF[] pts = { new PointF(topLeft.X + frag.Offset.X, topLeft.Y + frag.Offset.Y) };
                        xformWorldToPixel.TransformPoints(pts);
                        Color drawColor = ResolveColor(frag.Color, upperPurple, lowerPurple);
                        using (Font f = GdiplusFontLoader.CreateFont(frag.FontName, emPx, frag.Style))
                        using (Brush br = new SolidBrush(drawColor))
                        using (GraphicsPath path = new GraphicsPath(FillMode.Winding)) {
                            path.AddString(frag.Text, f.FontFamily, (int)f.Style, f.Size, pts[0], format);
                            try { g.FillPath(br, path); } catch { }
                        }
                    }
                }

                // 3. Live IME composition string preview right at caret.
                if (!string.IsNullOrEmpty(imeComposition)) {
                    RectangleF relCaret = currentLayout.GetCaretRect(caretIndex, RichTextLayoutEngine.PtToEmMm(typingStyle.FontSizePt));
                    float emMm = RichTextLayoutEngine.PtToEmMm(typingStyle.FontSizePt);
                    float emPx = Math.Max(8F, TransformDistance(emMm, xformWorldToPixel));
                    PointF[] pts = { new PointF(topLeft.X + relCaret.X, topLeft.Y + relCaret.Top) };
                    xformWorldToPixel.TransformPoints(pts);
                    string safeFont = RichTextLayoutEngine.FontNameSafe(typingStyle.FontName);
                    FontStyle fs = Util.GetFontStyle(typingStyle.Bold, typingStyle.Italic);
                    using (Font f = GdiplusFontLoader.CreateFont(safeFont, emPx, fs)) {
                        SizeF sz = g.MeasureString(imeComposition, f, pts[0], format);
                        using (Brush bg = new SolidBrush(Color.FromArgb(225, Color.White)))
                            g.FillRectangle(bg, pts[0].X, pts[0].Y, sz.Width + 2, sz.Height);
                        using (Brush fg = new SolidBrush(ResolveColor(typingStyle.Color, upperPurple, lowerPurple)))
                            g.DrawString(imeComposition, f, fg, pts[0], format);
                        using (Pen ul = new Pen(XPenTheme.Pen, 1.5F) { DashStyle = DashStyle.Dot })
                            g.DrawLine(ul, pts[0].X, pts[0].Y + sz.Height, pts[0].X + sz.Width, pts[0].Y + sz.Height);
                    }
                }
            }
            finally {
                g.TextRenderingHint = saveHint;
                g.SmoothingMode = saveSmooth;
            }

            // 4. PowerPoint-style dashed bounding box + 6 drag handles.
            PointF[] boxCorners = { new PointF(boxRect.Left, boxRect.Bottom), new PointF(boxRect.Right, boxRect.Top) };
            xformWorldToPixel.TransformPoints(boxCorners);
            using (Pen borderPen = new Pen(XPenTheme.Pen, 1.5F) { DashStyle = DashStyle.Dash }) {
                g.DrawRectangle(borderPen, boxCorners[0].X, boxCorners[0].Y,
                    Math.Max(1F, boxCorners[1].X - boxCorners[0].X),
                    Math.Max(1F, boxCorners[1].Y - boxCorners[0].Y));
            }

            PointF[] handles = GetHandlePoints();
            xformWorldToPixel.TransformPoints(handles);
            using (Brush fill = new SolidBrush(Color.White))
            using (Pen stroke = new Pen(XPenTheme.Pen, 1.5F)) {
                foreach (PointF hp in handles) {
                    RectangleF hr = new RectangleF(hp.X - 3.5F, hp.Y - 3.5F, 7F, 7F);
                    g.FillRectangle(fill, hr);
                    g.DrawRectangle(stroke, hr.X, hr.Y, hr.Width, hr.Height);
                }
            }

            // 5. Caret.
            if (caretVisible && !HasSelection) {
                RectangleF relCaret = currentLayout.GetCaretRect(caretIndex, RichTextLayoutEngine.PtToEmMm(typingStyle.FontSizePt));
                PointF[] cPts = {
                    new PointF(topLeft.X + relCaret.X, topLeft.Y + relCaret.Bottom),
                    new PointF(topLeft.X + relCaret.X, topLeft.Y + relCaret.Top)
                };
                xformWorldToPixel.TransformPoints(cPts);
                using (Pen caretPen = new Pen(XPenTheme.Ink, 1.5F))
                    g.DrawLine(caretPen, cPts[0], cPts[1]);
            }
        }

        private static Color ResolveColor(SpecialColor sc, CmykColor upperPurple, CmykColor lowerPurple)
        {
            if (sc == null)
                return SwopColorConverter.CmykToRgbColor(upperPurple ?? CmykColor.FromCmyk(0, 1, 0, 0));
            switch (sc.Kind) {
                case SpecialColor.ColorKind.Black:
                    return Color.Black;
                case SpecialColor.ColorKind.LowerPurple:
                    return SwopColorConverter.CmykToRgbColor(lowerPurple ?? upperPurple ?? CmykColor.FromCmyk(0, 1, 0, 0));
                case SpecialColor.ColorKind.Custom:
                    return SwopColorConverter.CmykToRgbColor(sc.CustomColor);
                case SpecialColor.ColorKind.UpperPurple:
                default:
                    return SwopColorConverter.CmykToRgbColor(upperPurple ?? CmykColor.FromCmyk(0, 1, 0, 0));
            }
        }

        private static float TransformDistance(float distance, Matrix xform)
        {
            PointF[] v = { new PointF(distance, 0) };
            xform.TransformVectors(v);
            return (float)Math.Sqrt(v[0].X * v[0].X + v[0].Y * v[0].Y);
        }
    }
}
