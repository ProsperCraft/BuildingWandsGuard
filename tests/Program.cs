using System.Reflection;
using HarmonyLib;
using ProsperCraft.BuildingWandsGuard;

int checks=0;
void Check(bool ok,string label){ checks++; if(!ok) throw new Exception("FAILED: "+label); }
var cfg=new GuardConfig();
// Player standing at 0,64,0 with eyes 1.6 up, vanilla survival reach 4.5.
double ex=0.5, ey=65.6, ez=0.5, reach=4.5;
string? Run(IEnumerable<Cell> cells) => GuardRules.Check(cells.ToList(),ex,ey,ez,reach,cfg);

// Legitimate shapes from each wand mode.
var line=Enumerable.Range(2,10).Select(x=>new Cell(x,64,0));
Check(Run(line)==null,"LINE mode: 10 blocks starting next to the player");
var area=from x in Enumerable.Range(1,20) from z in Enumerable.Range(-10,20) select new Cell(x,63,z);
Check(Run(area)==null,"AREA mode: 20x20 floor layer (400 blocks)");
var checker=from x in Enumerable.Range(1,10) from z in Enumerable.Range(0,10) where (x+z)%2==0 select new Cell(x,63,z);
Check(Run(checker)==null,"CHECKER mode: diagonal pattern counts as connected");
var wall=from y in Enumerable.Range(60,10) from z in Enumerable.Range(-5,30) select new Cell(3,y,z);
Check(Run(wall)==null,"AREA mode on a wall: long connected wall within 64");
var deep=from x in Enumerable.Range(1,10) from y in Enumerable.Range(54,10) select new Cell(x,y,1);
Check(Run(deep)==null,"extruded fill several layers deep");
Check(Run([new Cell(1,64,0)])==null,"single block");

// What a modified client could send.
Check(Run([new Cell(500,64,500)])?.Contains("too far")==true,"one block far away");
Check(Run(Enumerable.Range(10,10).Select(x=>new Cell(x,64,0)))?.Contains("within reach")==true,"fill starting out of reach");
Check(Run(Enumerable.Range(1,70).Select(x=>new Cell(x,64,0)))?.Contains("too far")==true,"line running past 64 blocks");
Check(Run([new Cell(1,64,0),new Cell(2,64,0),new Cell(6,64,6)])?.Contains("not connected")==true,"scattered blocks");
var big=from x in Enumerable.Range(1,40) from z in Enumerable.Range(-15,30) select new Cell(x,63,z);
Check(Run(big)?.Contains("too many")==true,"1200 blocks is over the cap");
Check(Run([new Cell(1,64,0),new Cell(1,64,0)])?.Contains("repeated")==true,"duplicates");
Check(Run([])=="no blocks","empty list");
Check(Math.Abs(GuardRules.Distance(new Cell(0,65,0),ex,ey,ez))<1e-9,"standing inside a block is distance 0");
Check(Math.Abs(GuardRules.Distance(new Cell(3,65,0),ex,ey,ez)-2.5)<1e-9,"distance is to the nearest face");

// The real Building Wands 1.0.2 handler: find it, patch it, and confirm the prefix blocks a bad request.
var dll=Environment.GetEnvironmentVariable("BUILDINGWANDS_DLL");
if(dll!=null && File.Exists(dll))
{
    var asm=Assembly.LoadFrom(dll);
    Check(GuardSystem.FindTarget()!=null,"HandleBlockPlacementPacket found in buildingwands.dll");
    var target=GuardSystem.FindTarget()!;
    var ps=target.GetParameters();
    Check(ps.Length==2 && ps[0].Name=="fromplayer" && ps[1].Name=="networkmessage","handler parameters match the prefix (fromplayer, networkmessage)");
    var packetType=asm.GetType("buildingwands.BlockPlacementPacket")!;
    Check(packetType.GetField("positions")?.FieldType==typeof(List<Vintagestory.API.MathTools.BlockPos>),"packet carries List<BlockPos> positions");
    var h=new Harmony("test."+GuardSystem.HarmonyId);
    h.Patch(target,prefix:new HarmonyMethod(typeof(GuardSystem),nameof(GuardSystem.Prefix)));
    Check(Harmony.GetPatchInfo(target)?.Prefixes.Any(p=>p.owner==h.Id)==true,"prefix installed on the real handler");
    // With the guard active but no player, the prefix must refuse; the original would throw on a null world, so a clean return proves it was skipped.
    var instance=Activator.CreateInstance(asm.GetType(GuardSystem.TargetType)!)!;
    var packet=Activator.CreateInstance(packetType)!;
    packetType.GetField("positions")!.SetValue(packet,new List<Vintagestory.API.MathTools.BlockPos>{new(1,2,3)});
    packetType.GetField("BlockID")!.SetValue(packet,1);
    typeof(GuardSystem).GetField("Instance",BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GuardSystem)));
    target.Invoke(instance,[null,packet]);
    Check(true,"guarded handler returned without running the original");
    h.UnpatchAll(h.Id);
}
else Console.WriteLine("SKIP: set BUILDINGWANDS_DLL to test against the real mod.");
Console.WriteLine($"PASS: {checks} checks.");
