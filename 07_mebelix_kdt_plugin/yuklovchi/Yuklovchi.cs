// MebeliX yuklovchisi (MebeliX mulki). KDT jarayonida 0_MebelixBoot.dll ishga tushiradi.
//
// KDT ning hech bir fayli o'zgartirilmaydi va hech biri o'qib-yozilmaydi: faqat o'zimizning plugin\MebeliX\ papkamiz.
// Vazifa: KDT xotirasidagi (qadoqlangan exe ichidan yuklangan) PanelSaw.Base TURLARINI topish, o'zimizning plaginni shu
// turlarga bog'lash (plagin PanelSaw.Base ga Culture=uz bilan havola qiladi — diskdagi nusxa probing'da topilmaydi va
// AssemblyResolve faqat SHU so'rovga KDT turlari turgan assemblyni beradi) va KDT ning ProcessCallbackManager._callback
// maydoniga plaginni qo'yish — KDT o'z hodisalarini (list/polosa/detal/holat) plaginga beradi.
//
// 0.3 (2026-12-17, stanok): haqiqiy KDT 3.0.2.2 da "PanelSaw.Base" nomli assembly YO'Q — PanelSaw.* turlari qadoqlangan
// asosiy assembly ichida (stanok ETW: faqat "MachineryClientElectronicSaw 3.0.2.2" va "_"; KDT xato izlarida
// "PanelSaw.Base.XMLHelper.UpdateNode" — ochiq nomlar saqlangan, ichki nomlar chalkashtirilgan). Shuning uchun turlar
// assembly NOMI bo'yicha emas, TUR nomi bo'yicha qidiriladi; xususiy maydon nomlariga tayanilmaydi (tur bo'yicha).
//
// Xavfsizlik:
//  * KDT klasslarining static konstruktorlarini ishga tushirmaydi: static maydon faqat (a) turi ProcessCallbackManager bo'lsa
//    yoki (b) klassning static konstruktori bo'lmasa o'qiladi. Xossa (property) va metod chaqirilmaydi — faqat maydonlar.
//  * _callback da boshqa (begona) plagin bo'lsa — tegilmaydi.
//  * Har qanday xato faqat jurnalga yoziladi; KDT ga hech narsa chiqmaydi.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("MebeliX yuklovchi — KDT uchun")]
[assembly: AssemblyDescription("MebeliX qo'shimchasini KDT jarayonida ishga tushiradi. KDT fayllari o'zgartirilmaydi.")]
[assembly: AssemblyCompany("MebeliX")]
[assembly: AssemblyProduct("MebeliX qo'shimcha")]
[assembly: AssemblyCopyright("MebeliX")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]

namespace Mebelix.Yuklovchi
{
    public static class Kirish
    {
        public const string Versiya = "0.3.0";
        const string BELGI = "uz";       // plagindagi PanelSaw.Base havolasining culture qismi (build.cmd shuni yozadi)
        const BindingFlags MAYDON_I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        const BindingFlags MAYDON_S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        static int boshlandi;
        static string papka, jurnalFayl;
        static readonly object jurnalQulf = new object();
        static Assembly psBase;
        static Type ipcTur, pcmTur;
        static FieldInfo fCallback;
        static object pcm, plagin;
        static bool halYozildi, begonaYozildi;

        /// <summary>Plagin yaratildi (va PCM topilgan bo'lsa — ulandi). Sinov stendi kutadi.</summary>
        public static readonly ManualResetEvent Tayyor = new ManualResetEvent(false);
        public static string Natija = "";

        /// <summary>0_MebelixBoot.dll chaqiradi. Darhol qaytadi — ish alohida fon oqimida.</summary>
        public static void Boshla()
        {
            if (Interlocked.Exchange(ref boshlandi, 1) != 0) return;
            try
            {
                papka = Path.GetDirectoryName(typeof(Kirish).Assembly.Location);
                string jp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log", "MebeliX");
                Directory.CreateDirectory(jp);
                jurnalFayl = Path.Combine(jp, "yuklovchi_" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
            }
            catch { }
            var t = new Thread(Ishla) { IsBackground = true, Name = "MebeliX-Yuklovchi" };
            t.Start();
        }

        static void Ishla()
        {
            try
            {
                Yoz("Yuklovchi " + Versiya + " boshlandi. Papka: " + papka + "; jarayon: " + System.Diagnostics.Process.GetCurrentProcess().ProcessName);

                // 1. KDT xotirasidagi PanelSaw.Base turlari (alohida assembly yoki qadoqlangan asosiy assembly ichida)
                for (int i = 0; psBase == null && i < 120; i++) { psBase = KdtBaseTop(i == 0 || i == 119); if (psBase == null) Thread.Sleep(1000); }
                if (psBase == null)
                {
                    TurDiagnostika();
                    Tugat("XATO: KDT xotirasida PanelSaw.Base.ProcessCallbackManager / IProcessCallback turlari topilmadi — plagin yuklanmaydi");
                    return;
                }
                ipcTur = psBase.GetType("PanelSaw.Base.IProcessCallback");
                pcmTur = psBase.GetType("PanelSaw.Base.ProcessCallbackManager");
                if (ipcTur == null || pcmTur == null) { Tugat("XATO: PanelSaw.Base da IProcessCallback/ProcessCallbackManager yo'q"); return; }
                Yoz("KDT turlari: " + psBase.FullName + " Location='" + Joy(psBase) + "'\r\n" + Korinish());
                fCallback = pcmTur.GetField("_callback", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fCallback == null || fCallback.FieldType != ipcTur)       // chalkashtirilgan nom — tur bo'yicha
                {
                    var fs = pcmTur.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => f.FieldType == ipcTur).ToArray();
                    fCallback = fs.Length == 1 ? fs[0] : null;
                    if (fs.Length != 1) { Tugat("XATO: ProcessCallbackManager da IProcessCallback turidagi maydon " + fs.Length + " ta (1 ta kutilgan)"); return; }
                    Yoz("_callback maydoni tur bo'yicha topildi: " + fCallback.Name);
                }
                AppDomain.CurrentDomain.AssemblyResolve += Hal;
                Yoz("AssemblyResolve qo'yildi (faqat «PanelSaw.Base, Culture=" + BELGI + "» so'roviga -> " + psBase.GetName().Name + ")");

                // 2. KDT ning ProcessCallbackManager obyekti (60 s kutiladi)
                var chegara = DateTime.Now.AddSeconds(60);
                while (pcm == null && DateTime.Now < chegara) { pcm = PcmTop(false); if (pcm == null) Thread.Sleep(2000); }
                if (pcm == null)
                {
                    PcmTop(true);   // diagnostika jurnalga
                    Yoz("PCM 60 s ichida topilmadi — plagin KDT hodisalarisiz ishga tushadi (oyna, ranglar, rele ekrandagi qiymat bilan); qidiruv fonda davom etadi");
                }

                // 3. Plagin
                plagin = PlaginYarat();
                if (plagin == null) { Tugat("XATO: plagin yaratilmadi"); return; }
                if (pcm != null) Ula(pcm);
                Natija = pcm != null ? "ULANDI" : "HODISALARSIZ";
                Tayyor.Set();

                // 4. Kuzatuv: _callback bo'shab qolsa yoki KDT yangi PCM yaratsa — qayta ulash
                for (int n = 1; ; n++)
                {
                    Thread.Sleep(10000);
                    try
                    {
                        if (pcm != null && !begonaYozildi && !ReferenceEquals(fCallback.GetValue(pcm), plagin)) { Yoz("_callback o'zgargan — qayta ulanadi"); Ula(pcm); }
                        if (pcm == null ? n % 3 == 0 : n % 12 == 0)
                        {
                            var yangi = PcmTop(false);
                            if (yangi != null && !ReferenceEquals(yangi, pcm)) { pcm = yangi; Ula(pcm); }
                        }
                    }
                    catch (Exception x) { Yoz("Kuzatuv: " + x.Message); }
                }
            }
            catch (Exception x) { Tugat("XATO: " + x); }
        }

        static void Tugat(string s) { Yoz(s); Natija = s; Tayyor.Set(); }

        /// <summary>KDT da plagin yo'q: _callback null yoki KDT ning o'z bo'sh to'ldiruvchisi (ProcessCallbackManager+EmptyCallback).</summary>
        static bool Bosh(object cb) { return cb == null || (cb.GetType().Assembly == psBase && cb.GetType().DeclaringType == pcmTur); }

        /// <summary>KDT va MebeliX teng: _callback dagi KDT obyekti (bo'sh EmptyCallback yoki boshqa plagin) o'chirilmaydi —
        /// plaginning Oldingi maydoniga qo'yiladi va plagin har hodisani avval unga, keyin o'ziga beradi.</summary>
        static void Ula(object p)
        {
            try { UlaIchki(p); } catch (Exception x) { Yoz("Ulashda xato: " + x); }
        }

        static void UlaIchki(object p)
        {
            var joriy = fCallback.GetValue(p);
            if (ReferenceEquals(joriy, plagin)) return;
            var fOld = plagin.GetType().GetField("Oldingi");
            if (fOld != null && joriy != null && fOld.FieldType.IsInstanceOfType(joriy))
            {
                fOld.SetValue(plagin, joriy);
                Yoz("KDT ning _callback idagi obyekt saqlandi va hodisalar avval unga uzatiladi: " + joriy.GetType().FullName);
            }
            else if (!Bosh(joriy))
            {
                // eski plagin (Oldingi maydonisiz) begona plaginni o'chirib yubormasin
                if (!begonaYozildi) { begonaYozildi = true; Yoz("KDT da boshqa plagin faol (" + joriy.GetType().FullName + "), plaginda Oldingi yo'q — tegilmadi"); }
                return;
            }
            fCallback.SetValue(p, plagin);
            var fp = pcmTur.GetField("_pluginDir", BindingFlags.Instance | BindingFlags.NonPublic);
            Yoz("MUVAFFAQIYAT: KDT hodisalari MebeliX plaginiga ulandi (_pluginDir = " + (fp != null ? fp.GetValue(p) : "?") + ")");
        }

        // ------------------------------------------------------------------ PanelSaw.Base turlari
        static string Joy(Assembly a) { try { return a.IsDynamic ? "dynamic" : a.Location; } catch { return "?"; } }

        static readonly string[] PlaginTurlari = { "IProcessCallback", "ProcessCallbackManager", "BoardInfo", "CompleteBoard", "MachineStatus", "MiddleBoard", "ProcessInfo", "TargetBoard" };

        /// <summary>Plagin ishlatadigan PanelSaw.Base turlari bormi va ochiqmi (internal tur plaginda TypeLoadException beradi).</summary>
        static string Korinish()
        {
            var sb = new StringBuilder("  plagin turlari:");
            bool yopiq = false;
            foreach (var n in PlaginTurlari)
            {
                Type t = null; try { t = psBase.GetType("PanelSaw.Base." + n, false); } catch { }
                sb.Append(" " + n + (t == null ? "=YO'Q" : t.IsPublic ? "" : "=INTERNAL"));
                if (t == null || !t.IsPublic) yopiq = true;
            }
            if (yopiq) sb.Append("\r\n  OGOHLANTIRISH: yuqoridagi YO'Q/INTERNAL turlar bilan plagin turi yuklanmasligi mumkin (jurnalda «yuklash xatosi» ni qarang)");
            return sb.ToString();
        }

        /// <summary>KDT ishlatadigan PanelSaw.Base turlari turgan assembly. Nomi muhim emas (qadoqlangan exe ichida bo'lishi mumkin).
        /// KDT papkasidagi diskdagi PanelSaw.Base.dll (masalan eski plagin probing'da yuklagan) — KDT niki EMAS, olinmaydi.</summary>
        static Assembly KdtBaseTop(bool yoz)
        {
            Assembly topildi = null; var sb = new StringBuilder();
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (Freymvork(a)) continue;
                string nom; try { nom = a.GetName().Name; } catch { continue; }
                Type pcmT, ipcT;
                try { pcmT = a.GetType("PanelSaw.Base.ProcessCallbackManager", false); ipcT = a.GetType("PanelSaw.Base.IProcessCallback", false); }
                catch (Exception x) { if (yoz) sb.Append("  " + nom + ": tur qidirishda xato " + x.GetType().Name + "\r\n"); continue; }
                if (pcmT == null || ipcT == null) continue;
                string joy = Joy(a);
                bool disk = nom == "PanelSaw.Base" && !string.IsNullOrEmpty(joy) && joy != "dynamic";
                sb.Append("  " + a.FullName + " Location='" + joy + "'" + (disk ? "  (diskdagi nusxa — KDT ishlatmaydi, olinmaydi)" : "") + "\r\n");
                if (disk) continue;
                if (topildi == null || (!string.IsNullOrEmpty(Joy(topildi)) && string.IsNullOrEmpty(joy))) topildi = a;   // xotiradagisi afzal
            }
            if (yoz || topildi != null) Yoz("PanelSaw.Base.ProcessCallbackManager turi bor assemblylar:\r\n" + (sb.Length > 0 ? sb.ToString() : "  (hali yo'q)\r\n"));
            return topildi;
        }

        /// <summary>Turlar topilmasa — ofis uchun: har KDT assemblysi, turlar soni, PanelSaw.* nomlar fazosi, *Callback* turlari va
        /// KDT hodisa metodlari (OnFinishedProductCut / NotifyFinishedProductCut) bor turlar. Faqat o'qish, hech narsa chaqirilmaydi.</summary>
        static void TurDiagnostika()
        {
            var sb = new StringBuilder("DIAGNOSTIKA (turlar topilmadi):\r\n");
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (Freymvork(a) || sb.Length > 60000) continue;
                    var turlar = Turlar(a).ToList();
                    var ps = turlar.Where(t => (t.Namespace ?? "").StartsWith("PanelSaw")).GroupBy(t => t.Namespace).Select(g => g.Key + "=" + g.Count());
                    sb.Append("  " + a.FullName + " Location='" + Joy(a) + "' turlar=" + turlar.Count + " PanelSaw: " + string.Join(", ", ps) + "\r\n");
                    int k = 0;
                    foreach (var t in turlar)
                    {
                        bool cb = t.Name.IndexOf("Callback", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool hodisa = false;
                        try { hodisa = t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Any(m => m.Name == "OnFinishedProductCut" || m.Name == "NotifyFinishedProductCut"); } catch { }
                        if ((cb || hodisa) && k++ < 40)
                            sb.Append("    tur " + t.FullName + " public=" + t.IsPublic + " visible=" + t.IsVisible + " interface=" + t.IsInterface + (hodisa ? " [KDT hodisa metodlari]" : "") + "\r\n");
                    }
                }
                catch (Exception x) { sb.Append("  (xato: " + x.Message + ")\r\n"); }
            }
            Yoz(sb.ToString());
        }

        static Assembly Hal(object s, ResolveEventArgs e)
        {
            try
            {
                var n = new AssemblyName(e.Name);
                if (n.Name == "PanelSaw.Base" && n.CultureName == BELGI && psBase != null)
                {
                    if (!halYozildi) { halYozildi = true; Yoz("AssemblyResolve: «" + e.Name + "» -> KDT xotirasidagi " + psBase.FullName); }
                    return psBase;
                }
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ Plagin
        static object PlaginYarat()
        {
            string yol = Path.Combine(papka, "Mebelix.KdtQoshimcha.dll");
            if (!File.Exists(yol)) { Yoz("XATO: " + yol + " yo'q"); return null; }
            var asm = Assembly.LoadFrom(yol);
            if (!string.Equals(Path.GetFullPath(asm.Location), Path.GetFullPath(yol), StringComparison.OrdinalIgnoreCase))
            {
                // nomi bir xil eski plagin (masalan plugin\ dagi V1) KDT tomonidan avval yuklangan — LoadFrom o'shani qaytaradi
                Yoz("XATO: jarayonda eski " + asm.FullName + " allaqachon yuklangan (" + asm.Location + "). Uni plugin\\ papkasidan olib tashlang.");
                return null;
            }
            var hav = asm.GetReferencedAssemblies().FirstOrDefault(r => r.Name == "PanelSaw.Base");
            Yoz("Plagin: " + asm.FullName + "; havola: " + (hav != null ? hav.FullName : "yo'q"));
            if (hav != null && hav.CultureName != BELGI) Yoz("OGOHLANTIRISH: havola Culture=" + BELGI + " emas — plagin diskdagi PanelSaw.Base ga bog'lanadi (build.cmd ni tekshiring)");
            Type[] turlar;
            try { turlar = asm.GetTypes(); }
            catch (ReflectionTypeLoadException x)
            {
                foreach (var le in x.LoaderExceptions.Where(l => l != null).Take(5)) Yoz("  yuklash xatosi: " + le.Message);
                turlar = x.Types.Where(t => t != null).ToArray();
            }
            var tur = turlar.FirstOrDefault(t => t.IsClass && !t.IsAbstract && ipcTur.IsAssignableFrom(t));
            if (tur == null)
            {
                foreach (var t in turlar)
                    foreach (var i in t.GetInterfaces().Where(i => i.Name == "IProcessCallback"))
                        Yoz("  " + t.FullName + " -> IProcessCallback dan: " + i.Assembly.FullName + " Location='" + i.Assembly.Location + "' (KDT niki emas)");
                Yoz("XATO: plaginda KDT ning IProcessCallback ini amalga oshirgan tur yo'q");
                return null;
            }
            var obj = Activator.CreateInstance(tur);
            Yoz("Plagin yaratildi: " + tur.FullName);
            return obj;
        }

        // ------------------------------------------------------------------ ProcessCallbackManager qidiruvi
        /// <summary>.NET freymvorki va o'zimizning (Mebelix*) assemblylar — ularning ichi qidirilmaydi.</summary>
        static bool Freymvork(Assembly a)
        {
            string n; try { n = a.GetName().Name; } catch { return true; }
            if (n == "mscorlib" || n == "System" || n == "Accessibility" || n == "WindowsBase" || n == "PresentationCore" || n == "PresentationFramework") return true;
            return n.StartsWith("System.") || n.StartsWith("Microsoft.") || n.StartsWith("Mono.") || n.StartsWith("UIAutomation") || n.StartsWith("PresentationFramework.") || n.StartsWith("Mebelix");
        }

        static string oxirgiTopilgan;
        static void Topildi(string yol) { if (yol != oxirgiTopilgan) { oxirgiTopilgan = yol; Yoz("PCM topildi: " + yol); } }

        /// <summary>Static maydonlari ko'riladigan assemblylar: KDT qadoqlovchisi xotiraga yuklaganlar va PanelSaw.* / MachineryClient.*.</summary>
        static List<Assembly> KdtYadrosi()
        {
            var r = new List<Assembly>();
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (a.IsDynamic || Freymvork(a)) continue;
                    string n = a.GetName().Name;
                    if (a == psBase || string.IsNullOrEmpty(a.Location) || n.StartsWith("PanelSaw") || n.StartsWith("MachineryClient")) r.Add(a);
                }
                catch { }
            }
            return r;
        }

        static IEnumerable<Type> Turlar(Assembly a)
        {
            try { return a.GetTypes(); }
            catch (ReflectionTypeLoadException x) { return x.Types.Where(t => t != null); }
            catch { return new Type[0]; }
        }

        static bool Kolleksiya(Type t)
        {
            string ns = t.Namespace ?? "";
            return ns == "System.Collections" || ns == "System.Collections.Generic" || ns == "System.Collections.Concurrent" || ns == "System.Collections.ObjectModel";
        }

        static bool Kuzatiladi(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t.IsPointer || t == typeof(string)) return false;
            if (t.IsArray) return !t.GetElementType().IsPrimitive && t.GetElementType() != typeof(string);
            if (Kolleksiya(t)) return true;
            return !Freymvork(t.Assembly);
        }

        static object PcmTop(bool diagnostika)
        {
            var navbat = new Queue<object[]>();             // {obyekt, chuqurlik, yo'l}
            var diag = new StringBuilder();
            int statik = 0;
            foreach (var a in KdtYadrosi())
                foreach (var t in Turlar(a))
                {
                    if (t.ContainsGenericParameters) continue;
                    FieldInfo[] fs; try { fs = t.GetFields(MAYDON_S); } catch { continue; }
                    foreach (var f in fs)
                    {
                        if (f.IsLiteral) continue;
                        try
                        {
                            if (pcmTur.IsAssignableFrom(f.FieldType))
                            {
                                var v = f.GetValue(null);
                                if (v != null) { Topildi("static " + t.FullName + "." + f.Name); return v; }
                                continue;
                            }
                            if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType == typeof(string)) continue;
                            if (t.TypeInitializer == null) { var v = f.GetValue(null); if (v != null && Kuzatiladi(v.GetType())) { navbat.Enqueue(new object[] { v, 0, t.FullName + "." + f.Name }); statik++; } }
                            else if (diagnostika && !Freymvork(f.FieldType.Assembly) && diag.Length < 20000)
                                diag.Append("  o'qilmadi (static konstruktorli klass): " + t.FullName + "." + f.Name + " : " + f.FieldType.FullName + "\r\n");
                        }
                        catch { }
                    }
                }
            var formalar = new StringBuilder();
            try
            {
                var of = Application.OpenForms;
                for (int i = 0; i < of.Count; i++) { var fm = of[i]; navbat.Enqueue(new object[] { fm, 0, "OpenForms[" + fm.Name + "]" }); formalar.Append("  forma: " + fm.Name + " : " + fm.GetType().FullName + "\r\n"); }
            }
            catch (Exception x) { formalar.Append("  OpenForms o'qilmadi: " + x.Message + "\r\n"); }

            var korildi = new HashSet<object>(new Teng());
            int tugun = 0;
            while (navbat.Count > 0 && tugun < 200000)
            {
                var q = navbat.Dequeue(); object o = q[0]; int d = (int)q[1]; string yol = (string)q[2];
                if (o == null || !korildi.Add(o)) continue;
                tugun++;
                if (pcmTur.IsInstanceOfType(o)) { Topildi(yol); return o; }
                if (d >= 10) continue;
                var arr = o as Array;
                if (arr != null)
                {
                    if (arr.Rank != 1) continue;
                    int k = 0;
                    foreach (var x in arr) { if (x != null && Kuzatiladi(x.GetType())) navbat.Enqueue(new object[] { x, d + 1, yol + "[" + k + "]" }); if (++k >= 10000) break; }
                    continue;
                }
                for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    if (!Kolleksiya(t) && Freymvork(t.Assembly)) continue;      // freymvork klasslari ichiga kirilmaydi (Control va h.k.)
                    FieldInfo[] fs; try { fs = t.GetFields(MAYDON_I); } catch { continue; }
                    foreach (var f in fs)
                    {
                        if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsPointer || f.FieldType == typeof(string)) continue;
                        object v; try { v = f.GetValue(o); } catch { continue; }
                        if (v != null && Kuzatiladi(v.GetType())) navbat.Enqueue(new object[] { v, d + 1, yol + "." + f.Name });
                    }
                }
            }
            if (diagnostika)
                Yoz("PCM topilmadi. Ko'rilgan obyektlar: " + tugun + ", static ildizlar: " + statik + "\r\n" + formalar +
                    "  KDT yadrosi: " + string.Join(", ", KdtYadrosi().Select(a => a.GetName().Name)) + "\r\n" + diag);
            return null;
        }

        sealed class Teng : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }

        // ------------------------------------------------------------------ jurnal: <KDT>\Log\MebeliX\yuklovchi_<sana>.log
        public static void Yoz(string s)
        {
            try
            {
                lock (jurnalQulf)
                {
                    if (jurnalFayl == null) return;
                    File.AppendAllText(jurnalFayl, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n", new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }
}
