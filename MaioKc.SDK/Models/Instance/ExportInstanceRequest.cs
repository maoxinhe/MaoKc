using System.Collections.Generic;

namespace MaioKc.SDK.Models.Instance;

public class ExportInstanceRequest
{
    public List<string> Excludes { get; set; } = new List<string>();
}
