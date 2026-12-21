// Stend uchun: KDT ning PanelSaw.Base.dll NUSXASIDAN (scratch'da) "qadoqlangan exe" taqlidi — turlar boshqa nomli, imzolangan
// assembly ichida, xususiy maydon nomlari chalkashtirilgan. Stanokdagi KDT fayllariga aloqasi yo'q.
using System; using System.Linq; using System.Reflection; using System.Security.Cryptography; using Mono.Cecil;
class B { static int Main(string[] a) {
  var asm = AssemblyDefinition.ReadAssembly(a[0]);
  asm.Name.Name = "KdtBirlashgan"; asm.Name.Version = new Version(3, 0, 2, 2); asm.MainModule.Name = "KdtBirlashgan.dll";
  var pcm = asm.MainModule.GetType("PanelSaw.Base.ProcessCallbackManager");
  foreach (var f in pcm.Fields) { if (f.Name == "_callback") f.Name = "WClVkSnL3GJHqxpcbpK8"; else if (f.Name == "_pluginDir") f.Name = "QnHXffFssIlX2oF1MtnK"; }
  foreach (var n in pcm.NestedTypes) if (n.Name == "EmptyCallback") n.Name = "hU1sRjDWlJ";
  if (a[2] == "ichki") { var ipc = asm.MainModule.GetType("PanelSaw.Base.IProcessCallback"); ipc.Attributes = (ipc.Attributes & ~Mono.Cecil.TypeAttributes.VisibilityMask) | Mono.Cecil.TypeAttributes.NotPublic; }
  var rsa = new RSACryptoServiceProvider(1024); bool imzo = a.Length > 3 && a[3] == "imzoli";
  asm.Write(a[1], imzo ? new WriterParameters { StrongNameKeyPair = new StrongNameKeyPair(rsa.ExportCspBlob(true)) } : new WriterParameters());
  var t = System.Reflection.Assembly.ReflectionOnlyLoadFrom(a[1]);
  Console.WriteLine(a[2] + ": " + t.FullName + "  IProcessCallback public=" + t.GetType("PanelSaw.Base.IProcessCallback").IsPublic + "  PCM maydonlari: " + string.Join(",", t.GetType("PanelSaw.Base.ProcessCallbackManager").GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => f.Name)));
  return 0; } }
