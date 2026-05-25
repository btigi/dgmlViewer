namespace DgmlViewer.Models;

public sealed record DgmlNode(string Id, string? Label, string? BackgroundHex, bool IsGroup);

public sealed record DgmlLink(string Source, string Target, bool IsContainment);

public sealed class DgmlDocument(IReadOnlyList<DgmlNode> nodes, IReadOnlyList<DgmlLink> links, string? title)
{
    public IReadOnlyList<DgmlNode> Nodes { get; } = nodes;
    public IReadOnlyList<DgmlLink> Links { get; } = links;
    public string? Title { get; } = title;
    public IReadOnlyDictionary<string, DgmlNode> NodesById { get; } = Build(nodes);
    public IReadOnlyDictionary<string, List<string>> GroupChildren { get; } = BuildGroups(links);
    public IReadOnlyDictionary<string, string> ChildToParent { get; } = BuildChildToParent(links);

    static IReadOnlyDictionary<string, DgmlNode> Build(IReadOnlyList<DgmlNode> nodes)
    {
        var d = new Dictionary<string, DgmlNode>(StringComparer.Ordinal);
        foreach (var n in nodes)
        { 
            d[n.Id] = n;
        }
        return d;
    }

    static IReadOnlyDictionary<string, List<string>> BuildGroups(IReadOnlyList<DgmlLink> links)
    {
        var d = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var link in links)
        {
            if (!link.IsContainment) continue;
            if (!d.TryGetValue(link.Source, out var list))
            {
                list = [];
                d[link.Source] = list;
            }
            list.Add(link.Target);
        }
        return d;
    }

    static IReadOnlyDictionary<string, string> BuildChildToParent(IReadOnlyList<DgmlLink> links)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var link in links)
        {
            if (!link.IsContainment) continue;
            d[link.Target] = link.Source;
        }
        return d;
    }
}