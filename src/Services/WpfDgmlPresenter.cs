using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DgmlViewer.Models;
using Microsoft.Msagl.Drawing;
using WpfPoint = System.Windows.Point;

namespace DgmlViewer.Services;

public static class WpfDgmlPresenter
{
    public sealed record PopulateResult(Size LogicalExtents);

    public static PopulateResult Populate(Graph graph, DgmlDocument doc, Canvas canvas, IDictionary<string, Border> nodeBodiesMutable)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(nodeBodiesMutable);

        canvas.Children.Clear();
        nodeBodiesMutable.Clear();

        const double pad = 72d;

        Expand(graph, out double minX, out double maxX, out double minY, out double maxY);

        Size extents = new(Math.Max(maxX - minX + pad * 2d, 1d), Math.Max(maxY - minY + pad * 2d, 1d));

        canvas.Width = extents.Width;
        canvas.Height = extents.Height;

        WpfPoint Project(Microsoft.Msagl.Core.Geometry.Point p) => new(x: p.X - minX + pad, y: maxY - p.Y + pad);

        // Draw edges
        foreach (Edge edge in graph.Edges)
        {
            var srcBox = edge.SourceNode.BoundingBox;
            var tgtBox = edge.TargetNode.BoundingBox;
            WpfPoint srcC = Project(srcBox.Center);
            WpfPoint tgtC = Project(tgtBox.Center);

            WpfPoint sProj = AnchorOnBox(srcC, tgtC, srcBox.Width / 2d, srcBox.Height / 2d);
            WpfPoint tProj = AnchorOnBox(tgtC, srcC, tgtBox.Width / 2d, tgtBox.Height / 2d);

            var stroke = GrayStroke();
            var wire = new Line
            {
                X1 = sProj.X,
                Y1 = sProj.Y,
                X2 = tProj.X,
                Y2 = tProj.Y,
                Stroke = stroke,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                SnapsToDevicePixels = true
            };
            Canvas.SetZIndex(wire, 0);
            canvas.Children.Add(wire);

            Vector heading = Heading(sProj, tProj);
            AddArrow(canvas, tProj, heading, stroke);
        }

        // Compute projected positions for all nodes
        var nodePositions = new Dictionary<string, Rect>(StringComparer.Ordinal);
        foreach (Node node in graph.Nodes)
        {
            WpfPoint center = Project(node.BoundingBox.Center);
            double w = Math.Max(node.BoundingBox.Width, 4d);
            double h = Math.Max(node.BoundingBox.Height, 4d);
            nodePositions[node.Id] = new Rect(center.X - w / 2d, center.Y - h / 2d, w, h);
        }

        // Draw group containers behind their children
        foreach (var (groupId, children) in doc.GroupChildren)
        {
            if (children.Count == 0)
            {
                continue;
            }

            if (!doc.NodesById.TryGetValue(groupId, out var groupNode))
            {
                continue;
            }

            // Compute bounding box of all children
            double gLeft = double.MaxValue, gTop = double.MaxValue;
            double gRight = double.MinValue, gBottom = double.MinValue;
            foreach (var childId in children)
            {
                if (!nodePositions.TryGetValue(childId, out var childRect))
                {
                    continue;
                }
                gLeft = Math.Min(gLeft, childRect.Left);
                gTop = Math.Min(gTop, childRect.Top);
                gRight = Math.Max(gRight, childRect.Right);
                gBottom = Math.Max(gBottom, childRect.Bottom);
            }

            if (gLeft > gRight)
            {
                continue;
            }

            const double groupPad = 12d;
            const double headerHeight = 22d;
            double groupW = (gRight - gLeft) + groupPad * 2;
            double groupH = (gBottom - gTop) + groupPad * 2 + headerHeight;
            double groupX = gLeft - groupPad;
            double groupY = gTop - groupPad - headerHeight;

            var fillColor = GetNodeFillColor(groupNode);
            Border plate = GroupBadge(groupNode.Label ?? groupNode.Id, fillColor, groupW, groupH);

            Canvas.SetLeft(plate, groupX);
            Canvas.SetTop(plate, groupY);
            Canvas.SetZIndex(plate, 5);
            nodeBodiesMutable[groupId] = plate;
            canvas.Children.Add(plate);
        }

        // Draw regular nodes on top.
        foreach (Node node in graph.Nodes)
        {
            if (doc.NodesById.TryGetValue(node.Id, out var dgmlNode) && dgmlNode.IsGroup)
            {
                continue;
            }

            Border plate = Badge(node);
            var rect = nodePositions[node.Id];

            Canvas.SetLeft(plate, rect.X);
            Canvas.SetTop(plate, rect.Y);
            Canvas.SetZIndex(plate, 30);
            nodeBodiesMutable[node.Id] = plate;
            canvas.Children.Add(plate);
        }

        return new PopulateResult(extents);
    }

    static Microsoft.Msagl.Drawing.Color GetNodeFillColor(DgmlNode node)
    {
        if (!string.IsNullOrEmpty(node.BackgroundHex))
        {
            return ParseColor(node.BackgroundHex);
        }
        return Microsoft.Msagl.Drawing.Color.White;
    }

    static Microsoft.Msagl.Drawing.Color ParseColor(string css)
    {
        css = css.Trim();
        if (!css.StartsWith("#", StringComparison.Ordinal) || css.Length < 7)
        {
            return Microsoft.Msagl.Drawing.Color.White;
        }

        try
        {
            var hex = css[1..];
            if (hex.Length == 8)
            {
                return new Microsoft.Msagl.Drawing.Color(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16), Convert.ToByte(hex.Substring(6, 2), 16));
            }

            if (hex.Length == 6)
            {
                return new Microsoft.Msagl.Drawing.Color(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
            }
        }
        catch
        {
            // :(
        }
        return Microsoft.Msagl.Drawing.Color.White;
    }

    static SolidColorBrush GrayStroke() => new(System.Windows.Media.Color.FromRgb(120, 120, 120));

    static void AddArrow(Canvas host, WpfPoint tipCanvas, Vector unitForward, Brush fillBrush)
    {
        unitForward = Normalize(unitForward);
        Vector orthogonal = new(-unitForward.Y, unitForward.X);
        const double shaft = 9d;

        WpfPoint basePoint = WpfPoint.Subtract(tipCanvas, unitForward * shaft);
        WpfPoint leftFlank = WpfPoint.Add(basePoint, orthogonal * (shaft * 0.55));
        WpfPoint rightFlank = WpfPoint.Add(basePoint, orthogonal * -(shaft * 0.55));

        var wedge = new Polygon
        {
            Fill = fillBrush,
            Stroke = fillBrush,
            Points = new PointCollection { tipCanvas, leftFlank, rightFlank },
            StrokeThickness = 0,
            SnapsToDevicePixels = true,
            StrokeLineJoin = PenLineJoin.Round
        };

        Canvas.SetZIndex(wedge, 5);
        host.Children.Add(wedge);
    }

    static Border Badge(Node vertex)
    {
        double spanX = Math.Max(vertex.BoundingBox.Width, 4d);
        double spanY = Math.Max(vertex.BoundingBox.Height, 4d);

        var fillBrush = ToBrush(vertex.Attr.FillColor);
        var foreground = ToBrush(MsaglGraphFactory.PreferredLabel(vertex.Attr.FillColor));

        return new Border
        {
            Width = spanX,
            Height = spanY,
            Background = fillBrush,
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(82, 82, 82)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4),
            Child = new TextBlock
            {
                Text = vertex.LabelText ?? vertex.Id,
                Foreground = foreground,
                FontFamily = new FontFamily(NodeBadgeMetrics.FontFamilyName),
                FontSize = NodeBadgeMetrics.FontSize,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(4, 2, 4, 2)
            },
            UseLayoutRounding = true,
            SnapsToDevicePixels = true
        };
    }

    static Border GroupBadge(string label, Microsoft.Msagl.Drawing.Color fillColor, double width, double height)
    {
        var borderBrush = ToBrush(fillColor);
        var foreground = ToBrush(MsaglGraphFactory.PreferredLabel(new Microsoft.Msagl.Drawing.Color(60, fillColor.R, fillColor.G, fillColor.B)));

        return new Border
        {
            Width = width,
            Height = height,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, fillColor.R, fillColor.G, fillColor.B)),
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 6),
            Child = new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 220, 220)),
                FontFamily = new FontFamily(NodeBadgeMetrics.FontFamilyName),
                FontSize = NodeBadgeMetrics.FontSize - 1,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(2, 1, 2, 0)
            },
            UseLayoutRounding = true,
            SnapsToDevicePixels = true
        };
    }

    static WpfPoint AnchorOnBox(WpfPoint center, WpfPoint toward, double halfW, double halfH)
    {
        Vector dir = toward - center;
        double len = dir.Length;
        if (len < 1e-6)
        {
            return center;
        }

        dir /= len;
        double tx = Math.Abs(dir.X) > 1e-6 ? halfW / Math.Abs(dir.X) : double.PositiveInfinity;
        double ty = Math.Abs(dir.Y) > 1e-6 ? halfH / Math.Abs(dir.Y) : double.PositiveInfinity;
        double dist = Math.Min(tx, ty);
        return center + dir * dist;
    }

    static SolidColorBrush ToBrush(Microsoft.Msagl.Drawing.Color tint) => new(System.Windows.Media.Color.FromArgb(tint.A, tint.R, tint.G, tint.B));

    static Vector Heading(WpfPoint tail, WpfPoint head) => Normalize(new Vector(head.X - tail.X, head.Y - tail.Y));

    static Vector Normalize(Vector direction)
    {
        double magnitude = direction.Length;

        return magnitude <= double.Epsilon ? new Vector(0d, -1d) : direction / magnitude;
    }

    static void Expand(Graph graph, out double minX, out double maxX, out double minY, out double maxY)
    {
        minX = double.PositiveInfinity;
        maxX = double.NegativeInfinity;
        minY = double.PositiveInfinity;
        maxY = double.NegativeInfinity;

        foreach (Node node in graph.Nodes)
        {
            var bb = node.BoundingBox;
            minX = Math.Min(minX, bb.LeftBottom.X);
            maxX = Math.Max(maxX, bb.RightBottom.X);
            minY = Math.Min(minY, bb.LeftBottom.Y);
            maxY = Math.Max(maxY, bb.LeftTop.Y);
        }

        if (!double.IsFinite(minX) || !double.IsFinite(minY))
        {
            minX = -320d;
            maxX = 640d;
            minY = -240d;
            maxY = 480d;
        }
    }
}