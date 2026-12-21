// MebeliX: faqat O'ZIMIZNING plagin DLL imizdagi PanelSaw.Base havolasining culture qismini o'zgartiradi.
// KDT fayllariga tegilmaydi. Maqsad: plagin diskdagi PanelSaw.Base.dll ga emas, KDT ishlatayotgan
// (xotiradagi) PanelSaw.Base ga AssemblyResolve orqali bog'lansin. Foydalanish: HavolaQayta.exe kirish.dll chiqish.dll [culture]
using System; using System.Linq; using Mono.Cecil;
class P { static int Main(string[] a) {
  var m = ModuleDefinition.ReadModule(a[0]); string c = a.Length > 2 ? a[2] : "uz"; int n = 0;
  foreach (var r in m.AssemblyReferences.Where(x => x.Name == "PanelSaw.Base")) { Console.WriteLine(r.FullName + " -> culture=" + c); r.Culture = c; n++; }
  m.Write(a[1]); return n > 0 ? 0 : 1; } }
