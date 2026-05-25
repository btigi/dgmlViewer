using Microsoft.Msagl.Core.Geometry;
using Microsoft.Msagl.Core.Geometry.Curves;
using Microsoft.Msagl.Core.Layout;
using Microsoft.Msagl.Drawing;
using Microsoft.Msagl.Miscellaneous;
using GeomNode = Microsoft.Msagl.Core.Layout.Node;

namespace DgmlViewer.Services;

public static class MsaglGraphLayout
{
    public static void Layout(Graph drawingGraph)
    {
        ArgumentNullException.ThrowIfNull(drawingGraph);
        drawingGraph.CreateGeometryGraph();
        var geometryGraph = drawingGraph.GeometryGraph ?? throw new InvalidOperationException("Geometry graph unavailable after creation.");

        AssignNodeSizes(drawingGraph, geometryGraph);

        var settings = drawingGraph.CreateLayoutSettings();
        LayoutHelpers.CalculateLayout(geometryGraph, settings, null, null);
    }

    static void AssignNodeSizes(Graph drawingGraph, GeometryGraph geometryGraph)
    {
        foreach (GeomNode geomNode in geometryGraph.Nodes)
        {
            string text = ResolveLabel(drawingGraph, geomNode);
            var badge = NodeBadgeMetrics.MeasureBadge(text);

            geomNode.BoundaryCurve = CurveFactory.CreateRectangleWithRoundedCorners(badge.Width, badge.Height, 4, 4, new Point(0, 0));
        }
    }

    static string ResolveLabel(Graph drawingGraph, GeomNode geomNode)
    {
        Microsoft.Msagl.Drawing.Node? drawingNode = geomNode.UserData as Microsoft.Msagl.Drawing.Node ?? (geomNode.UserData is string id ? drawingGraph.FindNode(id) : null);
        return drawingNode?.LabelText ?? drawingNode?.Id ?? "";
    }
}