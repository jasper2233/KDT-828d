// Stend: KDT yuklovchisi (ProcessCallbackManager) "uz" havolali plaginni taniydimi.
// arg "resolver" -> KDT ga o'xshab, so'ralgan PanelSaw.Base ni allaqachon yuklangan nusxadan beradi (nomi bo'yicha).
using System; using System.IO; using System.Linq; using System.Reflection; using PanelSaw.Base;
class Y { static void Main(string[] a) {
  bool res = a.Length > 0 && a[0] == "resolver";
  if (res) AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
    var n = new AssemblyName(e.Name).Name; Console.WriteLine("AssemblyResolve: " + e.Name);
    return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == n); };
  var baza = AppDomain.CurrentDomain.BaseDirectory;
  var mgr = new ProcessCallbackManager(Path.Combine(baza, "plugin_uz"));
  mgr.LoadPlugins();
  var cb = typeof(ProcessCallbackManager).GetField("_callback", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(mgr);
  Console.WriteLine("resolver=" + res + "  _callback = " + (cb == null ? "NULL (topilmadi)" : cb.GetType().FullName));
  Console.WriteLine("PanelSaw.Base nusxalari: " + AppDomain.CurrentDomain.GetAssemblies().Count(x => x.GetName().Name == "PanelSaw.Base"));
} }
