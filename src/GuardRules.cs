namespace ProsperCraft.BuildingWandsGuard;

/// <summary>Settings, stored in ModConfig/BuildingWandsGuard.json.</summary>
public sealed class GuardConfig
{
    /// <summary>Most blocks one use may place. The wand itself stops at 1000.</summary>
    public int MaxBlocks { get; set; } = 1000;
    /// <summary>Furthest any placed block may be from the player's eyes, in blocks.</summary>
    public double MaxDistance { get; set; } = 64;
    /// <summary>Extra blocks allowed on top of the player's reach for the block nearest to them.</summary>
    public double ReachSlack { get; set; } = 3;
    /// <summary>Minimum time between two wand uses by one player, in milliseconds.</summary>
    public int CooldownMs { get; set; } = 250;
    /// <summary>Write refused uses to the server log.</summary>
    public bool LogRejections { get; set; } = true;
}

public readonly record struct Cell(int X,int Y,int Z);

/// <summary>Pure checks, testable without a running game.</summary>
public static class GuardRules
{
    /// <summary>
    /// Checks a requested fill. Returns null when allowed, otherwise the reason it was refused.
    /// eye is the player's eye position; reach is their block interaction range.
    /// </summary>
    public static string? Check(IReadOnlyList<Cell> cells,double eyeX,double eyeY,double eyeZ,double reach,GuardConfig config)
    {
        if(cells.Count==0) return "no blocks";
        if(cells.Count>config.MaxBlocks) return $"too many blocks ({cells.Count} > {config.MaxBlocks})";
        var set=new HashSet<Cell>(cells);
        if(set.Count!=cells.Count) return "repeated positions";
        double nearest=double.MaxValue;
        foreach(var c in cells)
        {
            double d=Distance(c,eyeX,eyeY,eyeZ);
            if(d>config.MaxDistance) return $"block too far away ({d:0.#} > {config.MaxDistance:0.#})";
            if(d<nearest) nearest=d;
        }
        if(nearest>reach+config.ReachSlack) return $"fill does not start within reach ({nearest:0.#} > {reach+config.ReachSlack:0.#})";
        if(!Connected(set)) return "blocks are not connected";
        return null;
    }

    /// <summary>Distance from the eye to the nearest point of the block.</summary>
    public static double Distance(Cell c,double x,double y,double z)
    {
        double dx=Math.Max(0,Math.Max(c.X-x,x-(c.X+1)));
        double dy=Math.Max(0,Math.Max(c.Y-y,y-(c.Y+1)));
        double dz=Math.Max(0,Math.Max(c.Z-z,z-(c.Z+1)));
        return Math.Sqrt(dx*dx+dy*dy+dz*dz);
    }

    /// <summary>
    /// True when every block touches the group through a face, edge or corner. All wand modes satisfy this:
    /// lines and areas share faces, and the checker pattern touches diagonally.
    /// </summary>
    public static bool Connected(HashSet<Cell> set)
    {
        if(set.Count<=1) return true;
        var seen=new HashSet<Cell>();
        var stack=new Stack<Cell>();
        var first=set.First();
        stack.Push(first); seen.Add(first);
        while(stack.Count>0)
        {
            var c=stack.Pop();
            for(int dx=-1;dx<=1;dx++) for(int dy=-1;dy<=1;dy++) for(int dz=-1;dz<=1;dz++)
            {
                if(dx==0 && dy==0 && dz==0) continue;
                var n=new Cell(c.X+dx,c.Y+dy,c.Z+dz);
                if(set.Contains(n) && seen.Add(n)) stack.Push(n);
            }
        }
        return seen.Count==set.Count;
    }
}
