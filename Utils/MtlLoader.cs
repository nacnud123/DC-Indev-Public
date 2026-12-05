using System.Globalization;

namespace DCI.Utils;

/// <summary>Minimal .mtl parser that only reads each material's diffuse texture (map_Kd).</summary>
public static class MtlLoader
{
    public static Dictionary<string, string> Load(string mtlPath)
    {
        string mtlDir  = Path.GetDirectoryName(mtlPath) ?? "";
        var result     = new Dictionary<string, string>();
        // Tracks which material block we're in, since map_Kd lines belong to whichever "newmtl <name>" preceded them
        string? curMat = null;

        foreach (var line in File.ReadLines(mtlPath))
        {
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                continue;

            if (parts[0] == "newmtl")
                curMat = parts[1];
            else if (parts[0] == "map_Kd" && curMat != null)
                result[curMat] = Path.Combine(mtlDir, parts[1]);
        }

        return result;
    }
}
