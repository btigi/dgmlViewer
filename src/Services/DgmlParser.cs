using System.IO;
using System.Xml.Linq;
using DgmlViewer.Models;

namespace DgmlViewer.Services;

public static class DgmlParser
{
    static readonly XNamespace Dgml = "http://schemas.microsoft.com/vs/2009/dgml";

    public static DgmlDocument Parse(Stream stream)
    {
        var doc = XDocument.Load(stream, LoadOptions.PreserveWhitespace);
        var root = doc.Root ?? throw new InvalidOperationException("Empty XML document.");

        if (!string.Equals(root.Name.Namespace.NamespaceName, Dgml.NamespaceName, StringComparison.Ordinal))
        { 
            throw new InvalidOperationException($"Unsupported root namespace: '{root.Name.Namespace.NamespaceName}'. Expected DGML.");
        }

        var graphTitle = root.Attribute("Title") is { Value: string t } ? t.Trim() : null;

        var nodes =
            root.Descendants(Dgml + "Node")
                .Select(ParseNode)
                .Where(n => n is not null)
                .Cast<DgmlNode>()
                .ToList();

        var links =
            root.Descendants(Dgml + "Link")
                .Select(ParseLink)
                .Where(l => !string.IsNullOrEmpty(l.Source) && !string.IsNullOrEmpty(l.Target))
                .ToList();

        return new DgmlDocument(nodes, links, graphTitle);
    }

    public static DgmlDocument ParseFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Parse(fs);
    }

    static DgmlNode? ParseNode(XElement e)
    {
        var idAttr = e.Attribute("Id")?.Value;
        if (string.IsNullOrWhiteSpace(idAttr))
        {
            return null;
        }

        var id = idAttr.Trim();

        string? label = null;
        if (e.Attribute("Label")?.Value.Trim() is { Length: > 0 } ln)
            label = ln;

        string? bg = null;
        if (e.Attribute("Background")?.Value.Trim() is { Length: > 0 } b)
            bg = b;

        var isGroup = e.Attribute("Group") is not null;

        return new DgmlNode(id, label, bg, isGroup);
    }

    static DgmlLink ParseLink(XElement e)
    {
        var s = e.Attribute("Source")?.Value?.Trim();
        var t = e.Attribute("Target")?.Value?.Trim();
        var isContainment = string.Equals(e.Attribute("Category")?.Value?.Trim(), "Contains", StringComparison.OrdinalIgnoreCase);
        return new DgmlLink(s ?? "", t ?? "", isContainment);
    }
}