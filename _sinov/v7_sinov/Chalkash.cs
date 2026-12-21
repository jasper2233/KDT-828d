// Stend uchun: KDT PanelSaw.PanelCut.dll NUSXASIDA (scratch) yopiq/himoyalangan maydon nomlarini chalkashtirish —
// haqiqiy KDT 3.0.2.2 dagidek (stanok 17.12). Ochiq a'zolar va tur nomlari o'zgarmaydi.
using System; using System.Linq; using Mono.Cecil;
class C { static int Main(string[] a) {
  var asm = AssemblyDefinition.ReadAssembly(a[0]); var m = asm.MainModule; int n = 0;
  var r = new System.Collections.Generic.Dictionary<string, string> {
    { "PanelSaw.PanelCut.IOpBoardImage.graphic", "tQ8vLm2Xa" }, { "PanelSaw.PanelCut.OpBoardImage.panelDraw", "pW3kRz9Hd" },
    { "PanelSaw.PanelCut.OpBoardImage.opb", "oB5nYc7Jq" }, { "PanelSaw.PanelCut.OpBoardDraw.PanelColor", "cK2mXs4Vb" },
    { "PanelSaw.PanelCut.OpBoardDraw.GetTargetBoardShowCodeEvent", "eG6hTf1Np" } };
  foreach (var t in m.GetTypes()) foreach (var f in t.Fields) { string y; if (r.TryGetValue(t.FullName + "." + f.Name, out y)) { Console.WriteLine("  " + t.Name + "." + f.Name + " -> " + y); f.Name = y; n++; } }
  asm.Write(a[1]); Console.WriteLine(n + " ta maydon chalkashtirildi"); return n == 5 ? 0 : 1; } }
