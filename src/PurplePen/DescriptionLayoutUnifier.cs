using System;
using System.Drawing;

namespace PurplePen
{
    public enum DescriptionPageAnchor
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    public class DescriptionLayoutStyle
    {
        public bool ApplyWidth = true;
        public float WidthPaperMm = 40.0F;
        public bool ApplyPosition = true;
        public DescriptionPageAnchor Anchor = DescriptionPageAnchor.TopLeft;
        public float HorizontalOffsetPaperMm = 5.0F;
        public float VerticalOffsetPaperMm = 5.0F;
        public bool ApplyColumns = false;
        public int NumColumns = 1;
        public string SourceLabel = "";

        public DescriptionLayoutStyle Clone()
        {
            return (DescriptionLayoutStyle)MemberwiseClone();
        }
    }

    public class DescriptionTargetInfo
    {
        public CourseDesignator CourseDesignator;
        public Id<Special> SpecialId;
        public string DisplayName;
        public bool IsCurrentCourse;
        public bool IsSharedSpecial;
        public float ScaleRatio;
        public float PrintScale;
        public int CurrentColumns;
        public float CurrentCellSizeMapMm;
        public RectangleF CurrentBoxRectMap;
        public RectangleF PageRectMap;
        public float CurrentWidthPaperMm;
        public float CurrentHeightPaperMm;
        public int LineCount;
        public DescriptionKind DescriptionKind;
    }

    public struct DescriptionPlacement
    {
        public PointF TopLeft;
        public float CellSizeMapMm;
        public int NumColumns;
    }

    public static class DescriptionLayoutUnifier
    {
        const float ColumnGapFactor = 0.60F;
        const float MarginFactor = 0.10F; // margin = cellSize / 20 on each side -> 0.10 total
        const float MinCellSizeMapMm = 0.5F;

        public static int WidthInCells(DescriptionKind kind)
        {
            return (kind == DescriptionKind.SymbolsAndText) ? 13 : 8;
        }

        public static int ColumnLengthInCells(int lineCount, int numColumns)
        {
            if (numColumns < 1)
                numColumns = 1;
            int safeLines = Math.Max(1, lineCount);
            return Math.Max(1, (safeLines + numColumns - 1) / numColumns);
        }

        public static float WidthFactor(DescriptionKind kind, int numColumns)
        {
            if (numColumns < 1)
                numColumns = 1;
            return WidthInCells(kind) * numColumns + ColumnGapFactor * (numColumns - 1) + MarginFactor;
        }

        public static float TotalWidthMap(float cellSizeMap, DescriptionKind kind, int numColumns)
        {
            return cellSizeMap * WidthFactor(kind, numColumns);
        }

        public static float TotalHeightMap(float cellSizeMap, int lineCount, int numColumns)
        {
            return cellSizeMap * (ColumnLengthInCells(lineCount, numColumns) + MarginFactor);
        }

        // Map coordinates are Y-up: RectangleF.Top is visual bottom, RectangleF.Bottom is visual top.
        public static RectangleF ComputeBoxRect(PointF topLeft, float cellSizeMap, DescriptionKind kind, int lineCount, int numColumns)
        {
            float width = TotalWidthMap(cellSizeMap, kind, numColumns);
            float height = TotalHeightMap(cellSizeMap, lineCount, numColumns);
            return new RectangleF(topLeft.X, topLeft.Y - height, width, height);
        }

        public static float SafeScaleRatio(float scaleRatio)
        {
            return (scaleRatio > 0.0001F) ? scaleRatio : 1.0F;
        }

        public static DescriptionPageAnchor DetectNearestAnchor(RectangleF boxRectMap, RectangleF pageRectMap)
        {
            bool left = (boxRectMap.Left + boxRectMap.Right) <= (pageRectMap.Left + pageRectMap.Right);
            bool top = (boxRectMap.Top + boxRectMap.Bottom) >= (pageRectMap.Top + pageRectMap.Bottom);

            if (top)
                return left ? DescriptionPageAnchor.TopLeft : DescriptionPageAnchor.TopRight;
            else
                return left ? DescriptionPageAnchor.BottomLeft : DescriptionPageAnchor.BottomRight;
        }

        public static void ExtractOffsetsPaperMm(RectangleF boxRectMap, RectangleF pageRectMap, float scaleRatio,
            DescriptionPageAnchor anchor, out float hOffsetPaperMm, out float vOffsetPaperMm)
        {
            float safeScale = SafeScaleRatio(scaleRatio);

            if (anchor == DescriptionPageAnchor.TopLeft || anchor == DescriptionPageAnchor.BottomLeft)
                hOffsetPaperMm = (boxRectMap.Left - pageRectMap.Left) / safeScale;
            else
                hOffsetPaperMm = (pageRectMap.Right - boxRectMap.Right) / safeScale;

            if (anchor == DescriptionPageAnchor.TopLeft || anchor == DescriptionPageAnchor.TopRight)
                vOffsetPaperMm = (pageRectMap.Bottom - boxRectMap.Bottom) / safeScale;
            else
                vOffsetPaperMm = (boxRectMap.Top - pageRectMap.Top) / safeScale;
        }

        public static DescriptionLayoutStyle ExtractStyle(DescriptionTargetInfo source)
        {
            DescriptionPageAnchor anchor = DetectNearestAnchor(source.CurrentBoxRectMap, source.PageRectMap);
            return ExtractStyle(source, anchor);
        }

        public static DescriptionLayoutStyle ExtractStyle(DescriptionTargetInfo source, DescriptionPageAnchor anchor)
        {
            float hOffset;
            float vOffset;
            ExtractOffsetsPaperMm(source.CurrentBoxRectMap, source.PageRectMap, source.ScaleRatio, anchor, out hOffset, out vOffset);

            DescriptionLayoutStyle style = new DescriptionLayoutStyle();
            style.ApplyWidth = true;
            style.WidthPaperMm = source.CurrentWidthPaperMm;
            style.ApplyPosition = true;
            style.Anchor = anchor;
            style.HorizontalOffsetPaperMm = hOffset;
            style.VerticalOffsetPaperMm = vOffset;
            style.ApplyColumns = true;
            style.NumColumns = Math.Max(1, source.CurrentColumns);
            style.SourceLabel = source.DisplayName ?? "";
            return style;
        }

        public static DescriptionPlacement ComputeTargetPlacement(DescriptionTargetInfo target, DescriptionLayoutStyle style)
        {
            int targetCols = style.ApplyColumns ? Math.Max(1, Math.Min(100, style.NumColumns)) : Math.Max(1, target.CurrentColumns);
            float safeScale = SafeScaleRatio(target.ScaleRatio);

            float targetCellSizeMap;
            if (style.ApplyWidth && style.WidthPaperMm > 0) {
                float factor = WidthFactor(target.DescriptionKind, targetCols);
                targetCellSizeMap = Math.Max(MinCellSizeMapMm, (style.WidthPaperMm * safeScale) / factor);
            }
            else {
                targetCellSizeMap = Math.Max(MinCellSizeMapMm, target.CurrentCellSizeMapMm);
            }

            float newWidthMap = TotalWidthMap(targetCellSizeMap, target.DescriptionKind, targetCols);
            float newHeightMap = TotalHeightMap(targetCellSizeMap, target.LineCount, targetCols);

            PointF newTopLeft;
            if (style.ApplyPosition && target.PageRectMap.Width > 0 && target.PageRectMap.Height > 0) {
                float hOffsetMap = style.HorizontalOffsetPaperMm * safeScale;
                float vOffsetMap = style.VerticalOffsetPaperMm * safeScale;

                float left = (style.Anchor == DescriptionPageAnchor.TopLeft || style.Anchor == DescriptionPageAnchor.BottomLeft)
                    ? (target.PageRectMap.Left + hOffsetMap)
                    : (target.PageRectMap.Right - hOffsetMap - newWidthMap);

                float topY = (style.Anchor == DescriptionPageAnchor.TopLeft || style.Anchor == DescriptionPageAnchor.TopRight)
                    ? (target.PageRectMap.Bottom - vOffsetMap)
                    : (target.PageRectMap.Top + vOffsetMap + newHeightMap);

                newTopLeft = new PointF(left, topY);
            }
            else {
                // Keep existing visual top-left corner when position is not being changed (or page rect is degenerate).
                newTopLeft = new PointF(target.CurrentBoxRectMap.Left, target.CurrentBoxRectMap.Bottom);
            }

            DescriptionPlacement placement = new DescriptionPlacement();
            placement.TopLeft = newTopLeft;
            placement.CellSizeMapMm = targetCellSizeMap;
            placement.NumColumns = targetCols;
            return placement;
        }

        public static string AnchorDisplayName(DescriptionPageAnchor anchor)
        {
            switch (anchor) {
            case DescriptionPageAnchor.TopLeft:
                return "左上角";
            case DescriptionPageAnchor.TopRight:
                return "右上角";
            case DescriptionPageAnchor.BottomLeft:
                return "左下角";
            case DescriptionPageAnchor.BottomRight:
                return "右下角";
            default:
                return "左上角";
            }
        }
    }
}
