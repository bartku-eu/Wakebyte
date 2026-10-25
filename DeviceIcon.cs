using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
namespace Wakebyte;

public sealed record DeviceIcon(string Id, string LabelKey, string Path)
{
    public string Label => L.T(LabelKey);
    public Geometry Geometry => Geometry.Parse(Path);
    public static IReadOnlyList<DeviceIcon> All { get; } = new[] {
        new DeviceIcon("desktop", "komputer", "M2,2 H22 V16 H2 Z M11,16 H13 V20 H18 V22 H6 V20 H11 Z M4,4 V14 H20 V4 Z"),
        new DeviceIcon("laptop", "laptop", "M4,2 H20 V16 H23 V20 H1 V16 H4 Z M6,4 V14 H18 V4 Z M3,17 V18 H21 V17 Z"),
        new DeviceIcon("server", "serwer", "M3,1 H21 V7 H3 Z M3,9 H21 V15 H3 Z M3,17 H21 V23 H3 Z M5,3 V5 H7 V3 Z M5,11 V13 H7 V11 Z M5,19 V21 H7 V19 Z"),
        new DeviceIcon("nas", "dysk_nas", "M3,2 H21 V22 H3 Z M5,4 V16 H19 V4 Z M6,18 H10 V20 H6 Z M16,18 H18 V20 H16 Z"),
        new DeviceIcon("mini", "mini_pc", "M2,6 H22 V19 H2 Z M4,8 V17 H20 V8 Z M6,11 H10 V13 H6 Z M16,11 H18 V13 H16 Z"),
        new DeviceIcon("network", "router", "M3,10 H21 V21 H3 Z M5,12 V19 H19 V12 Z M5,2 H7 V10 H5 Z M17,2 H19 V10 H17 Z M7,15 H9 V17 H7 Z M11,15 H13 V17 H11 Z"),
    };
    public static DeviceIcon Find(string id) => All.FirstOrDefault(x => x.Id == id) ?? All[0];
}
