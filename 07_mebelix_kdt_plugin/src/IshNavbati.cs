// MebeliX qo'shimcha — MES dagi ishlar navbati (egasining qoidasi, 2026-12-17).
//  * Arrachi MES ga kirgach shu arra uchun ochiq ishlar (prioritet tartibida, mijoz nomi bilan) MES dan olinadi va
//    HAMMA ish fayllari stanok kompyuteriga yuklab qo'yiladi — internet uzilsa ham ish davom etadi.
//  * «MebeliX — ishlar navbati» oynasi (modal emas) KDT oynasi ustida turadi: ishni bosish -> KDT ning o'z
//    «Открыть» (btnOpenOpFile) oynasi ochiladi va aynan shu ishning yuklangan fayli tanlanadi. KDT o'zgartirilmaydi —
//    operator KDT tugmasini bosgandagi oqimning o'zi.
//  * MES ga kirilmagan bo'lsa bizning tizimdan ish yuklab bo'lmaydi (oyna «MES ga kiring» deydi).
//  * Fayllar: <plugin\MebeliX>\ishlar\<buyurtma>\<fayl>; ro'yxat nusxasi ishlar\navbat.json. 1 oydan eskisi o'chiriladi.
// MES API (agent tokeni):
//   GET /api/v1/bridge-agents/kdt-ishlar                          -> {stanok, bugun, ishlar:[{navbat, order_id, raqam, loyiha, mijoz,
//                                                                     prioritet, muddat, bugun_muddat, bajarildi, jami, fayllar:[{id, nom, hajm, sha256, material}]}]}
//   GET /api/v1/bridge-agents/kdt-ishlar/{order_id}/fayl/{file_id} -> fayl baytlari
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    public class MesIshFayl { public int Id; public string Nom = "", Sha256 = "", Material = ""; public long Hajm; public string Yol = ""; public bool Yuklangan; }

    public class MesIsh
    {
        public int Navbat, OrderId, Bajarildi, Jami;
        public string Raqam = "", Loyiha = "", Mijoz = "", Prioritet = "", Muddat = "";
        public bool BugunMuddat;
        public List<MesIshFayl> Fayllar = new List<MesIshFayl>();
    }

    public class IshNavbati
    {
        readonly Plagin p;
        readonly string papka, royxatFayl;
        readonly object qulf = new object();
        readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        List<MesIsh> ishlar = new List<MesIsh>();
        DateTime keyingi = DateTime.MinValue;
        public DateTime Yangilangan = DateTime.MinValue;
        public string Xato = "";
        public event Action Ozgardi;

        public IshNavbati(Plagin plagin, string plaginPapka)
        {
            p = plagin; papka = Path.Combine(plaginPapka, "ishlar"); royxatFayl = Path.Combine(papka, "navbat.json");
            try { Directory.CreateDirectory(papka); if (File.Exists(royxatFayl)) ishlar = Tahlil(File.ReadAllText(royxatFayl, Encoding.UTF8)); Belgila(); }
            catch (Exception x) { Jurnal.Yoz("Ishlar navbati o'qilmadi: " + x.Message); }
        }

        public List<MesIsh> Royxat() { lock (qulf) return ishlar.ToList(); }

        /// <summary>Arrachi kirdi yoki operator «Yangilash» ni bosdi — keyingi aylanishda darhol.</summary>
        public void Majbur() { keyingi = DateTime.MinValue; }

        /// <summary>MES fon oqimidan (arrachi kirgan bo'lsa): har 5 daqiqada ro'yxat va yangi fayllar.</summary>
        public void Davriy()
        {
            if (p.Mes == null || !p.Mes.Faol || DateTime.Now < keyingi) return;
            keyingi = DateTime.Now.AddMinutes(5);
            try
            {
                int kod; string j = p.Mes.Sorov("GET", "/api/v1/bridge-agents/kdt-ishlar", null, out kod);
                if (kod != 200)
                {
                    Xato = kod == 0 ? "MES bilan aloqa yo'q — oxirgi ro'yxat ko'rsatilmoqda" : kod == 404 ? "MES da ishlar navbati hali yo'q (404)" : "MES xatosi (HTTP " + kod + ")";
                    if (kod != 0) keyingi = DateTime.Now.AddMinutes(kod == 404 ? 10 : 2); else keyingi = DateTime.Now.AddMinutes(1);
                    Xabar(); return;
                }
                var yangi = Tahlil(j);
                lock (qulf) { ishlar = yangi; }
                File.WriteAllText(royxatFayl, j, new UTF8Encoding(false));
                Belgila(); Xato = ""; Yangilangan = DateTime.Now; Xabar();
                int n = 0;
                foreach (var f in yangi.SelectMany(i => i.Fayllar.Select(f => new { i, f })).ToList())
                    if (!f.f.Yuklangan && Yukla(f.i, f.f)) n++;
                if (n > 0) { Jurnal.Yoz("Ishlar navbati: " + n + " ta fayl yuklab olindi (" + yangi.Count + " ish)"); Belgila(); Xabar(); }
                NusxalarniYangila(yangi);
            }
            catch (Exception x) { Xato = x.Message; Jurnal.Yoz("Ishlar navbati: " + x.Message); keyingi = DateTime.Now.AddMinutes(1); }
        }

        void Xabar() { var h = Ozgardi; if (h != null) try { h(); } catch { } }

        readonly Dictionary<string, DateTime> nusxaVaqt = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Navbatdagi fayllar uchun MES nusxalari keshi va MES cheklari (Chek.cs) — MES keyin o'chiq bo'lsa ham MES
        /// detaliga aynan MES cheki chiqsin. Har fayl 30 daqiqada bir marta, bir aylanishda ko'pi bilan 20 ta (MES ga yuk kam).</summary>
        void NusxalarniYangila(List<MesIsh> royxat)
        {
            if (p.Nusxa == null) return;
            int n = 0;
            foreach (var i in royxat)
                foreach (var f in i.Fayllar)
                {
                    if (n >= 20 || !p.Mes.Faol) return;
                    DateTime t;
                    if (!f.Yuklangan || (nusxaVaqt.TryGetValue(f.Yol, out t) && (DateTime.Now - t).TotalMinutes < 30)) continue;
                    nusxaVaqt[f.Yol] = DateTime.Now; n++;
                    try
                    {
                        var d = p.Mes.Detallar(f.Yol, i.Raqam);
                        // MES chizgan cheklar — faqat yetishmasa yoki eskirgan bo'lsa (serverga yuk kam)
                        if (d != null && d.Count > 0 && !p.Nusxa.PngTayyor(f.Yol))
                        {
                            int c = p.Mes.ChekPnglar(f.Yol, i.Raqam);
                            if (c > 0) Jurnal.Yoz("MES cheklari oldindan olindi: " + f.Nom + " — " + c + " ta");
                        }
                    }
                    catch (Exception x) { Jurnal.Yoz("Nusxa keshi (" + f.Nom + "): " + x.Message); }
                }
        }

        static string Toza(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim().Length == 0 ? "_" : s.Trim();
        }

        string FaylYoli(MesIsh i, MesIshFayl f) { return Path.Combine(papka, Toza(i.Raqam.Length > 0 ? i.Raqam : "buyurtma_" + i.OrderId), Toza(f.Nom)); }

        /// <summary>Mahalliy fayl bor va sha256 mos bo'lsa — yuklangan.</summary>
        void Belgila()
        {
            lock (qulf)
                foreach (var i in ishlar)
                    foreach (var f in i.Fayllar)
                    {
                        f.Yol = FaylYoli(i, f);
                        f.Yuklangan = File.Exists(f.Yol) && (f.Sha256.Length == 0 || string.Equals(Sha(f.Yol), f.Sha256, StringComparison.OrdinalIgnoreCase));
                    }
        }

        static string Sha(string yol)
        {
            try { using (var s = File.OpenRead(yol)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
            catch { return ""; }
        }

        bool Yukla(MesIsh i, MesIshFayl f)
        {
            try
            {
                byte[] b; int kod = p.Mes.Baytlar("/api/v1/bridge-agents/kdt-ishlar/" + i.OrderId + "/fayl/" + f.Id, out b);
                if (kod != 200 || b == null) { Jurnal.Yoz("Ish fayli yuklanmadi (" + f.Nom + "): HTTP " + kod); return false; }
                Directory.CreateDirectory(Path.GetDirectoryName(f.Yol));
                string vaqt = f.Yol + ".yuklanmoqda";
                File.WriteAllBytes(vaqt, b);
                if (File.Exists(f.Yol)) File.Delete(f.Yol);
                File.Move(vaqt, f.Yol);
                return true;
            }
            catch (Exception x) { Jurnal.Yoz("Ish fayli saqlanmadi (" + f.Nom + "): " + x.Message); return false; }
        }

        /// <summary>KDT da ochilgan fayl MES navbatidagi qaysi ishga tegishli (ish jurnali uchun).</summary>
        public object FaylIshi(string kdtFayl)
        {
            if (string.IsNullOrEmpty(kdtFayl)) return null;
            string nom = Path.GetFileName(kdtFayl);
            lock (qulf)
                foreach (var i in ishlar)
                    foreach (var f in i.Fayllar)
                        if (string.Equals(Path.GetFileName(f.Yol), nom, StringComparison.OrdinalIgnoreCase)) return i.OrderId;
            return null;
        }

        List<MesIsh> Tahlil(string j)
        {
            var r = new List<MesIsh>();
            var o = js.DeserializeObject(j) as Dictionary<string, object>;
            var a = o != null && o.ContainsKey("ishlar") ? o["ishlar"] as object[] : null;
            if (a == null) return r;
            Func<Dictionary<string, object>, string, string> s = (d, k) => d.ContainsKey(k) && d[k] != null ? Convert.ToString(d[k]) : "";
            Func<Dictionary<string, object>, string, int> n = (d, k) => d.ContainsKey(k) && d[k] != null ? Convert.ToInt32(d[k]) : 0;
            foreach (Dictionary<string, object> d in a)
            {
                var i = new MesIsh
                {
                    Navbat = n(d, "navbat"), OrderId = n(d, "order_id"), Raqam = s(d, "raqam"), Loyiha = s(d, "loyiha"), Mijoz = s(d, "mijoz"),
                    Prioritet = s(d, "prioritet"), Muddat = s(d, "muddat"), BugunMuddat = d.ContainsKey("bugun_muddat") && d["bugun_muddat"] is bool && (bool)d["bugun_muddat"],
                    Bajarildi = n(d, "bajarildi"), Jami = n(d, "jami"),
                };
                var fl = d.ContainsKey("fayllar") ? d["fayllar"] as object[] : null;
                if (fl != null)
                    foreach (Dictionary<string, object> f in fl)
                        i.Fayllar.Add(new MesIshFayl { Id = n(f, "id"), Nom = s(f, "nom"), Sha256 = s(f, "sha256"), Material = s(f, "material"), Hajm = f.ContainsKey("hajm") && f["hajm"] != null ? Convert.ToInt64(f["hajm"]) : 0 });
                r.Add(i);
            }
            return r.OrderBy(x => x.Navbat).ToList();
        }

        /// <summary>1 oydan eski buyurtma papkalarini o'chiradi.</summary>
        public void Tozala()
        {
            try
            {
                foreach (var d in Directory.GetDirectories(papka))
                    if (Directory.GetLastWriteTime(d) < DateTime.Now.AddDays(-Hisob.SaqlashKun)) Directory.Delete(d, true);
            }
            catch (Exception x) { Jurnal.Yoz("Ish fayllarini tozalash: " + x.Message); }
        }

        // ------------------------------------------------------------------ KDT ning o'z «Открыть» oynasi orqali tanlash
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, string l);
        const uint WM_SETTEXT = 0x000C;

        static string Sinf(IntPtr h) { var b = new StringBuilder(64); GetClassName(h, b, 64); return b.ToString(); }

        /// <summary>Shu jarayondagi ko'rinib turgan standart fayl oynalari (#32770).</summary>
        static List<IntPtr> FaylOynalari()
        {
            var r = new List<IntPtr>(); uint men = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid); if (pid == men && IsWindowVisible(h) && Sinf(h) == "#32770") r.Add(h); return true; }, IntPtr.Zero);
            return r;
        }

        /// <summary>Dialogdagi «Имя файла» maydoni: id 0x47C (ComboBoxEx32/ComboBox) ichidagi Edit; eski uslubda 0x480.</summary>
        static IntPtr NomMaydoni(IntPtr dlg)
        {
            IntPtr topildi = IntPtr.Zero;
            EnumChildWindows(dlg, (h, l) =>
            {
                int id = GetDlgCtrlID(h);
                if ((id == 0x47C || id == 0x480) && topildi == IntPtr.Zero)
                {
                    if (Sinf(h) == "Edit") { topildi = h; return false; }
                    EnumChildWindows(h, (h2, l2) => { if (Sinf(h2) == "Edit") { topildi = h2; return false; } return true; }, IntPtr.Zero);
                    if (topildi != IntPtr.Zero) return false;
                }
                return true;
            }, IntPtr.Zero);
            return topildi;
        }

        /// <summary>KDT ning import tugmasini bosadi va ochilgan «Открыть» oynasida faylni TANLAYDI. «Открыть» ni operatorning
        /// O'ZI bosadi (egasining qarori 2026-12-17: tizimda adashish bo'lsa xato ko'payib ketmasin). UI oqimidan chaqiriladi.</summary>
        public void KdtgaYukla(Form kdt, string yol, Action<string> natija)
        {
            if (!File.Exists(yol)) { natija("Fayl kompyuterda yo'q: " + yol); return; }
            var tugma = TopBoshqaruv(kdt, "btnOpenOpFile");
            if (tugma == null) foreach (Form f in Application.OpenForms) { tugma = TopBoshqaruv(f, "btnOpenOpFile"); if (tugma != null) break; }
            if (tugma != null && (!tugma.Visible || !tugma.Enabled)) { natija("KDT import tugmasi hozir faol emas (stanok ishlayaptimi?). Joriy ish tugagach qayta bosing."); return; }
            if (tugma == null) { Nusxala(yol); natija("KDT import tugmasi (btnOpenOpFile) topilmadi. Fayl yo'li nusxalandi — KDT da «Открыть» ni bosib Ctrl+V qiling:\n" + yol); return; }
            var oldin = new HashSet<IntPtr>(FaylOynalari());
            var t = new Thread(() =>
            {
                IntPtr dlg = IntPtr.Zero;
                for (int i = 0; i < 80 && dlg == IntPtr.Zero; i++)          // 8 s
                {
                    Thread.Sleep(100);
                    dlg = FaylOynalari().FirstOrDefault(h => !oldin.Contains(h));
                }
                string xabar;
                if (dlg == IntPtr.Zero) xabar = "KDT «Открыть» oynasi 8 s da chiqmadi — faylni o'zingiz tanlang:\n" + yol;
                else
                {
                    Thread.Sleep(300);                                       // dialog to'liq chizilsin
                    var nom = NomMaydoni(dlg);
                    if (nom == IntPtr.Zero) xabar = "«Имя файла» maydoni topilmadi — faylni o'zingiz tanlang:\n" + yol;
                    else
                    {
                        SendMessage(nom, WM_SETTEXT, IntPtr.Zero, yol);                          // faqat tanlanadi — «Открыть» ni operator bosadi
                        xabar = "";
                        Jurnal.Yoz("Ishlar navbati: KDT ga tanlandi (Открыть ni operator bosadi) — " + yol);
                    }
                }
                if (xabar.Length > 0) { Jurnal.Yoz("Ishlar navbati: " + xabar.Replace("\n", " ")); try { kdt.BeginInvoke(new Action(() => Nusxala(yol))); } catch { } }
                try { kdt.BeginInvoke(new Action(() => natija(xabar))); } catch { }
            }) { IsBackground = true, Name = "MebeliX-KDT-import" };
            t.Start();
            // KDT tugmasi o'z oqimida bosiladi (u modal oynani ochadi — biz uni kutmaymiz)
            kdt.BeginInvoke(new Action(() =>
            {
                try
                {
                    var b = tugma as Button;
                    if (b != null) b.PerformClick();
                    else typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(tugma, new object[] { EventArgs.Empty });
                }
                catch (Exception x) { Jurnal.Yoz("KDT import tugmasi bosilmadi: " + x.Message); }
            }));
        }

        static void Nusxala(string s) { try { Clipboard.SetText(s); } catch { } }

        static Control TopBoshqaruv(Control c, string nom)
        {
            foreach (Control x in c.Controls) { if (x.Name == nom) return x; var r = TopBoshqaruv(x, nom); if (r != null) return r; }
            return null;
        }
    }

    // ------------------------------------------------------------------ oyna
    class IshlarOyna : Form
    {
        readonly Plagin p; readonly Form kdt;
        readonly ListView jad = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Font = new Font("Segoe UI", 12) };
        readonly Label holat = new Label { AutoSize = false, ForeColor = Color.DimGray };
        readonly Button yukla, yangila;

        public IshlarOyna(Plagin plagin, Form kdtOyna)
        {
            p = plagin; kdt = kdtOyna;
            Text = "MebeliX — ishlar navbati (MES)"; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 560); Font = new Font("Segoe UI", 11); MinimizeBox = false;
            jad.Location = new Point(10, 10); jad.Size = new Size(980, 440); jad.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            foreach (var c in new[] { new { n = "№", w = 50 }, new { n = "Mijoz", w = 200 }, new { n = "Buyurtma", w = 130 }, new { n = "Material / fayl", w = 300 },
                                      new { n = "Muddat", w = 100 }, new { n = "Bajarildi", w = 90 }, new { n = "Fayl", w = 90 } })
                jad.Columns.Add(c.n, c.w);
            Controls.Add(jad);
            holat.Location = new Point(10, 456); holat.Size = new Size(980, 44); holat.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right; Controls.Add(holat);
            yukla = new Button { Text = "KDT ga yuklash", Size = new Size(220, 48), Location = new Point(10, 504), Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            yangila = new Button { Text = "Yangilash", Size = new Size(140, 48), Location = new Point(240, 504), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var yop = new Button { Text = "Yopish", Size = new Size(120, 48), Location = new Point(870, 504), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            Controls.Add(yukla); Controls.Add(yangila); Controls.Add(yop);
            yop.Click += (o, e) => Close();
            yangila.Click += (o, e) => { p.Ishlar.Majbur(); p.Mes.Uygot(); holat.Text = "MES dan yangilanmoqda…"; };
            yukla.Click += (o, e) => Yukla();
            jad.DoubleClick += (o, e) => Yukla();
            Action ozg = () => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(Toldir)); } catch { } };
            p.Ishlar.Ozgardi += ozg;
            FormClosed += (o, e) => p.Ishlar.Ozgardi -= ozg;
            Shown += (o, e) => Toldir();
        }

        void Toldir()
        {
            bool faol = p.Mes != null && p.Mes.Faol;
            jad.BeginUpdate(); jad.Items.Clear();
            foreach (var i in p.Ishlar.Royxat())
                foreach (var f in i.Fayllar)
                {
                    var it = new ListViewItem(new[] { i.Navbat.ToString(), i.Mijoz, i.Raqam, (f.Material.Length > 0 ? f.Material + " — " : "") + f.Nom,
                                                      i.Muddat, i.Bajarildi + " / " + i.Jami, f.Yuklangan ? "✓ yuklangan" : "—" }) { Tag = f };
                    if (i.Prioritet == "urgent" || i.BugunMuddat) it.ForeColor = Color.Firebrick;
                    if (!faol) it.ForeColor = Color.Gray;
                    jad.Items.Add(it);
                }
            jad.EndUpdate();
            yukla.Enabled = faol;
            holat.ForeColor = faol && p.Ishlar.Xato.Length == 0 ? Color.DimGray : Color.Firebrick;
            holat.Text = !faol ? "MES ga kirilmagan — bizning tizimdan ish yuklab bo'lmaydi. Avval MES ga kiring (arrachi)."
                       : p.Ishlar.Xato.Length > 0 ? p.Ishlar.Xato
                       : "Ishlar MES dagi navbat tartibida. Ishni tanlab «KDT ga yuklash» (yoki ikki marta bosing) — KDT ning «Открыть» oynasida shu fayl tanlanadi." +
                         (p.Ishlar.Yangilangan > DateTime.MinValue ? "  Yangilangan: " + p.Ishlar.Yangilangan.ToString("HH:mm") : "");
        }

        void Yukla()
        {
            if (p.Mes == null || !p.Mes.Faol) { holat.ForeColor = Color.Firebrick; holat.Text = "Avval MES ga kiring (arrachi)."; return; }
            if (jad.SelectedItems.Count == 0) { holat.Text = "Ro'yxatdan ishni tanlang"; return; }
            var f = (MesIshFayl)jad.SelectedItems[0].Tag;
            if (!f.Yuklangan) { holat.ForeColor = Color.Firebrick; holat.Text = "Bu fayl hali kompyuterga yuklanmagan — «Yangilash» ni bosing."; return; }
            yukla.Enabled = false; holat.ForeColor = Color.DimGray; holat.Text = "KDT import oynasi ochilmoqda…";
            p.Ishlar.KdtgaYukla(kdt, f.Yol, x =>
            {
                yukla.Enabled = p.Mes.Faol;
                holat.ForeColor = x.Length == 0 ? Color.DarkGreen : Color.Firebrick;
                holat.Text = x.Length == 0 ? "KDT da tanlandi: " + f.Nom + " — KDT oynasida «Открыть» ni bosing." : x;
            });
        }
    }
}
