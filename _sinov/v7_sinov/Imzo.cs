// Savol: .NET Framework AssemblyResolve «PanelSaw.Base, Culture=uz, PublicKeyToken=null» so'roviga BOSHQA nomli va
// IMZOLANGAN (KDT exe kabi) assemblyni qabul qiladimi va plagin turi undagi IProcessCallback ni amalga oshiradimi?
using System; using System.IO; using System.Linq; using System.Reflection;
class I { static int Main(string[] a) {
  var mem = Assembly.Load(File.ReadAllBytes(a[0]));
  Console.WriteLine("xotirada: " + mem.FullName + " Location='" + mem.Location + "'");
  AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var n = new AssemblyName(e.Name); Console.WriteLine("  resolve: " + e.Name); return n.Name == "PanelSaw.Base" && n.CultureName == "uz" ? mem : null; };
  var pl = Assembly.LoadFrom(a[1]);
  Type[] ts; try { ts = pl.GetTypes(); } catch (ReflectionTypeLoadException x) { foreach (var l in x.LoaderExceptions.Take(3)) Console.WriteLine("  YUKLASH XATOSI: " + l.Message); ts = x.Types.Where(t => t != null).ToArray(); }
  var ipc = mem.GetType("PanelSaw.Base.IProcessCallback");
  var t1 = ts.FirstOrDefault(t => t.IsClass && !t.IsAbstract && ipc.IsAssignableFrom(t));
  Console.WriteLine("plagin turi: " + (t1 == null ? "TOPILMADI" : t1.FullName + " ; interfeys assemblysi: " + t1.GetInterfaces().First(i => i.Name == "IProcessCallback").Assembly.FullName));
  if (t1 != null) { var map = t1.GetInterfaceMap(ipc); Console.WriteLine("interfeys xaritasi: " + map.TargetMethods.Length + " metod, masalan " + map.TargetMethods[0].Name); }
  return t1 == null ? 1 : 0; } }
