using DgmlViewer.Models;
using Microsoft.Msagl.Drawing;
using DrawingColor = Microsoft.Msagl.Drawing.Color;

namespace DgmlViewer.Services;

public static class MsaglGraphFactory
{
    public static Graph Build(DgmlDocument doc, LayerDirection layerDirection)
    {
        string graphTitle = doc.Title ?? "DgmlGraph";
        var graph = new Graph(graphTitle) { Directed = true };

        graph.Attr.LayerDirection = layerDirection;
        graph.Attr.BackgroundColor = DrawingColor.Black;

        // Add all nodes (groups are just regular nodes for layout purposes).
        foreach (var id in doc.NodesById.Keys)
        { 
            graph.AddNode(id);
        }

        // Add non-containment links as edges.
        foreach (var link in doc.Links)
        {
            if (link.IsContainment)
            { 
                continue;
            }
            graph.AddEdge(link.Source.Trim(), link.Target.Trim());
        }

        // Style all nodes
        foreach (var (_, node) in doc.NodesById)
        {
            var dn = graph.FindNode(node.Id);
            if (dn == null)
            { 
                continue;
            }
            dn.LabelText = node.Label ?? node.Id;
            dn.Attr.Shape = Shape.Box;
            dn.Attr.XRadius = dn.Attr.YRadius = 4;

            if (!string.IsNullOrEmpty(node.BackgroundHex))
            {
                dn.Attr.FillColor = DrawingColorTranslator.FromDgmlCss(node.BackgroundHex);
                dn.Label.FontColor = PreferredLabelInner(dn.Attr.FillColor);
            }
            else
            {
                dn.Attr.FillColor = DrawingColor.White;
                dn.Label.FontColor = DrawingColor.Black;
            }

            dn.Label.FontName = SegoeUIFont;
            dn.Label.FontSize = (int)NodeBadgeMetrics.FontSize;
        }

        foreach (var edge in graph.Edges)
        {
            edge.Attr.Color = DrawingColor.Gray;
            edge.Attr.ArrowheadLength *= 1.35;
            edge.Attr.LineWidth *= 2;
            edge.Attr.ArrowheadAtTarget = ArrowStyle.Normal;
            edge.Attr.Separation = 1;
        }

        graph.Attr.OptimizeLabelPositions = true;
        graph.Attr.Margin = 12;
        return graph;
    }

    const string SegoeUIFont = "Segoe UI";

    public static DrawingColor PreferredLabel(DrawingColor fill) => PreferredLabelInner(fill);

    static DrawingColor PreferredLabelInner(DrawingColor fill)
    {
        double lum = RelativeLuminance(fill);
        return lum > 0.55 ? DrawingColor.Black : DrawingColor.White;
    }

    static double RelativeLuminance(DrawingColor c)
    {
        static double Chan(byte v) => v / 255d <= 0.03928 ? v / 255d / 12.92 : Math.Pow((v / 255d + 0.055) / 1.055, 2.4);

        double r = Chan(c.R), g = Chan(c.G), b = Chan(c.B), a = c.A / 255d;
        var rgb = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        return rgb * a + (1 - a);
    }

    sealed class DrawingColorTranslator
    {
        public static DrawingColor FromDgmlCss(string css)
        {
            if (string.IsNullOrWhiteSpace(css))
            { 
                return DrawingColor.White;
            }
            css = css.Trim();
            var name = CssColorNames.Resolve(css);

            if (name.HasValue)
            { 
                return name.Value;
            }

            try
            {
                if (!css.StartsWith("#", StringComparison.Ordinal))
                { 
                    return DrawingColor.White;
                }

                var hex = css[1..];
                byte a = 255;
                byte r = 255, g = 255, b = 255;
                if (hex.Length == 8)
                {
                    a = Convert.ToByte(hex[..2], 16);
                    r = Convert.ToByte(hex.Substring(2, 2), 16);
                    g = Convert.ToByte(hex.Substring(4, 2), 16);
                    b = Convert.ToByte(hex.Substring(6, 2), 16);
                    return new DrawingColor(a, r, g, b);
                }

                if (hex.Length == 6)
                {
                    r = Convert.ToByte(hex[..2], 16);
                    g = Convert.ToByte(hex.Substring(2, 2), 16);
                    b = Convert.ToByte(hex.Substring(4, 2), 16);
                    return new DrawingColor(r, g, b);
                }
            }
            catch
            {
                // :(
            }

            return DrawingColor.White;
        }
    }

    static class CssColorNames
    {
        static readonly Dictionary<string, DrawingColor> Map = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Black"] = DrawingColor.Black,
            ["White"] = DrawingColor.White,
            ["Red"] = DrawingColor.Red,
            ["Green"] = DrawingColor.Green,
            ["Blue"] = DrawingColor.Blue,
            ["Gray"] = DrawingColor.Gray,
            ["Yellow"] = DrawingColor.Yellow
        };

        public static DrawingColor? Resolve(string name)
        {
            return Map.TryGetValue(name, out var c) ? c : null;
        }
    }
}