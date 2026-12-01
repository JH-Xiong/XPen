using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen
{
    public sealed class RichTextFragment
    {
        public string Text;
        public string FontName;
        public FontStyle Style;
        public float FontSizePt;
        public float EmHeight;
        public SpecialColor Color;
        public PointF Offset;          // Relative to topLeft (map Y-up: Offset.Y <= 0)
        public float BaselineOffsetY;  // Relative to topLeft (map Y-up: <= 0)
        public float Width;
        public float Ascent;
        public float Descent;
        public int StartCharIndex;
        public int CharLength;
    }

    public struct RichTextGraphemeSlot
    {
        public int CharIndex;
        public int CharLength;
        public float X;
        public float Width;
        public float FontEmHeight;
    }

    public sealed class RichTextLine
    {
        public int StartIndex;
        public int EndIndex;           // Exclusive of trailing \n
        public bool EndedWithNewline;
        public float TopOffsetY;       // <= 0
        public float BottomOffsetY;    // <= 0
        public float BaselineOffsetY;  // <= 0
        public float LineHeight;
        public float LineX;
        public float LineWidth;
        public float DefaultEmHeight;
        public RichTextGraphemeSlot[] Slots;
    }

    public sealed class RichTextLayoutResult
    {
        public string NormalizedText;
        public float BoxWidth;
        public float TotalHeight;
        public float MaxLineWidth;
        public RectangleF ContentBounds; // Relative to topLeft (map Y-up)
        public RichTextFragment[] Fragments;
        public RichTextLine[] Lines;

        public int HitTestCharIndex(PointF relMapPt)
        {
            if (Lines == null || Lines.Length == 0)
                return 0;

            // Find line matching relMapPt.Y (note: Y goes down as values become more negative).
            RichTextLine target = Lines[Lines.Length - 1];
            if (relMapPt.Y >= Lines[0].TopOffsetY) {
                target = Lines[0];
            }
            else {
                for (int i = 0; i < Lines.Length; ++i) {
                    if (relMapPt.Y >= Lines[i].BottomOffsetY || i == Lines.Length - 1) {
                        target = Lines[i];
                        break;
                    }
                }
            }

            if (target.Slots == null || target.Slots.Length == 0)
                return target.StartIndex;

            for (int i = 0; i < target.Slots.Length; ++i) {
                var slot = target.Slots[i];
                float mid = slot.X + slot.Width * 0.5F;
                if (relMapPt.X <= mid)
                    return slot.CharIndex;
            }
            var last = target.Slots[target.Slots.Length - 1];
            return last.CharIndex + last.CharLength;
        }

        public int GetLineIndexForChar(int charIndex)
        {
            if (Lines == null || Lines.Length == 0)
                return 0;
            for (int i = 0; i < Lines.Length; ++i) {
                RichTextLine line = Lines[i];
                if (charIndex < line.EndIndex)
                    return i;
                if (charIndex == line.EndIndex && (line.EndedWithNewline || i == Lines.Length - 1))
                    return i;
                if (i + 1 < Lines.Length && charIndex < Lines[i + 1].StartIndex)
                    return i;
            }
            return Lines.Length - 1;
        }

        public RectangleF GetCaretRect(int charIndex, float fallbackEmHeight)
        {
            if (Lines == null || Lines.Length == 0) {
                float h = Math.Max(0.5F, fallbackEmHeight);
                return new RectangleF(0, -h, 0, h);
            }

            int lineIdx = GetLineIndexForChar(charIndex);
            RichTextLine line = Lines[lineIdx];
            float x = line.LineX;
            float em = line.DefaultEmHeight > 0 ? line.DefaultEmHeight : fallbackEmHeight;

            if (line.Slots != null && line.Slots.Length > 0) {
                if (charIndex <= line.Slots[0].CharIndex) {
                    x = line.Slots[0].X;
                    em = line.Slots[0].FontEmHeight;
                }
                else {
                    bool found = false;
                    for (int i = 0; i < line.Slots.Length; ++i) {
                        var s = line.Slots[i];
                        if (charIndex == s.CharIndex) {
                            x = s.X;
                            em = s.FontEmHeight;
                            found = true;
                            break;
                        }
                        if (charIndex > s.CharIndex && charIndex <= s.CharIndex + s.CharLength) {
                            x = s.X + s.Width;
                            em = s.FontEmHeight;
                            found = true;
                            break;
                        }
                    }
                    if (!found) {
                        var last = line.Slots[line.Slots.Length - 1];
                        x = last.X + last.Width;
                        em = last.FontEmHeight;
                    }
                }
            }

            float caretH = Math.Max(0.5F, Math.Min(line.LineHeight, em * 1.15F));
            float topY = line.BaselineOffsetY + caretH * 0.82F;
            if (topY > line.TopOffsetY) topY = line.TopOffsetY;
            float bottomY = topY - caretH;
            return new RectangleF(x, bottomY, 0, caretH);
        }

        public List<RectangleF> GetSelectionRects(int selStart, int selLength)
        {
            var rects = new List<RectangleF>();
            if (selLength <= 0 || Lines == null || Lines.Length == 0)
                return rects;

            int selEnd = selStart + selLength;
            for (int i = 0; i < Lines.Length; ++i) {
                RichTextLine line = Lines[i];
                int lineFullEnd = line.EndIndex + (line.EndedWithNewline ? 1 : 0);
                if (selEnd <= line.StartIndex || selStart >= lineFullEnd)
                    continue;

                float x1 = line.LineX;
                float x2 = line.LineX + line.LineWidth;
                if (line.Slots != null && line.Slots.Length > 0) {
                    x1 = line.Slots[0].X;
                    x2 = line.Slots[line.Slots.Length - 1].X + line.Slots[line.Slots.Length - 1].Width;

                    for (int s = 0; s < line.Slots.Length; ++s) {
                        var slot = line.Slots[s];
                        if (selStart >= slot.CharIndex && selStart < slot.CharIndex + slot.CharLength) {
                            x1 = slot.X;
                            break;
                        }
                    }
                    for (int s = line.Slots.Length - 1; s >= 0; --s) {
                        var slot = line.Slots[s];
                        if (selEnd > slot.CharIndex && selEnd <= slot.CharIndex + slot.CharLength) {
                            x2 = slot.X + slot.Width;
                            break;
                        }
                    }
                }

                if (selEnd > line.EndIndex && line.EndedWithNewline) {
                    x2 += Math.Max(0.8F, line.LineHeight * 0.35F);
                }

                if (x2 > x1) {
                    rects.Add(new RectangleF(x1, line.BottomOffsetY, x2 - x1, line.LineHeight));
                }
            }
            return rects;
        }

        public int MoveCaretVertical(int charIndex, int lineDelta, ref float preferredX)
        {
            if (Lines == null || Lines.Length == 0)
                return 0;
            int lineIdx = GetLineIndexForChar(charIndex);
            if (float.IsNaN(preferredX)) {
                preferredX = GetCaretRect(charIndex, 3F).X;
            }
            int nextIdx = Math.Max(0, Math.Min(Lines.Length - 1, lineIdx + lineDelta));
            if (nextIdx == lineIdx)
                return lineDelta < 0 ? 0 : (NormalizedText?.Length ?? 0);

            RichTextLine target = Lines[nextIdx];
            return HitTestCharIndex(new PointF(preferredX, (target.TopOffsetY + target.BottomOffsetY) * 0.5F));
        }

        public void GetWordRange(int charIndex, out int wordStart, out int wordLength)
        {
            string text = NormalizedText ?? string.Empty;
            if (text.Length == 0) {
                wordStart = 0;
                wordLength = 0;
                return;
            }
            int idx = Math.Max(0, Math.Min(text.Length - 1, charIndex));
            if (text[idx] == '\n' && idx > 0)
                idx--;

            char c = text[idx];
            if (char.IsWhiteSpace(c)) {
                int s = idx, e = idx + 1;
                while (s > 0 && char.IsWhiteSpace(text[s - 1]) && text[s - 1] != '\n') s--;
                while (e < text.Length && char.IsWhiteSpace(text[e]) && text[e] != '\n') e++;
                wordStart = s;
                wordLength = e - s;
                return;
            }
            if (RichTextLayoutEngine.IsCjkChar(c)) {
                int s = idx, e = idx + 1;
                while (s > 0 && RichTextLayoutEngine.IsCjkChar(text[s - 1])) s--;
                while (e < text.Length && RichTextLayoutEngine.IsCjkChar(text[e])) e++;
                wordStart = s;
                wordLength = e - s;
                return;
            }
            {
                int s = idx, e = idx + 1;
                while (s > 0 && IsLatinWordChar(text[s - 1])) s--;
                while (e < text.Length && IsLatinWordChar(text[e])) e++;
                wordStart = s;
                wordLength = e - s;
            }
        }

        private static bool IsLatinWordChar(char c)
        {
            return (char.IsLetterOrDigit(c) || c == '_') && !RichTextLayoutEngine.IsCjkChar(c);
        }
    }

    public static class RichTextLayoutEngine
    {
        public const float MmPerPoint = 25.4F / 72.0F;
        public const float MinimumWrapWidthMm = 2.0F;

        public static float PtToEmMm(float pt) => pt * MmPerPoint;
        public static float EmMmToPt(float emMm) => emMm / MmPerPoint;

        public static string FontNameSafe(string fontName)
        {
            if (!string.IsNullOrEmpty(fontName) && MapUtil.TextMetricsProvider.TextFaceIsInstalled(fontName))
                return fontName;
            return "Arial";
        }

        public static bool IsCjkChar(char c)
        {
            return (c >= 0x2E80 && c <= 0x9FFF) ||
                   (c >= 0xF900 && c <= 0xFAFF) ||
                   (c >= 0xFE30 && c <= 0xFE4F) ||
                   (c >= 0xFF00 && c <= 0xFFEF);
        }

        private static bool IsNoLineStartPunctuation(char c)
        {
            switch (c) {
                case ',': case '.': case '!': case '?': case ';': case ':':
                case ')': case ']': case '}': case '>':
                case '，': case '。': case '！': case '？': case '；': case '：':
                case '、': case '》': case '）': case '】': case '」': case '』':
                case '”': case '’': case '〉': case '〕': case '…': case '—':
                    return true;
                default:
                    return false;
            }
        }

        private sealed class FaceEntry : IDisposable
        {
            public readonly string FontName;
            public readonly FontStyle Style;
            public readonly float FontSizePt;
            public readonly float EmHeight;
            public readonly SpecialColor Color;
            public readonly ITextFaceMetrics Metrics;
            private readonly Dictionary<string, float> widthCache = new Dictionary<string, float>(StringComparer.Ordinal);

            public FaceEntry(string fontName, FontStyle style, float fontSizePt, float emHeight, SpecialColor color, ITextFaceMetrics metrics)
            {
                FontName = fontName;
                Style = style;
                FontSizePt = fontSizePt;
                EmHeight = emHeight;
                Color = color;
                Metrics = metrics;
            }

            public float GetGraphemeWidth(string grapheme)
            {
                if (widthCache.TryGetValue(grapheme, out float w))
                    return w;
                string measured = grapheme == "\t" ? "    " : grapheme;
                w = Metrics.GetTextWidth(measured);
                widthCache[grapheme] = w;
                return w;
            }

            public void Dispose()
            {
                Metrics?.Dispose();
            }
        }

        public static RichTextLayoutResult Layout(
            string rawText,
            float boxWidth,
            bool wrapText,
            TextSymDefHorizAlignment alignment,
            string defaultFontName,
            bool defaultBold,
            bool defaultItalic,
            float defaultEmHeight,
            SpecialColor defaultColor,
            TextStyleRun[] runs,
            float outlineWidth = 0F)
        {
            string content = TextStyleRun.NormalizeLineEndings(rawText);
            float effectiveBoxWidth = wrapText ? Math.Max(MinimumWrapWidthMm, boxWidth) : Math.Max(0F, boxWidth);
            int[] starts = StringInfo.ParseCombiningCharacters(content);

            var faces = new List<FaceEntry>();
            int AddFace(string fontName, FontStyle style, float fontSizePt, float emHeight, SpecialColor color)
            {
                string safeName = FontNameSafe(fontName);
                float safeEm = Math.Max(0.05F, emHeight);
                SpecialColor resolvedColor = color ?? defaultColor ?? SpecialColor.UpperPurple;
                for (int i = 0; i < faces.Count; ++i) {
                    var f = faces[i];
                    if (string.Equals(f.FontName, safeName, StringComparison.Ordinal) &&
                        f.Style == style &&
                        Math.Abs(f.EmHeight - safeEm) < 0.0001F &&
                        object.Equals(f.Color, resolvedColor)) {
                        return i;
                    }
                }
                ITextFaceMetrics metrics = MapUtil.TextMetricsProvider.GetTextFaceMetrics(safeName, safeEm, Util.GetTextEffects(style));
                faces.Add(new FaceEntry(safeName, style, fontSizePt, safeEm, resolvedColor, metrics));
                return faces.Count - 1;
            }

            try {
                FontStyle defaultStyle = Util.GetFontStyle(defaultBold, defaultItalic);
                float defaultPt = EmMmToPt(defaultEmHeight);
                AddFace(defaultFontName, defaultStyle, defaultPt, defaultEmHeight, defaultColor);

                int[] charFace = new int[starts.Length];
                if (runs != null && starts.Length > 0) {
                    foreach (TextStyleRun run in runs) {
                        if (run == null || run.length <= 0 || run.start >= content.Length)
                            continue;
                        int first = Array.BinarySearch(starts, Math.Max(0, run.start));
                        if (first < 0) first = ~first;
                        int limit = Math.Min(content.Length, Math.Max(0, run.start) + run.length);
                        FontStyle runStyle = Util.GetFontStyle(run.bold, run.italic);
                        float runPt = run.fontSizePt > 0 ? run.fontSizePt : defaultPt;
                        float runEm = PtToEmMm(runPt);
                        string runFont = string.IsNullOrEmpty(run.fontName) ? defaultFontName : run.fontName;
                        int faceIdx = AddFace(runFont, runStyle, runPt, runEm, run.color ?? defaultColor);
                        for (int i = first; i < starts.Length && starts[i] < limit; ++i)
                            charFace[i] = faceIdx;
                    }
                }

                // Precompute grapheme strings and cached single-grapheme widths for O(N) wrapping.
                string[] graphemes = new string[starts.Length];
                float[] gWidths = new float[starts.Length];
                for (int i = 0; i < starts.Length; ++i) {
                    int end = (i + 1 < starts.Length) ? starts[i + 1] : content.Length;
                    string g = content.Substring(starts[i], end - starts[i]);
                    graphemes[i] = g;
                    gWidths[i] = (g == "\n") ? 0F : faces[charFace[i]].GetGraphemeWidth(g);
                }

                var fragments = new List<RichTextFragment>();
                var lines = new List<RichTextLine>();
                float y = 0F;
                float minX = 0F;
                float maxX = wrapText ? effectiveBoxWidth : 0F;
                float maxLineWidth = 0F;

                void EmitLine(int gFirst, int gLast, bool endedWithNewline)
                {
                    // Resolve line vertical metrics from all faces on this line (or default face if empty).
                    FaceEntry baseFace = faces[gFirst < charFace.Length ? charFace[gFirst] : 0];
                    float lineAscent = baseFace.Metrics.Ascent;
                    float lineDescent = baseFace.Metrics.Descent;
                    float lineSpacing = baseFace.Metrics.RecommendedLineSpacing;
                    for (int i = gFirst + 1; i < gLast; ++i) {
                        var m = faces[charFace[i]].Metrics;
                        lineAscent = Math.Max(lineAscent, m.Ascent);
                        lineDescent = Math.Max(lineDescent, m.Descent);
                        lineSpacing = Math.Max(lineSpacing, m.RecommendedLineSpacing);
                    }
                    float lineHeight = Math.Max(lineAscent + lineDescent, lineSpacing);

                    // Measure fragments accurately with kerning.
                    var lineFrags = new List<RichTextFragment>();
                    float totalWidth = 0F;
                    int cur = gFirst;
                    while (cur < gLast) {
                        int faceIdx = charFace[cur];
                        int end = cur + 1;
                        while (end < gLast && charFace[end] == faceIdx)
                            ++end;
                        int startChar = starts[cur];
                        int endChar = (end < starts.Length) ? starts[end] : content.Length;
                        string rawFrag = content.Substring(startChar, endChar - startChar);
                        string measFrag = rawFrag.Replace("\t", "    ");
                        var fe = faces[faceIdx];
                        float fragWidth = fe.Metrics.GetTextWidth(measFrag);

                        lineFrags.Add(new RichTextFragment {
                            Text = measFrag,
                            FontName = fe.FontName,
                            Style = fe.Style,
                            FontSizePt = fe.FontSizePt,
                            EmHeight = fe.EmHeight,
                            Color = fe.Color,
                            Width = fragWidth,
                            Ascent = fe.Metrics.Ascent,
                            Descent = fe.Metrics.Descent,
                            StartCharIndex = startChar,
                            CharLength = endChar - startChar,
                            // Temporary local X stored before alignment shift:
                            Offset = new PointF(totalWidth, -(y + lineAscent - fe.Metrics.Ascent)),
                            BaselineOffsetY = -(y + lineAscent)
                        });
                        totalWidth += fragWidth;
                        cur = end;
                    }

                    float alignWidth = wrapText ? effectiveBoxWidth : Math.Max(effectiveBoxWidth, totalWidth);
                    float lineStartX = 0F;
                    if (alignment == TextSymDefHorizAlignment.Center)
                        lineStartX = (alignWidth - totalWidth) * 0.5F;
                    else if (alignment == TextSymDefHorizAlignment.Right)
                        lineStartX = alignWidth - totalWidth;

                    minX = Math.Min(minX, lineStartX);
                    maxX = Math.Max(maxX, lineStartX + totalWidth);
                    maxLineWidth = Math.Max(maxLineWidth, totalWidth);

                    // Build per-grapheme slots for caret & selection hit-testing.
                    var slots = new RichTextGraphemeSlot[gLast - gFirst];
                    int fragPtr = 0;
                    int slotIdx = 0;
                    cur = gFirst;
                    while (cur < gLast && fragPtr < lineFrags.Count) {
                        var frag = lineFrags[fragPtr];
                        int fragCharEnd = frag.StartCharIndex + frag.CharLength;
                        float cachedSum = 0F;
                        int countInFrag = 0;
                        int scan = cur;
                        while (scan < gLast && starts[scan] < fragCharEnd) {
                            cachedSum += gWidths[scan];
                            ++countInFrag;
                            ++scan;
                        }
                        float scale = cachedSum > 0.0001F ? (frag.Width / cachedSum) : 1F;
                        float gx = lineStartX + frag.Offset.X;
                        for (int k = cur; k < scan; ++k) {
                            float gw = gWidths[k] * scale;
                            int nextChar = (k + 1 < starts.Length) ? starts[k + 1] : content.Length;
                            slots[slotIdx++] = new RichTextGraphemeSlot {
                                CharIndex = starts[k],
                                CharLength = nextChar - starts[k],
                                X = gx,
                                Width = gw,
                                FontEmHeight = frag.EmHeight
                            };
                            gx += gw;
                        }
                        cur = scan;
                        ++fragPtr;
                    }

                    foreach (var frag in lineFrags) {
                        frag.Offset = new PointF(lineStartX + frag.Offset.X, frag.Offset.Y);
                        if (!string.IsNullOrWhiteSpace(frag.Text))
                            fragments.Add(frag);
                    }

                    int lineStartChar = gFirst < starts.Length ? starts[gFirst] : content.Length;
                    int lineEndChar = gLast < starts.Length ? starts[gLast] : content.Length;
                    lines.Add(new RichTextLine {
                        StartIndex = lineStartChar,
                        EndIndex = lineEndChar,
                        EndedWithNewline = endedWithNewline,
                        TopOffsetY = -y,
                        BottomOffsetY = -(y + lineHeight),
                        BaselineOffsetY = -(y + lineAscent),
                        LineHeight = lineHeight,
                        LineX = lineStartX,
                        LineWidth = totalWidth,
                        DefaultEmHeight = baseFace.EmHeight,
                        Slots = slots
                    });

                    y += lineHeight;
                }

                // Paragraph & word-wrapping loop.
                int pStart = 0;
                while (true) {
                    int pEnd = pStart;
                    while (pEnd < starts.Length && graphemes[pEnd] != "\n")
                        ++pEnd;
                    bool hasNewline = pEnd < starts.Length && graphemes[pEnd] == "\n";

                    if (pStart == pEnd) {
                        // Empty line.
                        EmitLine(pStart, pEnd, hasNewline);
                    }
                    else if (!wrapText) {
                        EmitLine(pStart, pEnd, hasNewline);
                    }
                    else {
                        int lineFirst = pStart;
                        while (lineFirst < pEnd) {
                            float lineW = 0F;
                            int pos = lineFirst;
                            int lastValidBreak = -1;

                            while (pos < pEnd) {
                                int unitEnd = NextWrapUnit(graphemes, pos, pEnd);
                                float unitW = 0F;
                                for (int k = pos; k < unitEnd; ++k)
                                    unitW += gWidths[k];

                                bool isTrailingSpace = (unitEnd - pos == 1 && char.IsWhiteSpace(graphemes[pos][0]));
                                if (pos == lineFirst || isTrailingSpace || lineW + unitW <= effectiveBoxWidth) {
                                    lineW += unitW;
                                    pos = unitEnd;
                                    if (pos < pEnd && CanBreakAfter(graphemes, pos - 1, pos)) {
                                        lastValidBreak = pos;
                                    }
                                    if (!isTrailingSpace && lineW > effectiveBoxWidth && pos == unitEnd && lineFirst + 1 < pos) {
                                        // First unit itself was wider than boxWidth: break by grapheme.
                                        float gw = 0F;
                                        int gPos = lineFirst;
                                        while (gPos < pEnd && (gPos == lineFirst || gw + gWidths[gPos] <= effectiveBoxWidth)) {
                                            gw += gWidths[gPos];
                                            ++gPos;
                                        }
                                        pos = gPos;
                                        lastValidBreak = pos;
                                        break;
                                    }
                                }
                                else {
                                    break;
                                }
                            }

                            if (pos < pEnd) {
                                int breakPos = (lastValidBreak > lineFirst) ? lastValidBreak : pos;
                                // Kinsoku: avoid leaving no-line-start punctuation at start of next line.
                                if (breakPos < pEnd && IsNoLineStartPunctuation(graphemes[breakPos][0]) &&
                                    breakPos - 1 > lineFirst && !char.IsWhiteSpace(graphemes[breakPos - 1][0])) {
                                    breakPos--;
                                }

                                // Trim trailing spaces from wrapped line display, advancing next line past spaces.
                                int drawEnd = breakPos;
                                while (drawEnd > lineFirst && char.IsWhiteSpace(graphemes[drawEnd - 1][0]))
                                    --drawEnd;

                                int nextLineStart = breakPos;
                                while (nextLineStart < pEnd && char.IsWhiteSpace(graphemes[nextLineStart][0]))
                                    ++nextLineStart;

                                // If the entire segment was spaces, keep drawEnd == breakPos.
                                if (drawEnd == lineFirst)
                                    drawEnd = breakPos;

                                EmitLine(lineFirst, drawEnd, false);
                                lineFirst = nextLineStart;
                            }
                            else {
                                EmitLine(lineFirst, pEnd, hasNewline);
                                lineFirst = pEnd;
                            }
                        }
                    }

                    if (!hasNewline)
                        break;
                    pStart = pEnd + 1;
                }

                RectangleF bounds = RectangleF.FromLTRB(minX, -y, maxX, 0F);
                if (outlineWidth > 0)
                    bounds.Inflate(outlineWidth, outlineWidth);

                return new RichTextLayoutResult {
                    NormalizedText = content,
                    BoxWidth = wrapText ? effectiveBoxWidth : Math.Max(effectiveBoxWidth, maxLineWidth),
                    TotalHeight = y,
                    MaxLineWidth = maxLineWidth,
                    ContentBounds = bounds,
                    Fragments = fragments.ToArray(),
                    Lines = lines.ToArray()
                };
            }
            finally {
                foreach (var face in faces)
                    face.Dispose();
            }
        }

        private static int NextWrapUnit(string[] graphemes, int start, int limit)
        {
            char first = graphemes[start][0];
            if (char.IsWhiteSpace(first))
                return start + 1;
            if (IsCjkChar(first))
                return start + 1;

            int i = start + 1;
            while (i < limit) {
                char c = graphemes[i][0];
                if (char.IsWhiteSpace(c) || IsCjkChar(c))
                    break;
                if (c == '-') {
                    ++i;
                    break;
                }
                ++i;
            }
            return i;
        }

        private static bool CanBreakAfter(string[] graphemes, int leftIdx, int rightIdx)
        {
            char left = graphemes[leftIdx][0];
            char right = graphemes[rightIdx][0];
            if (IsNoLineStartPunctuation(right))
                return false;
            return char.IsWhiteSpace(left) || left == '-' || IsCjkChar(left) || IsCjkChar(right);
        }
    }
}
