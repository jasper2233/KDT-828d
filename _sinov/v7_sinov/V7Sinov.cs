// V7 stendi — stanok holatini taqlid qiladi (KDT asosiy dasturi ishga tushirilmaydi, KDT fayllari o'zgartirilmaydi —
// faqat vaqtinchalik nusxalar bilan, alohida AppDomain da):
//   * KDT papkasida diskdagi PanelSaw.Base.dll TURADI (stanokdagidek);
//   * PanelSaw.Base yana xotiradan ham yuklanadi (KDT qadoqlovchisi kabi, Assembly.Load(byte[]), Location bo'sh);
//   * KDT ning HAQIQIY ProcessCallbackManager kodi ishlatiladi (LoadPlugins, Notify*), PCM KDT oynasining maydonida turadi.
// Rejimlar:
//   v6_asl  — V6 boot mantig'i, PanelSaw.Base.dll nomi o'zgartirilmagan (foydalanuvchi talabi: KDT ga tegilmaydi)
//   v6_nom  — V6 boot mantig'i, PanelSaw.Base.dll -> .mebelix (fleshkadagi URNATISH.md bo'yicha)
//   v7      — yangi: plugin\MebeliX\ (Culture=uz havolali plagin + Mebelix.Yuklovchi), KDT papkasi o'zgarmagan
//   v7_eski — v7 + plugin\ da stanokda hozir qolgan eski fayllar (V1 plagin, V4 boot)
//   v7_boot — v7 + GitHub Actions da yig'ilgan plugin\0_MebelixBoot.dll (bin\0_MebelixBoot.dll). Stend exe'si KDT papkasi
//             nusxasiga MachineryClientElectronicSaw.exe nomi bilan ko'chirilib, ALOHIDA jarayonda (asosiy AppDomain da)
//             ishga tushadi: KDT ning LoadPlugins boot DLL ni yuklaydi, plaginni boot DLL ning o'zi ulaydi (stend qo'lda emas)
//   v7_birlashgan       — haqiqiy KDT 3.0.2.2 holati (stanok 17.12): "PanelSaw.Base" nomli assembly YO'Q, turlar boshqa nomli
//                         imzolangan assembly ichida (ish\_birlashgan\ochiq.dll), _callback nomi chalkashtirilgan
//   v7_birlashgan_ichki — o'sha, lekin IProcessCallback internal (plagin ulanolmaydi — aniq xato, KDT ishlashda davom etadi)
//   v7_boot_birlashgan  — v7_boot + birlashgan (boot DLL -> yuklovchi -> plagin, alohida jarayonda)
// Foydalanish: V7Sinov.exe <KDT dll nusxalari papkasi> <bin papka (07_mebelix_kdt_plugin\bin)> <ish papkasi> [rejim...]
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public class SinovOyna : Form
{
    public object kdtBoshqaruvchi;           // KDT o'z oynasida PCM ni shunday saqlaydi deb faraz (qidiruv uni topishi kerak)
}

// KDT ning o'z plaginini taqlid qiladi: KDT xotirasidagi IProcessCallback ni amalga oshiruvchi haqiqiy tur
// (Reflection.Emit), har chaqiruvni sanaydi.
public static class KdtCallbackTaqlidi
{
    public static int Soni; public static string Oxirgi = "";
    public static void Qayd(string nom) { Interlocked.Increment(ref Soni); Oxirgi = nom; }

    public static object Yarat(Type ipc)
    {
        var ab = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("KdtPlaginTaqlidi"), System.Reflection.Emit.AssemblyBuilderAccess.Run);
        var tb = ab.DefineDynamicModule("m").DefineType("KdtPlaginTaqlidi", TypeAttributes.Public | TypeAttributes.Class, typeof(object), new[] { ipc });
        foreach (var m in ipc.GetMethods())
        {
            var md = tb.DefineMethod(m.Name, MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
                m.ReturnType, m.GetParameters().Select(x => x.ParameterType).ToArray());
            var il = md.GetILGenerator();
            il.Emit(System.Reflection.Emit.OpCodes.Ldstr, m.Name);
            il.Emit(System.Reflection.Emit.OpCodes.Call, typeof(KdtCallbackTaqlidi).GetMethod("Qayd"));
            il.Emit(System.Reflection.Emit.OpCodes.Ret);
            tb.DefineMethodOverride(md, m);
        }
        return Activator.CreateInstance(tb.CreateType());
    }
}

public class Yuguruvchi : MarshalByRefObject
{
    StringBuilder sb = new StringBuilder();
    Thread ui;
    public static volatile string KdtImport = "";
    // KDT o'z log fayllarini ochiq ushlab yozadi — o'qish ulashilgan rejimda (stanokdagidek, KDT ni to'xtatmasdan)
    static string[] UlushOqi(string f)
    {
        using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(fs)) return r.ReadToEnd().Replace("\r\n", "\n").Split('\n').Where(x => x.Length > 0).ToArray();
    }
    void Y(string s) { sb.AppendLine(s); try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "stend_iz.txt"), DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); } catch { } }

    public string Ishla(string rejim, string kdt, string psBaseManba, string eskiPlagin)
    {
        try
        {
            var mem = Assembly.Load(File.ReadAllBytes(psBaseManba));
            Y("xotiradagi PanelSaw.Base: Location='" + mem.Location + "'");
            var pcmT = mem.GetType("PanelSaw.Base.ProcessCallbackManager");
            var pcm = Activator.CreateInstance(pcmT, Path.Combine(kdt, "plugin"));
            SinovOyna oyna = null; var tayyor = new ManualResetEvent(false);
            ui = new Thread(() =>
            {
                oyna = new SinovOyna { Name = rejim == "v7_ui" ? "OperationForm" : "SinovKdtOyna", ShowInTaskbar = false, Opacity = 0, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), kdtBoshqaruvchi = pcm };
                if (rejim == "v7_ui")
                {   // KDT oynasiga o'xshash: asboblar paneli va "Total sawing length" maydoni
                    var ts = new ToolStrip { Name = "kdtToolStrip" }; ts.Items.Add(new ToolStripButton("KDT tugmasi")); oyna.Controls.Add(ts);
                    oyna.Controls.Add(new TextBox { Name = "tbxAllCutLenght", Text = "100", Location = new Point(10, 40) });
                    // KDT «Открыть» (btnOpenOpFile) taqlidi: standart Windows fayl oynasi, tanlangan fayl yoziladi
                    var ochB = new Button { Name = "btnOpenOpFile", Text = "Open", Location = new Point(10, 70), Size = new Size(48, 48) };
                    ochB.Click += (o, e) =>
                    {
                        using (var d = new OpenFileDialog { Filter = "Saw|*.kdtsaw;*.xml;*.txt;*.saw;*.ptx;*.job;*.mcut", Title = "Открыть" })
                            KdtImport = d.ShowDialog(oyna) == DialogResult.OK ? d.FileName : "(Отмена)";
                    };
                    oyna.Controls.Add(ochB);
                }
                oyna.Shown += (o, e) => tayyor.Set(); Application.Run(oyna);
            });
            ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); tayyor.WaitOne(10000);

            pcmT.GetMethod("LoadPlugins").Invoke(pcm, null);                      // KDT ning o'z kodi
            var fCb = pcmT.GetField("_callback", BindingFlags.Instance | BindingFlags.NonPublic)
                   ?? pcmT.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).First(f => f.FieldType.Name == "IProcessCallback");   // chalkashtirilgan nom
            Y("KDT LoadPlugins dan keyin _callback = " + (fCb.GetValue(pcm) == null ? "null" : fCb.GetValue(pcm).GetType().FullName));

            if (rejim == "v7_kdtplagin")
            {
                fCb.SetValue(pcm, KdtCallbackTaqlidi.Yarat(mem.GetType("PanelSaw.Base.IProcessCallback")));
                Y("Sinov: _callback ga KDT plagini taqlidi qo'yildi (hodisalarni sanaydi)");
            }
            object cb = null;
            if (rejim.StartsWith("v6")) cb = V6Boot(mem, pcm, Path.Combine(kdt, "plugin", "Mebelix.KdtQoshimcha.dll"));
            else if (rejim == "v7_boot")
            {   // Yuklovchini 0_MebelixBoot.dll ning o'zi yuklashi kerak — stend faqat kutadi
                Assembly y = null; var t0 = DateTime.Now;
                while (y == null && (DateTime.Now - t0).TotalSeconds < 30)
                {
                    y = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Mebelix.Yuklovchi");
                    if (y == null) Thread.Sleep(200);
                }
                Y("Boot DLL yuklovchini yukladimi: " + (y == null ? "YO'Q (30 s)" : "HA, " + (DateTime.Now - t0).TotalSeconds.ToString("0.0") + " s da, " + y.Location));
                Y("Jarayondagi boot: " + string.Join(" | ", AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "0_MebelixBoot").Select(a => "'" + a.Location + "'")));
                if (y != null)
                {
                    var k = y.GetType("Mebelix.Yuklovchi.Kirish");
                    bool ok = ((ManualResetEvent)k.GetField("Tayyor").GetValue(null)).WaitOne(90000);
                    Y("Yuklovchi natijasi: " + (ok ? k.GetField("Natija").GetValue(null) : "90 s da tugamadi"));
                }
                cb = fCb.GetValue(pcm);
            }
            else
            {
                var y = Assembly.LoadFrom(Path.Combine(kdt, "plugin", "MebeliX", "Mebelix.Yuklovchi.dll"));   // 0_MebelixBoot.dll shuni qiladi
                var k = y.GetType("Mebelix.Yuklovchi.Kirish");
                k.GetMethod("Boshla").Invoke(null, null);
                bool ok = ((ManualResetEvent)k.GetField("Tayyor").GetValue(null)).WaitOne(90000);
                Y("Yuklovchi natijasi: " + (ok ? k.GetField("Natija").GetValue(null) : "90 s da tugamadi"));
                cb = fCb.GetValue(pcm);
            }

            Y("YAKUN: _callback = " + (cb == null ? "null" : cb.GetType().FullName + " [" + cb.GetType().Assembly.GetName().FullName + "]"));
            Y("Jarayondagi PanelSaw.Base / KdtBirlashgan: " + string.Join(" | ", AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "PanelSaw.Base" || a.GetName().Name == "KdtBirlashgan").Select(a => a.GetName().Name + " '" + a.Location + "'")));
            if (cb != null && ReferenceEquals(fCb.GetValue(pcm), cb))
            {
                var soz = cb.GetType().GetField("Soz");
                Y("Plagin sozlamasi (Soz): " + (soz != null && soz.GetValue(cb) != null ? "yuklangan" : "NULL — plagin ishlamaydi"));
                // KDT hodisasi — KDT ning o'z Notify kodi orqali (SafeExecute -> Task.Run -> _callback.OnStatusChanged)
                var ms = mem.GetType("PanelSaw.Base.MachineStatus");
                pcmT.GetMethod("NotifyStatusChanged").Invoke(pcm, new[] { Enum.Parse(ms, "Processing") });
                Thread.Sleep(1500);
                var h = cb.GetType().GetField("Holat");
                Y("KDT NotifyStatusChanged(Processing) -> MebeliX plagini Holat = '" + (h != null ? h.GetValue(cb) : "?") + "'");
                var old = cb.GetType().GetField("Oldingi");
                if (old != null) Y("Plagin.Oldingi (KDT obyekti) = " + (old.GetValue(cb) == null ? "null" : old.GetValue(cb).GetType().FullName));
                if (rejim == "v7_kdtplagin") Y("KDT plagini taqlidi oldi: " + KdtCallbackTaqlidi.Soni + " ta hodisa (oxirgisi " + KdtCallbackTaqlidi.Oxirgi + ")");
                if (rejim == "v7_mes") MesSinov(mem, pcmT, pcm, cb, kdt);
                if (rejim == "v7_ui") UiSinov(oyna, cb);
            }
            Y("(stend: oyna yopilmoqda)");
            try { oyna.BeginInvoke(new Action(() => oyna.Close())); } catch { }
            Y("(stend: UI oqimi " + (ui.Join(8000) ? "tugadi" : "8 s da TUGAMADI") + ")");
        }
        catch (Exception x) { Y("STEND XATOSI: " + x); }
        foreach (var f in Directory.GetFiles(Path.Combine(kdt, "Log"), "*.*", SearchOption.AllDirectories))
        {
            Y("--- " + f.Substring(kdt.Length));
            foreach (var q in UlushOqi(f)) Y("    " + q);
        }
        return sb.ToString();
    }

    // ---- MES qoidasi (egasi, 2026-12-17): kirmasdan kesish -> jurnal; kirish -> jurnal MES ga; kirgandan keyin -> skan
    void MesSinov(Assembly mem, Type pcmT, object pcm, object cb, string kdt)
    {
        string xml = Path.Combine(kdt, "B-1 LDSP.xml");
        File.WriteAllText(xml, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Root><panel1 mebelix_order=\"B-1\"><part type=\"1\" id=\"P1\" mebelix_label=\"114\"/><part type=\"1\" id=\"P2\" mebelix_label=\"115\"/></panel1></Root>");
        Func<string, Type> T = n => mem.GetType("PanelSaw.Base." + n);
        Action<object, string, object> F = (o, n, v) => o.GetType().GetField(n).SetValue(o, v);
        Func<string, System.Collections.IList> royxat = n => (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T(n)));
        var comp = Activator.CreateInstance(T("CompleteBoard"));
        F(comp, "fileName", xml); F(comp, "folderName", ""); F(comp, "material", "LDSP Oq"); F(comp, "thickness", 16f); F(comp, "length", 2800f); F(comp, "width", 2070f);
        F(comp, "fileHash", "abc123"); F(comp, "workGuid", "w1"); F(comp, "panelGuid", "p1"); F(comp, "noInFile", 1);
        var bi = Activator.CreateInstance(T("BoardInfo")); F(bi, "CompleteBoard", comp);
        var biL = royxat("BoardInfo"); biL.Add(bi);
        Func<string, float, float, object> tb = (id, l, w) => { var t = Activator.CreateInstance(T("TargetBoard")); F(t, "id", id); F(t, "length", l); F(t, "width", w); return t; };
        var tbL = royxat("TargetBoard"); tbL.Add(tb("P1", 700, 500)); tbL.Add(tb("P2", 450, 300));
        Action<string, object> N = (m, a) => pcmT.GetMethod(m).Invoke(pcm, new[] { a });       // KDT ning o'z Notify kodi
        var mes = cb.GetType().GetField("Mes").GetValue(cb); var hisob = cb.GetType().GetField("Hisob").GetValue(cb); var smena = cb.GetType().GetField("Smena").GetValue(cb);
        Func<int> ishNav = () => Convert.ToInt32(hisob.GetType().GetProperty("NavbatSoni").GetValue(hisob, null));
        Func<int> chekNav = () => (int)mes.GetType().GetProperty("NavbatSoni").GetValue(mes, null);
        Func<string> holat = () => "Mes.Faol=" + mes.GetType().GetField("Faol").GetValue(mes) + ", ish jurnali navbati=" + ishNav() + ", chek navbati=" + chekNav();
        Y("--- MES 1) arrachi MES ga KIRMAGAN, stanok kesadi (list + 2 detal)");
        N("NotifyLargeBoardStarted", biL); Thread.Sleep(700);
        N("NotifyFinishedProductCut", tbL); Thread.Sleep(700);
        N("NotifyLargeBoardFinished", biL); Thread.Sleep(700);
        Y("   " + holat());
        var x = hisob.GetType().GetMethod("MesSiz").Invoke(hisob, null);
        Y("   Kirish oynasidagi ogohlantirish: «" + x.GetType().GetMethod("Matn").Invoke(x, null) + "»");
        Thread.Sleep(6000);
        Y("   6 s kutildi (MES ga hech narsa ketmasligi kerak): " + holat());
        Y("--- MES 2) arrachi MES ga kiradi");
        bool ok = (bool)smena.GetType().GetMethod("Kirish").Invoke(smena, new object[] { "arrachi", "parol", null });
        Y("   Kirish: " + ok + "; " + holat());
        for (int i = 0; i < 40 && ishNav() > 0; i++) Thread.Sleep(500);
        Y("   MES ga yuborilgandan keyin: " + holat());
        Y("--- MES 3) MES yoqiq: yana detal P1 kesiladi (skan bo'lishi kerak)");
        var tb2 = royxat("TargetBoard"); tb2.Add(tb("P1", 700, 500));
        N("NotifyFinishedProductCut", tb2);
        for (int i = 0; i < 40; i++) { Thread.Sleep(500); if (i > 2 && ishNav() == 0 && chekNav() == 0) break; }
        Y("   " + holat());
        Y("--- MES 3b) MES yoqiq: BEGONA fayl (fleshka) detali — chek stanokda (MXKDT), arrachi ismi bilan");
        string xml2 = Path.Combine(kdt, "Fleshka stol.xml");
        File.WriteAllText(xml2, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Root><panel1><part type=\"1\" id=\"A1\"/></panel1></Root>");
        var comp2 = Activator.CreateInstance(T("CompleteBoard"));
        F(comp2, "fileName", xml2); F(comp2, "folderName", ""); F(comp2, "material", "LDSP Kronospan Dub Sonoma Svetliy"); F(comp2, "thickness", 16f); F(comp2, "length", 2800f); F(comp2, "width", 2070f);
        F(comp2, "fileHash", "def456"); F(comp2, "workGuid", "w2"); F(comp2, "panelGuid", "p2"); F(comp2, "noInFile", 1);
        var bi2 = Activator.CreateInstance(T("BoardInfo")); F(bi2, "CompleteBoard", comp2);
        var biL2 = royxat("BoardInfo"); biL2.Add(bi2);
        N("NotifyLargeBoardStarted", biL2); Thread.Sleep(700);
        var tb3 = royxat("TargetBoard"); tb3.Add(tb("A1", 2780, 600));
        N("NotifyFinishedProductCut", tb3); Thread.Sleep(700);
        N("NotifyLargeBoardFinished", biL2); Thread.Sleep(700);
        Y("--- MES 4b) MES ochiq paytda MES cheklari oldindan olinadi (kdt-cheklar-oldindan, sanasiz PNG)");
        Y("   ChekPnglar(B-1) = " + mes.GetType().GetMethod("ChekPnglar").Invoke(mes, new object[] { xml, "B-1" }) +
          "; PNG: " + string.Join(", ", Directory.GetFiles(Path.Combine(kdt, "plugin", "MebeliX", "malumot", "nusxa", "png")).Select(Path.GetFileName)));
        foreach (var qf in Directory.GetFiles(Path.Combine(kdt, "plugin", "MebeliX", "malumot", "nusxa"), "*.qoldiq.txt"))
            Y("   qoldiq keshi " + Path.GetFileName(qf) + ": " + string.Join(" || ", File.ReadAllLines(qf)).Replace("\t", " | "));
        Y("--- MES 5) yangi KDT seansi, arrachi KIRMAGAN: B-1 detallari — MES cheki (oldindan olingan) yoki MES maketi + nusxa QR'i (keshdan), tugasa MXKDT");
        mes.GetType().GetField("Faol").SetValue(mes, false);
        N("NotifyLargeBoardStarted", biL); Thread.Sleep(700);
        N("NotifyFinishedProductCut", tbL); Thread.Sleep(700);          // P1 (114) -> B-1_01_114_2, P2 (115) -> B-1_01_115_1
        var tb4 = royxat("TargetBoard"); tb4.Add(tb("P1", 700, 500));
        N("NotifyFinishedProductCut", tb4); Thread.Sleep(700);          // 114 ning nusxalari tugadi -> MXKDT
        N("NotifyLargeBoardFinished", biL); Thread.Sleep(2500);
        mes.GetType().GetField("Faol").SetValue(mes, true);
        string chP = Path.Combine(kdt, "cheklar");
        Y("   Chiqqan cheklar (" + chP + "):");
        if (Directory.Exists(chP))
            foreach (var f in Directory.GetFiles(chP, "*.png").OrderBy(f => f)) Y("     " + Path.GetFileName(f) + "  QR=" + File.ReadAllText(f + ".txt"));
        var chk = (System.Collections.IEnumerable)hisob.GetType().GetMethod("Cheklar").Invoke(hisob, new object[] { 31 });
        Y("   Hisob.Cheklar (qayta chiqarish oynasi): " + string.Join(" | ", chk.Cast<object>().Select(c => "№" + c.GetType().GetField("Seq").GetValue(c) + " " + c.GetType().GetField("Qr").GetValue(c) + (((bool)c.GetType().GetField("MesSiz").GetValue(c)) ? " MES SIZ" : "") + " " + c.GetType().GetField("Arrachi").GetValue(c))));
        var ishl = File.ReadAllLines(Path.Combine(kdt, "plugin", "MebeliX", "malumot", "nusxa", "ishlatilgan.txt"));
        Y("   Stanokda ishlatilgan MES nusxalari: " + string.Join(", ", ishl.Select(q => q.Split('\t')[1])));
        Y("--- MES 4) ishlar navbati: kirgach bugungi ishlar va fayllari stanokka yuklanadi");
        string ishP = Path.Combine(kdt, "plugin", "MebeliX", "ishlar");
        for (int i = 0; i < 30 && !Directory.Exists(Path.Combine(ishP, "B-7")); i++) Thread.Sleep(500);
        Thread.Sleep(1000);
        foreach (var f in Directory.GetFiles(ishP, "*", SearchOption.AllDirectories)) Y("   " + f.Substring(ishP.Length) + " (" + new FileInfo(f).Length + " B)");
        var ishlar = cb.GetType().GetField("Ishlar").GetValue(cb);
        foreach (var i in (System.Collections.IEnumerable)ishlar.GetType().GetMethod("Royxat").Invoke(ishlar, null))
        {
            Func<string, object> g = n => i.GetType().GetField(n).GetValue(i);
            Y("   navbat " + g("Navbat") + ": " + g("Mijoz") + " / " + g("Raqam") + " / " + g("Prioritet") + ", fayllar: " +
              string.Join(", ", ((System.Collections.IEnumerable)g("Fayllar")).Cast<object>().Select(f => f.GetType().GetField("Nom").GetValue(f) + (((bool)f.GetType().GetField("Yuklangan").GetValue(f)) ? " ✓" : " —"))));
        }
        Zanjir(Path.Combine(kdt, "plugin", "MebeliX", "malumot", "jurnal"));
    }

    // ---- KDT oynasi hech qachon qotmasligi: kirish oynasi modal emas, MES so'rovi (sekin) fon oqimida
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string nom);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    long Javob(Form f)      // KDT UI oqimi javob berish vaqti (ms)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ar = f.BeginInvoke(new Action(() => { }));
        return ar.AsyncWaitHandle.WaitOne(10000) ? sw.ElapsedMilliseconds : -1;
    }

    void UiSinov(SinovOyna kdt, object cb)
    {
        Func<string> formalar = () => (string)kdt.Invoke(new Func<string>(() => string.Join(" | ", Application.OpenForms.Cast<Form>().Select(f => f.Name + (f.Text.Length > 0 ? "«" + f.Text + "»" : "") + (f.Modal ? " [MODAL]" : "")))));
        Func<string> panel = () => (string)kdt.Invoke(new Func<string>(() => string.Join(" | ", kdt.Controls.OfType<ToolStrip>().First().Items.Cast<ToolStripItem>().Select(i => i.Text).Where(t => t.Length > 0))));
        var mes = cb.GetType().GetField("Mes").GetValue(cb);
        Func<bool> faol = () => (bool)mes.GetType().GetField("Faol").GetValue(mes);
        Thread.Sleep(9000);   // plagin KDT oynasini topadi (1.5 s) + kirish taklifi (4 s)
        Y("--- UI 1) KDT ochildi: asboblar paneli: " + panel());
        Y("   ochiq oynalar: " + formalar());
        Y("   KDT UI oqimi javobi: " + Javob(kdt) + " ms;  Mes.Faol=" + faol());
        // arrachi login/parolni kiritib «Kirish» ni bosadi — soxta MES 3 s kechikib javob beradi
        kdt.Invoke(new Action(() =>
        {
            var k = Application.OpenForms.Cast<Form>().First(f => f.Text.Contains("MES ga kirish"));
            var tb = k.Controls.OfType<TextBox>().ToList();
            tb[1].Text = "arrachi"; tb[2].Text = "parol";        // beyjik, login, parol
            k.Controls.OfType<Button>().First(b => b.Text == "Kirish").PerformClick();
        }));
        Thread.Sleep(800);
        Y("--- UI 2) «Kirish» bosildi, MES javob bermoqda (3 s): KDT UI oqimi javobi: " + Javob(kdt) + " ms;  Mes.Faol=" + faol());
        Thread.Sleep(4000);
        Y("--- UI 3) MES javob berdi: Mes.Faol=" + faol() + "; ochiq oynalar: " + formalar());
        Y("   asboblar paneli: " + panel());
        Y("   KDT UI oqimi javobi: " + Javob(kdt) + " ms");
        // yordamchi oynasi yopiladi -> ishlar navbati oynasi ochiladi
        kdt.Invoke(new Action(() => { var f = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Text.Contains("ordamchi")); if (f != null) f.Close(); }));
        Thread.Sleep(3000);
        Y("--- UI 4) ishlar navbati: ochiq oynalar: " + formalar());
        Y("   asboblar paneli: " + panel());
        string qatorlar = (string)kdt.Invoke(new Func<string>(() =>
        {
            var f = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Text.Contains("ishlar navbati"));
            if (f == null) return "(oyna yo'q)";
            var lv = f.Controls.OfType<ListView>().First();
            return string.Join(" || ", lv.Items.Cast<ListViewItem>().Select(it => string.Join(" | ", it.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(si => si.Text))));
        }));
        Y("   jadval: " + qatorlar);
        kdt.Invoke(new Action(() =>
        {
            var f = Application.OpenForms.Cast<Form>().First(x => x.Text.Contains("ishlar navbati"));
            var lv = f.Controls.OfType<ListView>().First(); lv.Items[0].Selected = true;
            f.Controls.OfType<Button>().First(b => b.Text == "KDT ga yuklash").PerformClick();
        }));
        // Plagin faqat faylni tanlaydi; «Открыть» ni OPERATOR bosadi (egasi 2026-12-17) — 3 s ichida plagin bosmasligi kerak
        IntPtr dlg = IntPtr.Zero;
        for (int i = 0; i < 40 && dlg == IntPtr.Zero; i++) { Thread.Sleep(250); dlg = FindWindow("#32770", "Открыть"); }
        Thread.Sleep(3000);
        var nomSb = new StringBuilder(512);
        Y("--- UI 5) «KDT ga yuklash» -> KDT «Открыть» oynasi: " + (dlg == IntPtr.Zero ? "CHIQMADI" : "ochiq") + "; 3 s dan keyin ham ochiqmi (plagin bosmadi): " + (IsWindow(dlg) ? "HA" : "YO'Q") +
          "; KdtImport hozircha: " + (KdtImport.Length == 0 ? "(bo'sh — to'g'ri)" : KdtImport) + ";  KDT UI javobi: " + Javob(kdt) + " ms");
        Y("   holat qatori (operator bosishidan oldin): " + (string)kdt.Invoke(new Func<string>(() =>
        {
            var f = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Text.Contains("ishlar navbati"));
            return f == null ? "(oyna yo'q)" : string.Join(" / ", f.Controls.OfType<Label>().Select(l => l.Text));
        })));
        if (dlg != IntPtr.Zero) PostMessage(dlg, 0x0111, (IntPtr)1, IntPtr.Zero);     // operator «Открыть» (IDOK) ni bosdi
        for (int i = 0; i < 40 && KdtImport.Length == 0; i++) { Thread.Sleep(250); }
        Y("--- UI 6) operator «Открыть» ni bosdi -> KDT olgan fayl: " + (KdtImport.Length == 0 ? "(hali yo'q)" : KdtImport) + ";  KDT UI javobi: " + Javob(kdt) + " ms");
        Thread.Sleep(500);
        Y("   holat qatori: " + (string)kdt.Invoke(new Func<string>(() =>
        {
            var f = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Text.Contains("ishlar navbati"));
            return f == null ? "(oyna yo'q)" : string.Join(" / ", f.Controls.OfType<Label>().Select(l => l.Text));
        })));
        // UI 7) MebeliX menyusi, klapan (bosim) menyusi va sozlamalar oynasi (klapan va chek bo'limlari)
        Y("--- UI 7) panel menyulari va sozlamalar oynasi");
        Y("   " + (string)kdt.Invoke(new Func<string>(() =>
        {
            var ts = kdt.Controls.OfType<ToolStrip>().First();
            return string.Join("\n   ", ts.Items.OfType<ToolStripDropDownItem>().Where(i => i.DropDownItems.Count > 0)
                .Select(i => i.Text + " -> " + string.Join(" | ", i.DropDownItems.Cast<ToolStripItem>().Select(d => d.Text).Where(t => t.Length > 0))));
        })));
        Y("   " + (string)kdt.Invoke(new Func<string>(() =>
        {
            var t = cb.GetType().Assembly.GetType("Mebelix.KdtQoshimcha.SozlamaOyna");
            using (var f = (Form)Activator.CreateInstance(t, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new object[] { cb }, null))
            {
                f.StartPosition = FormStartPosition.Manual; f.Location = new System.Drawing.Point(-3000, 0); f.Show();
                var bolimlar = f.Controls.OfType<Label>().Where(l => l.Font.Bold).Select(l => l.Text).ToList();
                var chek = f.Controls.OfType<Control>().Select(c => c.Text).Where(x => x.Contains("chek") || x.Contains("Chek") || x.Contains("lapan") || x.Contains("Rele") || x.Contains("Stanok nomi")).ToList();
                int h = f.Controls.Cast<Control>().Max(c => c.Bottom - f.AutoScrollPosition.Y) + 20;
                f.AutoScroll = false; f.ClientSize = new System.Drawing.Size(f.ClientSize.Width, h);
                using (var bmp = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height)); bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sozlamalar_oynasi.png")); }
                f.Close();
                return "sozlamalar bo'limlari: " + string.Join(" | ", bolimlar) + "\n   klapan/chek elementlari: " + string.Join(" | ", chek);
            }
        })));
    }

    void Zanjir(string papka)
    {
        var js = new System.Web.Script.Serialization.JavaScriptSerializer();
        string oldingi = ""; int n = 0, xato = 0;
        foreach (var f in Directory.GetFiles(papka, "ish_20*.jsonl"))
            foreach (var q in UlushOqi(f))
            {
                if (q.Trim().Length == 0) continue;
                var o = (Dictionary<string, object>)js.DeserializeObject(q);
                string m = (string)o["m"], h = (string)o["h"];
                var y = (Dictionary<string, object>)js.DeserializeObject(m);
                string hh;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    hh = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(oldingi + "|" + m))).Replace("-", "").Substring(0, 32).ToLowerInvariant();
                bool tog = hh == h && (string)y["oldingi"] == oldingi;
                if (!tog) xato++;
                n++;
                Y("   [" + y["seq"] + "] " + y["tur"] + " mes=" + y["mes"] + " arrachi=" + (y["arrachi_id"] ?? "-") + (y.ContainsKey("detal_id") ? " detal=" + y["detal_id"] + " label=" + y["label"] + " skan=" + y["skan"] + (y.ContainsKey("chek") ? " chek=" + y["chek"] : "") : "") + (tog ? "" : "  <-- ZANJIR BUZILGAN"));
                oldingi = h;
            }
        Y("   Ish jurnali zanjiri: " + n + " yozuv, " + (xato == 0 ? "hammasi to'g'ri" : xato + " ta XATO"));
    }

    // 07_mebelix_kdt_plugin\boot_v6\boot.cpp Boot::Run mantig'ining aynan nusxasi (PCM qidiruvisiz — PCM bizga ma'lum)
    object V6Boot(Assembly mem, object pcmInstance, string pluginPath)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        };
        Assembly panelSaw = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "PanelSaw.Base");
        Y("V6: PanelSaw.Base: Location='" + panelSaw.Location + "'");
        var ipcType = panelSaw.GetType("PanelSaw.Base.IProcessCallback");
        var pcmType = panelSaw.GetType("PanelSaw.Base.ProcessCallbackManager");
        var callbackField = pcmType.GetFields(BindingFlags.NonPublic | BindingFlags.Instance).First(f => ipcType.IsAssignableFrom(f.FieldType));
        var pluginAsm = Assembly.Load(File.ReadAllBytes(pluginPath));
        Type[] turlar;
        try { turlar = pluginAsm.GetTypes(); } catch (ReflectionTypeLoadException x) { Y("V6: GetTypes XATO: " + x.LoaderExceptions[0].Message); return null; }
        Y("V6: Plugin yuklandi: " + turlar.Length + " tur");
        var plaginType = turlar.FirstOrDefault(t => ipcType.IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);
        if (plaginType == null) { Y("V6: XATO: Plagin turi topilmadi"); return null; }
        var plagin = Activator.CreateInstance(plaginType);
        callbackField.SetValue(pcmInstance, plagin);
        Y("V6: MUVAFFAQIYAT: _callback o'rnatildi — MebeliX plagin faol!");
        return plagin;
    }
}

// Soxta MES (asosiy domenda, TCP): bridge-agent so'rovlarini yozib boradi

public class SoxtaMes : MarshalByRefObject
{
    public readonly List<string> Log = new List<string>();
    readonly System.Net.Sockets.TcpListener l;
    public int Port;
    public SoxtaMes()
    {
        l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); l.Start();
        Port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
        new Thread(() => { while (true) { var c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(_ => Xizmat(c)); } }) { IsBackground = true }.Start();
    }
    public void Belgi(string s) { lock (Log) Log.Add(s); }
    void Xizmat(System.Net.Sockets.TcpClient c)
    {
        try
        {
            using (c) using (var s = c.GetStream())
            {
                var buf = new List<byte>(); int b;
                while ((b = s.ReadByte()) >= 0) { buf.Add((byte)b); int n = buf.Count; if (n >= 4 && buf[n - 4] == 13 && buf[n - 3] == 10 && buf[n - 2] == 13 && buf[n - 1] == 10) break; }
                var qator = Encoding.ASCII.GetString(buf.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
                var so = qator[0].Split(' '); string usul = so[0], yol = so[1];
                int len = 0; foreach (var q in qator) if (q.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) len = int.Parse(q.Substring(15).Trim());
                var tb = new byte[len]; int r = 0; while (r < len) { int k = s.Read(tb, r, len - r); if (k <= 0) break; r += k; }
                string tana = Encoding.UTF8.GetString(tb);
                string crew = "{\"machine_name\":\"KDT-1\",\"members\":[{\"employee_id\":7,\"full_name\":\"Sinov Arrachi\",\"position\":\"arrachi\",\"role\":\"asosiy\"}]}";
                if (yol.EndsWith("/session")) Thread.Sleep(3000);      // sekin MES (KDT qotmasligi tekshiriladi)
                string fayl1 = "<?xml version=\"1.0\" encoding=\"utf-8\"?><Root><panel1 mebelix_order=\"B-7\"><part type=\"1\" id=\"P1\" mebelix_label=\"301\"/></panel1></Root>";
                string sha1; using (var h = System.Security.Cryptography.SHA256.Create()) sha1 = BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(fayl1))).Replace("-", "").ToLowerInvariant();
                string ishlar = "{\"stanok\":\"KDT-1\",\"bugun\":\"2026-12-17\",\"ishlar\":[" +
                    "{\"navbat\":1,\"order_id\":70,\"raqam\":\"B-7\",\"loyiha\":\"Oshxona\",\"mijoz\":\"Akmal Soqoq\",\"prioritet\":\"urgent\",\"muddat\":\"2026-12-17\",\"bugun_muddat\":true,\"bajarildi\":0,\"jami\":12," +
                    "\"fayllar\":[{\"id\":5,\"nom\":\"B-7 LDSP Oq.xml\",\"hajm\":" + Encoding.UTF8.GetByteCount(fayl1) + ",\"sha256\":\"" + sha1 + "\",\"material\":\"LDSP Oq 16\"}]}," +
                    "{\"navbat\":2,\"order_id\":71,\"raqam\":\"B-8\",\"loyiha\":\"Shkaf\",\"mijoz\":\"Dilshod\",\"prioritet\":\"medium\",\"muddat\":null,\"bugun_muddat\":false,\"bajarildi\":3,\"jami\":20," +
                    "\"fayllar\":[{\"id\":6,\"nom\":\"B-8 MDF.xml\",\"hajm\":10,\"sha256\":\"\",\"material\":\"MDF 18\"}]}]}";
                string javob = yol.EndsWith("/kdt-ishlar/70/fayl/5") ? fayl1
                    : yol.EndsWith("/kdt-ishlar/71/fayl/6") ? "<Root/>    "
                    : yol.EndsWith("/kdt-ishlar") ? ishlar
                    : yol.Contains("/session") || yol.EndsWith("/crew") ? crew
                    : yol.EndsWith("/helpers") ? "[{\"employee_id\":8,\"full_name\":\"Yordamchi Bir\",\"position\":\"yordamchi\"}]"
                    : yol.Contains("/kdt-ish") ? "{\"qabul\":1}"
                    : yol.Contains("/kdt-cheklar-oldindan") ? "{\"order_number\":\"B-1\",\"sana\":{\"x\":52,\"y\":53.2,\"mm\":2.5},\"cheklar\":[{\"qr\":\"B-1_01_114_2\",\"png\":\"" +
                        (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mes_114_2.png")) ? Convert.ToBase64String(File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mes_114_2.png"))) : "") + "\"}]," +
                        "\"qoldiqlar\":[{\"barkod\":\"MX-IN-2026-0009-1\",\"qr\":\"ATX-B-1-1\",\"uzunlik\":1830.0,\"eni\":1084.5,\"material\":\"LDSP\",\"loyiha\":\"Sarvar 18-92 oshxona\",\"list_no\":2,\"labellar\":[114,115]}," +
                        "{\"barkod\":\"MX-IN-2026-0009-1\",\"qr\":\"\",\"uzunlik\":1830.0,\"eni\":1084.5,\"material\":\"LDSP\",\"loyiha\":\"Sarvar 18-92 oshxona\",\"list_no\":2,\"labellar\":[114,115]}]}"
                    : yol.Contains("/kdt-parts") ? "{\"project_name\":\"Sarvar 18-92 oshxona\",\"parts\":[" +
                        "{\"print_code\":114,\"code\":\"A\",\"name\":\"Yon\",\"material\":\"LDSP\",\"next_qr\":\"B-1_01_114_1\",\"length\":700,\"width\":500,\"texture\":false,\"count\":2,\"instances\":[" +
                        "{\"qr_text\":\"B-1_01_114_1\",\"instance_no\":1,\"printed\":false},{\"qr_text\":\"B-1_01_114_2\",\"instance_no\":2,\"printed\":false}]}," +
                        "{\"print_code\":115,\"code\":\"B\",\"name\":\"Tom qopqog'i\",\"material\":\"LDSP\",\"next_qr\":\"B-1_01_115_1\",\"length\":450,\"width\":300,\"texture\":true,\"count\":1,\"instances\":[" +
                        "{\"qr_text\":\"B-1_01_115_1\",\"instance_no\":1,\"printed\":false}]}]}"
                    : "{}";
                Belgi(usul + " " + yol + (tana.Length > 0 ? "  " + (tana.Length > 300 ? tana.Substring(0, 300) + "…(" + tana.Length + " belgi)" : tana) : ""));
                var jb = Encoding.UTF8.GetBytes(javob);
                var bosh = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + jb.Length + "\r\nConnection: close\r\n\r\n");
                s.Write(bosh, 0, bosh.Length); s.Write(jb, 0, jb.Length);
            }
        }
        catch (Exception x) { Belgi("SERVER XATO: " + x.Message); }
    }
}

static class Dastur
{
    static int Main(string[] a)
    {
        string manba = a[0], bin = a[1], ish = a[2];
        if (a.Length > 3 && a[3] == "v7_boot_ichida")
        {   // KDT papkasi nusxasidagi MachineryClientElectronicSaw.exe sifatida — asosiy AppDomain da, KDT kabi
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("Jarayon: " + System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
            Console.WriteLine(new Yuguruvchi().Ishla("v7_boot", AppDomain.CurrentDomain.BaseDirectory, a.Length > 4 ? a[4] : Path.Combine(manba, "PanelSaw.Base.dll"), Path.Combine(bin, "Mebelix.KdtQoshimcha.dll")));
            return 0;
        }
        var rejimlar = a.Length > 3 ? a.Skip(3).ToArray() : new[] { "v6_asl", "v6_nom", "v7", "v7_kdtplagin", "v7_eski" };
        string eskiPlagin = Path.Combine(bin, "Mebelix.KdtQoshimcha.dll");     // 16.12 dagi V1 (stanokda shu)
        SoxtaMes server = rejimlar.Contains("v7_mes") || rejimlar.Contains("v7_ui") ? new SoxtaMes() : null;
        foreach (var r in rejimlar)
        {
            string kdt = Path.Combine(ish, r) + "\\";
            string psb = r.Contains("birlashgan") ? Path.Combine(ish, "_birlashgan", r.EndsWith("_ichki") ? "ichki.dll" : "ochiq.dll") : Path.Combine(manba, "PanelSaw.Base.dll");
            if (Directory.Exists(kdt)) Directory.Delete(kdt, true);
            Directory.CreateDirectory(Path.Combine(kdt, "plugin"));
            Directory.CreateDirectory(Path.Combine(kdt, "Log"));
            foreach (var d in new[] { "LanguageSet.dll", "MachineryClient.Common.dll" }) File.Copy(Path.Combine(manba, d), Path.Combine(kdt, d));
            File.Copy(Path.Combine(manba, "PanelSaw.Base.dll"), Path.Combine(kdt, r == "v6_nom" ? "PanelSaw.Base.dll.mebelix" : "PanelSaw.Base.dll"));
            if (r.StartsWith("v6") || r == "v7_eski") File.Copy(eskiPlagin, Path.Combine(kdt, "plugin", "Mebelix.KdtQoshimcha.dll"));
            if (r == "v7_eski") File.Copy(Path.Combine(manba, "0_MebelixBoot.dll"), Path.Combine(kdt, "plugin", "0_MebelixBoot.dll"));   // V4 (sof IL)
            if (r.StartsWith("v7"))
            {
                string mx = Path.Combine(kdt, "plugin", "MebeliX"); Directory.CreateDirectory(mx);
                foreach (var f in Directory.GetFiles(Path.Combine(bin, "MebeliX"), "*.dll")) File.Copy(f, Path.Combine(mx, Path.GetFileName(f)));
                File.WriteAllText(Path.Combine(mx, "mebelix_kdt.ini"), r == "v7_mes" || r == "v7_ui"
                    ? "Yoqilgan=1\r\nBosimYoqilgan=0\r\nMesYoqilgan=1\r\nMesUrl=http://127.0.0.1:" + server.Port + "\r\nMesToken=sinov\r\nArraYoqilgan=0\r\nRangYoqilgan=1\r\n" +
                      "ChekLokal=1\r\nChekPrinter=png:" + Path.Combine(kdt, "cheklar") + "\r\nStanokNomi=KDT-1\r\n"
                    : "Yoqilgan=1\r\nBosimYoqilgan=0\r\nMesYoqilgan=0\r\nArraYoqilgan=0\r\nRangYoqilgan=1\r\n");
            }
            if (r.StartsWith("v7_boot"))
            {
                File.Copy(Path.Combine(bin, "0_MebelixBoot.dll"), Path.Combine(kdt, "plugin", "0_MebelixBoot.dll"));
                string exe = Path.Combine(kdt, "MachineryClientElectronicSaw.exe");
                File.Copy(typeof(Yuguruvchi).Assembly.Location, exe);
                Console.WriteLine("================= " + r + "  (KDT papkasi: " + string.Join(", ", Directory.GetFiles(kdt).Select(Path.GetFileName)) + "; plugin\\: " +
                    string.Join(", ", Directory.GetFileSystemEntries(Path.Combine(kdt, "plugin")).Select(Path.GetFileName)) + ")");
                var psi = new System.Diagnostics.ProcessStartInfo(exe, "\"" + manba + "\" \"" + bin + "\" \"" + ish + "\" v7_boot_ichida \"" + psb + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, WorkingDirectory = kdt, StandardOutputEncoding = Encoding.UTF8 };
                using (var pr = System.Diagnostics.Process.Start(psi))
                {
                    string chiqish = pr.StandardOutput.ReadToEnd();
                    bool tugadi = pr.WaitForExit(180000);
                    Console.WriteLine(chiqish + (tugadi ? "" : "(jarayon 180 s da tugamadi)"));
                }
                string log = Path.Combine(kdt, "Log", "MebeliX", "yuklovchi_" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                Console.WriteLine("--- " + log + ":\n" + (File.Exists(log) ? File.ReadAllText(log) : "(yo'q)"));
                continue;
            }
            var dom = AppDomain.CreateDomain("stend_" + r, null, new AppDomainSetup { ApplicationBase = kdt });
            var y = (Yuguruvchi)dom.CreateInstanceFromAndUnwrap(typeof(Yuguruvchi).Assembly.Location, "Yuguruvchi");
            Console.WriteLine("================= " + r + "  (KDT papkasi: " + string.Join(", ", Directory.GetFiles(kdt).Select(Path.GetFileName)) + "; plugin\\: " +
                string.Join(", ", Directory.GetFileSystemEntries(Path.Combine(kdt, "plugin")).Select(Path.GetFileName)) + ")");
            Console.WriteLine(y.Ishla(r, kdt, psb, eskiPlagin));
            if (r == "v7_mes" || r == "v7_ui") { Console.WriteLine("--- Soxta MES qabul qilgan so'rovlar:"); lock (server.Log) { foreach (var q in server.Log) Console.WriteLine("    " + q); server.Log.Clear(); } }
            try { AppDomain.Unload(dom); } catch (Exception x) { Console.WriteLine("(domen yopilmadi: " + x.Message + ")"); }
        }
        return 0;
    }
}
