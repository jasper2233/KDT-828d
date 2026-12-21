using System; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
class P {
  static bool Mos(Instruction i, string nom) {
    var mr = i.Operand as MethodReference; var fr = i.Operand as FieldReference;
    if ((i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && mr != null && mr.Name == nom) return true;
    return i.OpCode == OpCodes.Stfld && fr != null && fr.Name == nom;
  }
  static void Main(string[] a) {
    string nom = a[a.Length-1];
    foreach (var f in a.Take(a.Length-1)) {
      ModuleDefinition m; try { m = ModuleDefinition.ReadModule(f); } catch { continue; }
      foreach (var t in m.GetTypes()) foreach (var me in t.Methods) {
        if (!me.HasBody) continue; Mono.Collections.Generic.Collection<Instruction> ins0; try { ins0 = me.Body.Instructions; } catch { continue; }
        var ins = ins0;
        if (!ins.Any(i => Mos(i, nom))) continue;
        Console.WriteLine("==== " + System.IO.Path.GetFileName(f) + " " + t.FullName + "::" + me.Name + " (" + ins.Count + " ins)");
        foreach (var i in ins) {
          string op = i.Operand is Instruction ? "IL_" + ((Instruction)i.Operand).Offset.ToString("x4")
            : i.Operand is MethodReference ? ((MethodReference)i.Operand).DeclaringType.Name + "::" + ((MethodReference)i.Operand).Name
            : i.Operand is FieldReference ? ((FieldReference)i.Operand).DeclaringType.Name + "::" + ((FieldReference)i.Operand).Name
            : i.Operand == null ? "" : i.Operand.ToString();
          Console.WriteLine("  IL_" + i.Offset.ToString("x4") + " " + i.OpCode + " " + op);
        }
      }
    }
  }
}
