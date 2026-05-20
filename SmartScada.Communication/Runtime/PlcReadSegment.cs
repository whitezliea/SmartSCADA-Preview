using SmartScada.Communication.Models;

namespace SmartScada.Communication.Runtime;

public sealed class PlcReadSegment
{
    public PlcReadSegment(IReadOnlyList<PlcScanTagDefinition> tags)
    {
        if (tags.Count == 0)
            throw new ArgumentException("PLC read segment must contain at least one tag.", nameof(tags));

        Tags = tags.OrderBy(x => x.Address).ToArray();
        var first = Tags[0].Address;
        DeviceId = first.DeviceId.Value;
        Area = first.Area;
        DbNumber = first.DbNumber;
        Start = Tags.Min(x => x.Address.Start);
        EndExclusive = Tags.Max(x => x.Address.Start + Math.Max(1, (int)x.Address.DataSize));
    }

    public string DeviceId { get; }
    public string Area { get; }
    public int? DbNumber { get; }
    public int Start { get; }
    public int EndExclusive { get; }
    public int Length => EndExclusive - Start;
    public IReadOnlyList<PlcScanTagDefinition> Tags { get; }

    public static IReadOnlyList<PlcReadSegment> Create(
        IEnumerable<PlcScanTagDefinition> tags,
        int maxGap = 4,
        int maxSegmentLength = 120)
    {
        var ordered = tags
            .OrderBy(x => x.Address.DeviceId.Value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Address.Area, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Address.DbNumber)
            .ThenBy(x => x.Address.Start)
            .ToArray();

        var segments = new List<PlcReadSegment>();
        var current = new List<PlcScanTagDefinition>();

        foreach (var tag in ordered)
        {
            if (current.Count == 0)
            {
                current.Add(tag);
                continue;
            }

            var currentSegment = new PlcReadSegment(current);
            var sameArea =
                string.Equals(currentSegment.DeviceId, tag.Address.DeviceId.Value, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(currentSegment.Area, tag.Address.Area, StringComparison.OrdinalIgnoreCase) &&
                currentSegment.DbNumber == tag.Address.DbNumber;

            var gap = tag.Address.Start - currentSegment.EndExclusive;
            var mergedLength = Math.Max(currentSegment.EndExclusive, tag.Address.Start + Math.Max(1, (int)tag.Address.DataSize)) - currentSegment.Start;

            if (sameArea && gap <= maxGap && mergedLength <= maxSegmentLength)
            {
                current.Add(tag);
                continue;
            }

            segments.Add(currentSegment);
            current = new List<PlcScanTagDefinition> { tag };
        }

        if (current.Count > 0)
            segments.Add(new PlcReadSegment(current));

        return segments;
    }
}
