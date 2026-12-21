// MebeliX qo'shimcha — KDT oynasidagi interfeys: asboblar paneliga "MebeliX" tugmasi va bosim holati,
// parol bilan ochiladigan sozlamalar oynasi ("MebeliX qo'shimcha"). KDT boshqaruvlariga TEGILMAYDI —
// faqat yangi element qo'shiladi.
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    public class Oyna
    {
        readonly Plagin p;
        readonly Form kdt;
        ToolStripDropDownButton tugma;
        TextBox jamiMaydoni;                      // KDT: tbxAllCutLenght — "Total sawing length" (m)
        Control podrezkaTugma;                    // KDT: btnScoringSaw
        readonly Timer arraTaymer = new Timer { Interval = 1000 };
        int arraSoniya; DateTime keyingiOgoh = DateTime.MinValue; ArraOgohOyna ogoh;
        ToolStripDropDownButton bosimBelgi, smenaBelgi;
        BosimKarta karta; Control kartaOta, kartaTugma;    // bosim kartasi — KDT «Авто» tugmalari ostidagi bo'sh joyda (kartaOta — hozirgi konteyner)
        readonly Timer kartaTaymer = new Timer { Interval = 1000 };
        string kartaLog = "";
        ToolStripButton ishlarBelgi;                       // MES ishlar navbati (alohida oyna)
        readonly System.Threading.Timer smenaTaymer;
        Form ochiqKirish, ochiqYordamchi, ochiqQayta, ochiqIshlar, ochiqCheklar;     // bittadan; hammasi modal EMAS (KDT ishlashda davom etadi)
        TextBox eniMaydoni;                       // KDT: tbxCutWidth — "Ширина обработки" (faqat o'qiladi)
        readonly Timer eniTaymer = new Timer { Interval = 300 };
        public bool EniMaydoniBor { get { return eniMaydoni != null; } }

        public Oyna(Plagin plagin, Form kdtOyna)
        {
            p = plagin; kdt = kdtOyna;
            var ts = AsboblarPaneli(kdt);
            if (ts == null) { Jurnal.Yoz("KDT asboblar paneli topilmadi — MebeliX tugmasi qo'shilmadi"); return; }
            tugma = new ToolStripDropDownButton("MebeliX") { ToolTipText = "MebeliX qo'shimcha: ranglar, bosim, arralar, MES", ForeColor = Color.FromArgb(255, 213, 74), Font = new Font(ts.Font, FontStyle.Bold) };
            var mQayta = new ToolStripMenuItem("Chekni qayta chiqarish (MES)…");
            var mCheklar = new ToolStripMenuItem("Stanokdagi cheklar (MES siz / begona)…");
            var mArra = new ToolStripMenuItem("Arralar holati…");
            var mSoz = new ToolStripMenuItem("Sozlamalar (parol)…");
            tugma.DropDownItems.AddRange(new ToolStripItem[] { mQayta, mCheklar, mArra, new ToolStripSeparator(), mSoz });
            mCheklar.Click += (o, e) => Xavfsiz(() =>
            {
                // ish jurnali MES o'chiq bo'lsa ham yuritiladi; stanok cheki — ChekLokal=1 bo'lsa
                if (!p.Soz.MesYoqilgan && !p.Soz.ChekLokal) { MessageBox.Show(kdt, "Stanok cheki o'chiq (sozlamalar: «Har kesilgan detalga stanokda chek»)", "MebeliX"); return; }
                ochiqCheklar = Bitta(ochiqCheklar, () => new ChekOyna(p), null);
            });
            mQayta.Click += (o, e) => Xavfsiz(() =>
            {
                if (!p.Soz.MesYoqilgan) { MessageBox.Show(kdt, "MES o'chiq (sozlamalar)", "MebeliX"); return; }
                if (!p.Mes.Faol) { MessageBox.Show(kdt, "Avval MES ga kiring (arrachi).", "MebeliX"); return; }
                ochiqQayta = Bitta(ochiqQayta, () => new QaytaOyna(p), null);
            });
            mArra.Click += (o, e) => Xavfsiz(() => { if (p.Arra != null) Bitta(null, () => new ArraOgohOyna(p.Arra, p.Soz) { Text = "MebeliX — arralar holati" }, null); });
            mSoz.Click += (o, e) => SozlamaOch();
            bosimBelgi = new ToolStripDropDownButton("") { ToolTipText = "MebeliX: prijim bosimi — rejimni tanlash" };
            foreach (var r in new[] { new[] { "avto", "Avto (sozlamalar bo'yicha)" }, new[] { "1", "Qo'lda: Давление 1 — rele O'CHIQ" },
                                      new[] { "2", "Qo'lda: Давление 2 — rele YONIQ" }, new[] { "ochiq", "Bosim funksiyasini o'chirish" } })
            {
                string k = r[0];
                var it = new ToolStripMenuItem(r[1]);
                it.Click += (o, e) => BosimRejimi(k);
                bosimBelgi.DropDownItems.Add(it);
            }
            bosimBelgi.DropDownOpening += (o, e) => { try { foreach (ToolStripMenuItem it in bosimBelgi.DropDownItems) it.Checked = false;
                int i = Array.IndexOf(new[] { "avto", "1", "2", "ochiq" }, p.Soz.BosimRejim); if (i >= 0) ((ToolStripMenuItem)bosimBelgi.DropDownItems[i]).Checked = true; } catch { } };
            eniMaydoni = TopMaydon(kdt, "tbxCutWidth") as TextBox;
            Jurnal.Yoz(eniMaydoni != null ? "\"Ширина обработки\" maydoni topildi (balka ostidagi eni shu yerdan)" : "tbxCutWidth topilmadi — eni polosa o'lchamidan olinadi");
            eniTaymer.Tick += (o, e) =>
            {
                try
                {
                    if (eniMaydoni == null || p.Bosim == null || eniMaydoni.IsDisposed) return;
                    double d;
                    if (double.TryParse(eniMaydoni.Text.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out d) && d > 0) { p.Bosim.Polosa(d); Yangila(); }
                }
                catch (Exception x) { Jurnal.Yoz("eniTaymer: " + x.Message); }
            };
            eniTaymer.Start();
            // --- arralar: KDT hisoblagichi (har soniya), MES ga statistika (har daqiqa), ogohlantirish
            jamiMaydoni = TopMaydon(kdt, "tbxAllCutLenght") as TextBox;
            podrezkaTugma = TopMaydon(kdt, "btnScoringSaw");
            Jurnal.Yoz(jamiMaydoni != null ? "\"Total sawing length\" maydoni topildi (arra metraji shu yerdan)" : "tbxAllCutLenght topilmadi — arra metraji hisoblanmaydi");
            PodrezkaXossalari();
            try { KartaniQur(); } catch (Exception x) { Jurnal.Yoz("Bosim kartasi: " + x.Message); }
            arraTaymer.Tick += (o, e) => Xavfsiz(ArraQadam);
            arraTaymer.Start();
            ts.Items.Add(new ToolStripSeparator());
            ts.Items.Add(tugma);
            ts.Items.Add(bosimBelgi);
            // --- smena (arrachi + yordamchi) — faqat MES yoqilgan bo'lsa
            smenaBelgi = new ToolStripDropDownButton("") { ToolTipText = "MebeliX: smenadagi arrachi va yordamchilar" };
            var mKir = new ToolStripMenuItem("MES ga kirish (arrachi) / almashtirish");
            var mYor = new ToolStripMenuItem("Yordamchi qo'shish");
            var mChiq = new ToolStripMenuItem("Yordamchini chiqarish");
            var mTop = new ToolStripMenuItem("Smenani topshirish (boshqa arrachiga)…");
            var mYop = new ToolStripMenuItem("Smenani yopish");
            smenaBelgi.DropDownItems.AddRange(new ToolStripItem[] { mKir, mYor, mChiq, mTop, mYop });
            mTop.Click += (o, e) => Xavfsiz(() => KirishniOch(true));
            mKir.Click += (o, e) => Xavfsiz(() => KirishniOch(false));
            mYor.Click += (o, e) => Xavfsiz(() => { ochiqYordamchi = Bitta(ochiqYordamchi, () => new YordamchiOyna(p.Smena), null); });
            mYop.Click += (o, e) => Xavfsiz(() =>
            {
                if (MessageBox.Show(kdt, "Smenani (arrachi va yordamchilar) yopilsinmi?\nYopilgach MES o'chadi: keyingi ish MES siz hisoblanadi.", "MebeliX", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Fonda(() => p.Smena.Tugat(null), ok =>
                {
                    if (!ok) MessageBox.Show(kdt, "Smena yopilmadi:\n" + p.Smena.Xato + (p.Smena.YopilmaydiSabab.Length > 0 ? "\n" + p.Smena.YopilmaydiSabab : ""), "MebeliX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else if (p.Smena.Xabar.Length > 0) MessageBox.Show(kdt, p.Smena.Xabar, "MebeliX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            });
            smenaBelgi.DropDownOpening += (o, e) => Xavfsiz(() =>
            {
                mChiq.DropDownItems.Clear();
                foreach (var y in p.Smena.Yordamchilar.ToList())
                {
                    var yy = y;
                    var it = new ToolStripMenuItem(y.Ism);
                    it.Click += (o2, e2) => Xavfsiz(() => Fonda(() => p.Smena.Tugat(yy.EmployeeId), null));
                    mChiq.DropDownItems.Add(it);
                }
                mChiq.Enabled = mChiq.DropDownItems.Count > 0;
                mYor.Enabled = mYop.Enabled = mTop.Enabled = p.Mes.Faol && p.Smena.Arrachi != null;
            });
            if (p.Soz.MesYoqilgan && p.Smena != null)
            {
                ts.Items.Add(smenaBelgi);
                // MES ishlar navbati — alohida oyna (KDT asosiy ish oynasiga aralashmaydi)
                ishlarBelgi = new ToolStripButton("📋 Ishlar navbati") { ToolTipText = "MebeliX: MES dagi ishlar (prioritet tartibida, mijoz nomi bilan) — tanlangan ish fayli KDT ga yuklanadi" };
                ishlarBelgi.Click += (o, e) => Xavfsiz(IshlarniOch);
                ts.Items.Add(ishlarBelgi);
                if (p.Ishlar != null) p.Ishlar.Ozgardi += () => UIda(Yangila);
                // KDT ochilganda MES o'chiq: kirish oynasi BIR MARTA taklif qilinadi (modal emas — «Keyinroq» yoki shunchaki
                // KDT da ishlashda davom etish mumkin). Arrachi kirgach MES KDT yopilguncha ishlaydi.
                var taklif = new Timer { Interval = 4000 };
                taklif.Tick += (o, e) => { taklif.Stop(); taklif.Dispose(); Xavfsiz(() => { if (!p.Mes.Faol) KirishniOch(false); }); };
                taklif.Start();
                // har daqiqada (fon oqimida): arrachi kirgan bo'lsa MES dan ekipaj
                smenaTaymer = new System.Threading.Timer(_ =>
                {
                    try { if (p.Mes.Faol) p.Smena.Yangila(); UIda(Yangila); }
                    catch (Exception x) { Jurnal.Yoz("Smena yangilash: " + x.Message); }
                }, null, 3000, 60000);
            }
            Jurnal.Yoz("KDT asboblar paneliga MebeliX tugmasi qo'shildi (" + ts.Name + ")");
        }

        void Xavfsiz(Action a) { try { a(); } catch (Exception x) { Jurnal.Yoz("MebeliX oynasi: " + x); } }

        void ArraQadam()
        {
            PodrezkaKuzat();
            if (p.Arra == null || !p.Soz.ArraYoqilgan) return;
            double m;
            if (jamiMaydoni != null && !jamiMaydoni.IsDisposed &&
                double.TryParse(jamiMaydoni.Text.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out m))
                p.Arra.KdtHisoblagich(m, PodrezkaYoniq());
            if (++arraSoniya >= p.Soz.StatOraliq) { arraSoniya = 0; p.Arra.Davriy(); }
            // ogohlantirish: chegara oshgan, oyna ochiq emas, belgilangan vaqt o'tgan
            if ((p.Arra.OshdiAsosiy || p.Arra.OshdiPodrezka) && (ogoh == null || ogoh.IsDisposed) && DateTime.Now >= keyingiOgoh)
            {
                ogoh = new ArraOgohOyna(p.Arra, p.Soz);
                ogoh.FormClosed += (o, e) =>
                {
                    int n = Math.Max(1, p.Soz.OgohOraliq);
                    keyingiOgoh = DateTime.Now + (p.Soz.OgohBirlik == "soniya" ? TimeSpan.FromSeconds(n) : TimeSpan.FromMinutes(n));
                };
                ogoh.Show(kdt);
                Jurnal.Yoz("Arra ogohlantirishi: asosiy " + p.Arra.AsosiyM.ToString("0") + " m, podrezka " + p.Arra.PodrezkaM.ToString("0") + " m");
            }
        }

        /// <summary>«Подрезная пила» yoniqmi: KDT tugmasi xossalaridan (stanokda jurnaldagi ro'yxat bo'yicha aniqlashtiriladi).</summary>
        bool PodrezkaYoniq()
        {
            var c = podrezkaTugma;
            if (c == null) return true;
            try
            {
                foreach (var n in new[] { "Checked", "IsChecked", "Selected", "IsSelected", "IsOn", "Pressed", "IsPress", "State" })
                {
                    var pr = c.GetType().GetProperty(n);
                    if (pr != null && pr.PropertyType == typeof(bool)) return (bool)pr.GetValue(c, null);
                }
                var r = c.BackColor;
                return r.R > 150 && r.G < 120 && r.B < 120;        // KDT yoniq tugmani qizil qiladi
            }
            catch { return true; }
        }

        // KDT 3.0.2.2 da «Подрезная пила» = MachineryClientElectronicSaw.ButtonX (IsWorking / CursorSwitch / ControlState; yoniq
        // tugma qizil chiziladi, BackColor esa kulrang qoladi — stanok 17.12). Qaysi xossa yoniq/o'chiq ekanini aniqlash uchun
        // har o'zgarish jurnalga yoziladi (faqat o'qish).
        string podrezkaOxirgi;
        void PodrezkaKuzat()
        {
            try
            {
                var c = podrezkaTugma;
                if (c == null || c.IsDisposed) return;
                var b = new System.Text.StringBuilder();
                foreach (var n in new[] { "IsWorking", "CursorSwitch", "ControlState" })
                {
                    var pr = c.GetType().GetProperty(n);
                    if (pr != null && pr.PropertyType == typeof(bool) && pr.GetIndexParameters().Length == 0) b.Append(n + "=" + pr.GetValue(c, null) + " ");
                }
                b.Append("BackColor=" + c.BackColor.R + "," + c.BackColor.G + "," + c.BackColor.B + " Text=" + c.Text);
                string h = b.ToString();
                if (h != podrezkaOxirgi) { if (podrezkaOxirgi != null) Jurnal.Yoz("btnScoringSaw o'zgardi: " + h + " -> PodrezkaYoniq=" + PodrezkaYoniq()); podrezkaOxirgi = h; }
            }
            catch { }
        }

        void PodrezkaXossalari()
        {
            try
            {
                if (podrezkaTugma == null) { Jurnal.Yoz("btnScoringSaw topilmadi — podrezka (avto) doim hisoblanadi"); return; }
                var t = podrezkaTugma.GetType(); var b = new System.Text.StringBuilder();
                foreach (var pr in t.GetProperties())
                    if (pr.PropertyType == typeof(bool) && pr.DeclaringType != typeof(Control) && pr.DeclaringType != typeof(System.ComponentModel.Component) && pr.GetIndexParameters().Length == 0)
                        b.Append(pr.Name + "=" + pr.GetValue(podrezkaTugma, null) + " ");
                Jurnal.Yoz("btnScoringSaw: " + t.FullName + "; bool xossalar: " + b + "; BackColor=" + podrezkaTugma.BackColor);
            }
            catch (Exception x) { Jurnal.Yoz("PodrezkaXossalari: " + x.Message); }
        }

        /// <summary>Arrachi kirishi (yoki smenani qabul qilish), keyin yordamchi tanlash. Modal EMAS — KDT ishlashda davom etadi.
        /// MES siz qilingan ish bo'lsa, kirishdan OLDIN arrachiga ko'rsatiladi (u ish kirgan arrachining hisobiga yoziladi).</summary>
        void KirishniOch(bool topshirish)
        {
            if (p.Smena == null) return;
            if (ochiqKirish != null && !ochiqKirish.IsDisposed) { ochiqKirish.Activate(); return; }
            var xulosa = p.Hisob != null ? p.Hisob.MesSiz() : new MesSizXulosa();      // faqat mahalliy fayl — tez
            ochiqKirish = Bitta(null, () => new KirishOyna(p.Smena, topshirish, xulosa.Matn()), f =>
            {
                if (f.DialogResult != DialogResult.OK) return;
                if (p.Smena.Ogohlantirish.Length > 0) MessageBox.Show(kdt, p.Smena.Ogohlantirish, "MebeliX — ogohlantirish", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (p.Smena.Xabar.Length > 0) MessageBox.Show(kdt, p.Smena.Xabar, "MebeliX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ochiqYordamchi = Bitta(ochiqYordamchi, () => new YordamchiOyna(p.Smena), f2 => Xavfsiz(IshlarniOch));   // keyin — ishlar navbati
            });
        }

        void IshlarniOch()
        {
            if (p.Ishlar == null) return;
            ochiqIshlar = Bitta(ochiqIshlar, () => new IshlarOyna(p, kdt), null);
        }

        /// <summary>Oynani modal EMAS ochadi (KDT oynasi egasi — uning ustida turadi, lekin KDT ishlashda davom etadi).
        /// Shu turdagi oyna ochiq bo'lsa — faqat oldinga chiqaradi.</summary>
        Form Bitta(Form joriy, Func<Form> yarat, Action<Form> yopilganda)
        {
            if (joriy != null && !joriy.IsDisposed) { joriy.Activate(); return joriy; }
            var f = yarat();
            f.FormClosed += (o, e) => { Xavfsiz(() => { if (yopilganda != null) yopilganda(f); }); Yangila(); };
            f.Show(kdt);
            return f;
        }

        /// <summary>MES so'rovi fon oqimida, natija KDT UI oqimida.</summary>
        void Fonda(Func<bool> ish, Action<bool> keyin)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = false;
                try { ok = ish(); } catch (Exception x) { Jurnal.Yoz("MES amali: " + x.Message); }
                UIda(() => Xavfsiz(() => { if (keyin != null) keyin(ok); Yangila(); }));
            });
        }

        static Control TopMaydon(Control c, string nom)
        {
            foreach (Control x in c.Controls) { if (x.Name == nom) return x; var r = TopMaydon(x, nom); if (r != null) return r; }
            return null;
        }

        static ToolStrip AsboblarPaneli(Control c)
        {
            foreach (Control x in c.Controls)
            {
                var t = x as ToolStrip;
                if (t != null && !(t is MenuStrip) && !(t is StatusStrip)) return t;
                var r = AsboblarPaneli(x); if (r != null) return r;
            }
            return null;
        }

        public void UIda(Action a) { try { if (kdt.IsHandleCreated) kdt.BeginInvoke(a); } catch { } }

        public void Yangila()
        {
            try { YangilaIchki(); } catch (Exception x) { Jurnal.Yoz("Oyna.Yangila: " + x.Message); }
        }

        void YangilaIchki()
        {
            if (smenaBelgi != null && p.Smena != null)
            {
                int nav = p.Mes != null ? p.Mes.NavbatSoni : 0;
                long ish = p.Hisob != null ? p.Hisob.NavbatSoni : 0;
                bool faol = p.Mes != null && p.Mes.Faol;
                bool tasdiq = p.Arra != null && p.Arra.TasdiqKutilmoqda;
                smenaBelgi.Text = p.Smena.Qisqa() + (nav > 0 ? "   ⚠ " + nav + " chek kutmoqda" : "") +
                                  (!faol && ish > 0 ? "   ⚠ MES siz ish: " + ish + " yozuv" : "") +
                                  (tasdiq ? "   ⚠ arra almashtirildi — MES admin tasdig'i kutilmoqda" : "");
                smenaBelgi.ForeColor = !faol || p.Mes.SmenaYopilgan || p.Smena.Arrachi == null || nav > 0 || tasdiq ? Color.OrangeRed : Color.LightGreen;
            }
            if (ishlarBelgi != null && p.Ishlar != null)
            {
                int n = p.Ishlar.Royxat().Count;
                ishlarBelgi.Text = "📋 Ishlar navbati" + (n > 0 ? " (" + n + ")" : "");
                ishlarBelgi.ForeColor = p.Mes != null && p.Mes.Faol ? Color.White : Color.Silver;
            }
            if (bosimBelgi == null) return;
            var b = p.Bosim;
            if (!p.Soz.BosimYoqilgan || b == null) { bosimBelgi.Text = ""; return; }
            if (p.Soz.BosimRejim == "ochiq") { bosimBelgi.Text = "● Bosim: o'chiq"; bosimBelgi.ForeColor = Color.Silver; return; }
            if (!b.Ulangan) { bosimBelgi.Text = "● Rele yo'q"; bosimBelgi.ForeColor = Color.OrangeRed; return; }
            bosimBelgi.Text = "● Давление " + (b.Joriy == 0 ? "—" : b.Joriy + " " + (b.Joriy == 1 ? p.Soz.Bosim1Nomi : p.Soz.Bosim2Nomi)) + (p.Soz.BosimRejim == "avto" ? " (авто)" : " (ручн.)");
            bosimBelgi.ForeColor = b.Joriy == 2 ? Color.Gold : Color.LightGreen;
            bosimBelgi.ToolTipText = "MebeliX: " + b.Sabab + "  ·  " + b.Port;
        }

        static readonly string[][] BOSIM_BANDLARI =
        {
            new[] { "avto", "Avto (sozlamalar bo'yicha)" }, new[] { "1", "Qo'lda: Давление 1 — rele O'CHIQ" },
            new[] { "2", "Qo'lda: Давление 2 — rele YONIQ" }, new[] { "ochiq", "Bosim funksiyasini o'chirish" }
        };

        void BosimRejimi(string k)
        {
            try
            {
                p.Soz.BosimRejim = k; p.Soz.Saqla();
                Jurnal.Yoz("Bosim rejimi (operator): " + k);
                if (p.Bosim != null) { if (k != "ochiq" && p.Soz.BosimYoqilgan && !p.Bosim.Ulangan) p.Bosim.Ulan(); p.Bosim.Qaror(); }
                Yangila();
                KartaYangila();
            }
            catch (Exception x) { Jurnal.Yoz("Bosim menyusi: " + x.Message); }
        }

        // ------------------------------------------------------------------ bosim kartasi (KDT «Авто» tugmalari ostida)
        void KartaniQur()
        {
            if (!p.Soz.BosimKarta) { Jurnal.Yoz("Bosim kartasi o'chiq (BosimKarta=0)"); return; }
            var t = podrezkaTugma ?? TopMaydon(kdt, "btnAutoStart");
            if (t == null || t.Parent == null) { Jurnal.Yoz("Bosim kartasi: KDT tugmalari (btnScoringSaw / btnAutoStart) topilmadi — karta qo'yilmadi"); return; }
            var ota = t.Parent;
            kartaTugma = t;
            karta = new BosimKarta { Visible = false };
            karta.Click += (o, e) => Xavfsiz(() =>
            {
                var m = new ContextMenuStrip { Font = new Font("Segoe UI", 11f) };
                foreach (var r in BOSIM_BANDLARI)
                {
                    string k = r[0];
                    var it = new ToolStripMenuItem(r[1]) { Checked = p.Soz.BosimRejim == k };
                    it.Click += (o2, e2) => BosimRejimi(k);
                    m.Items.Add(it);
                }
                m.Closed += (o2, e2) => { try { m.BeginInvoke(new Action(m.Dispose)); } catch { } };
                m.Show(karta, new Point(Math.Max(0, karta.Width / 2 - 120), karta.Height));
            });
            // konteyner har soniya KartaJoyi da tanlanadi (tugmalar paneli yoki uning ota paneli; Table/FlowLayoutPanel ga QO'SHILMAYDI)
            var zanjir = new System.Text.StringBuilder();
            for (Control c = ota; c != null && zanjir.Length < 900; c = c.Parent)
                zanjir.Append(c == ota ? "" : " <- ").Append(Nom(c)).Append(" ").Append(c.GetType().Name).Append(" ").Append(c.ClientSize.Width).Append("x").Append(c.ClientSize.Height)
                      .Append(c.Dock != DockStyle.None ? " dock=" + c.Dock : "");
            Jurnal.Yoz("Bosim kartasi: KDT tugmasi " + Nom(t) + " " + t.Width + "x" + t.Height + "; konteynerlar: " + zanjir);
            kartaTaymer.Tick += (o, e) => Xavfsiz(KartaYangila);
            kartaTaymer.Start();
            KartaYangila();
        }

        static string Nom(Control c) { return string.IsNullOrEmpty(c.Name) ? "(nomsiz)" : c.Name; }

        /// <summary>KDT tugmalari ostidagi bo'sh joy. Avval tugmalar paneli, keyin uning ota panellari (3 darajagacha;
        /// Table/FlowLayoutPanel ga qo'shilmaydi — KDT joylashuvi o'zgarmasin). Joy: tugmalar eni bo'yicha, eng pastki tugmadan
        /// 8 px pastda; pastdan birinchi ko'rinadigan KDT boshqaruvigacha. Hech bir ko'rinadigan KDT boshqaruvi bilan ustma-ust
        /// tushmaydi (faqat fon bo'lgan panellar ustida). Har soniya qayta hisoblanadi. Joy yetmasa — null.</summary>
        Control KartaJoyi(out Rectangle joy)
        {
            joy = Rectangle.Empty;
            var guruh = kartaTugma.Parent;
            var sabab = new System.Text.StringBuilder();
            if (guruh == null) return null;
            Rectangle bb = Rectangle.Empty;
            foreach (Control c in guruh.Controls)
            {
                if (c == karta || !c.Visible) continue;
                var e = c.RectangleToScreen(c.ClientRectangle);
                bb = bb.IsEmpty ? e : Rectangle.Union(bb, e);
            }
            if (bb.IsEmpty) return null;
            int daraja = 0;
            for (Control h = guruh; h != null && daraja < 4 && !(h is Form); h = h.Parent, daraja++)
            {
                if (h is FlowLayoutPanel || h is TableLayoutPanel) { sabab.Append(" | ").Append(Nom(h)).Append(" ").Append(h.GetType().Name).Append(": layout"); continue; }
                var hc = h.RectangleToScreen(h.ClientRectangle);
                int L = Math.Max(bb.Left, hc.Left + 2), R = Math.Min(bb.Right, hc.Right - 2), T = bb.Bottom + 8, B = hc.Bottom - 6;
                string tosiq = null;
                if (B - T >= 56 && R - L >= 220) Tosiqlar(h, new Rectangle(L, T, R - L, B - T), ref B, ref tosiq);
                int bo = Math.Min(110, B - T), en = R - L;
                if (tosiq == null && bo >= 56 && en >= 220)
                {
                    joy = h.RectangleToClient(new Rectangle(L, T, en, bo));
                    string log = "Bosim kartasi joyi: " + joy.X + "," + joy.Y + " " + joy.Width + "x" + joy.Height + " (konteyner " + Nom(h) + " " + h.GetType().Name
                        + " " + h.ClientSize.Width + "x" + h.ClientSize.Height + (h == guruh ? ", tugmalar paneli" : ", tugmalar panelidan " + daraja + " daraja yuqori") + ")";
                    if (log != kartaLog) { kartaLog = log; Jurnal.Yoz(log); }
                    return h;
                }
                sabab.Append(" | ").Append(Nom(h)).Append(" ").Append(h.GetType().Name).Append(" ").Append(h.ClientSize.Width).Append("x").Append(h.ClientSize.Height)
                     .Append(": ").Append(tosiq ?? ("joy " + en + "x" + Math.Max(0, B - T) + " yetmaydi"));
            }
            string yoq = "Bosim kartasi: KDT tugmalari ostida joy yo'q — karta ko'rsatilmaydi. Tugmalar (ekran) " + bb.X + "," + bb.Y + " " + bb.Width + "x" + bb.Height + sabab;
            if (yoq != kartaLog) { kartaLog = yoq; Jurnal.Yoz(yoq.Length > 1800 ? yoq.Substring(0, 1800) : yoq); }
            return null;
        }

        /// <summary>`joy` (ekran) bilan kesishgan ko'rinadigan KDT boshqaruvlari: joyni to'liq o'z ichiga olgan ichki boshqaruvli panel —
        /// fon (ichiga qaraladi); joydan pastda boshlanadigani — joy pastini qisqartiradi; joyning tepasida turgani — joy yo'q (tosiq).</summary>
        void Tosiqlar(Control ota, Rectangle joy, ref int past, ref string tosiq)
        {
            foreach (Control c in ota.Controls)
            {
                if (tosiq != null) return;
                if (c == karta || !c.Visible) continue;
                var e = c.RectangleToScreen(c.ClientRectangle);
                var j = new Rectangle(joy.X, joy.Y, joy.Width, Math.Max(0, past - joy.Y));
                if (!e.IntersectsWith(j)) continue;
                if (c.Controls.Count > 0 && (e.Contains(j) || c.Contains(kartaTugma))) { Tosiqlar(c, joy, ref past, ref tosiq); continue; }
                if (e.Top > joy.Top) past = Math.Min(past, e.Top - 6);
                else tosiq = "to'siq " + Nom(c) + " " + c.GetType().Name + " [" + e.X + "," + e.Y + " " + e.Width + "x" + e.Height + "]";
            }
        }

        void KartaYangila()
        {
            if (karta == null || karta.IsDisposed || kartaTugma == null || kartaTugma.IsDisposed || kartaTugma.Parent == null) return;
            var b = p.Bosim;
            bool kerak = p.Soz.Yoqilgan && p.Soz.BosimYoqilgan && p.Soz.BosimKarta && b != null && kartaTugma.Parent.Visible;
            Rectangle joy = Rectangle.Empty;
            var ota = kerak ? KartaJoyi(out joy) : null;
            if (ota == null || joy.IsEmpty) { if (karta.Visible) karta.Visible = false; return; }
            if (karta.Parent != ota)
            {
                karta.Visible = false;
                ota.Controls.Add(karta);
                kartaOta = ota;
                Jurnal.Yoz("Bosim kartasi konteyneri: " + Nom(ota) + " " + ota.GetType().Name);
            }
            if (karta.Bounds != joy) karta.Bounds = joy;
            string sar, sab; Color c;
            if (p.Soz.BosimRejim == "ochiq")
            { sar = "Давление: функция выключена"; sab = "Нажмите: Авто / Давление 1 / Давление 2"; c = Color.Silver; }
            else if (!b.Ulangan)
            { sar = "Давление: реле не подключено"; sab = (string.IsNullOrEmpty(b.Port) ? "" : b.Port + " · ") + "нажмите, чтобы выбрать режим"; c = Color.OrangeRed; }
            else
            {
                sar = "Давление " + (b.Joriy == 0 ? "—" : b.Joriy + " · " + (b.Joriy == 1 ? p.Soz.Bosim1Nomi : p.Soz.Bosim2Nomi)) + (p.Soz.BosimRejim == "avto" ? "  (АВТО)" : "  (ручн.)");
                sab = b.Sabab ?? "";
                c = b.Joriy == 2 ? Color.FromArgb(0xF0, 0xB0, 0x00) : b.Joriy == 1 ? Color.FromArgb(0x2E, 0xA0, 0x4A) : Color.Gray;
            }
            string tex = p.Qatlam != null ? p.Qatlam.JoriyListMatni ?? "" : "";
            if (sar != karta.Sarlavha || sab != karta.Sabab || tex != karta.Tekstura || c != karta.Doira)
            { karta.Sarlavha = sar; karta.Sabab = sab; karta.Tekstura = tex; karta.Doira = c; karta.Invalidate(); }
            if (!karta.Visible)
            {
                karta.Visible = true;
                // tugmalar panelida — KDT tugmalari ORTIDA; ota panelda — tugmalar paneli fonining ustida (ko'rinadigan KDT boshqaruvi bilan
                // ustma-ust tushmasligi KartaJoyi da tekshirilgan)
                if (karta.Parent == kartaTugma.Parent) karta.SendToBack(); else karta.BringToFront();
            }
        }

        DateTime ochiq = DateTime.MinValue;

        void SozlamaOch()
        {
            try
            {
                if ((DateTime.Now - ochiq).TotalMinutes > 10)
                {
                    using (var po = new ParolOyna())
                    {
                        if (po.ShowDialog(kdt) != DialogResult.OK) return;
                        if (po.Kod != p.Soz.Parol) { MessageBox.Show(kdt, "Parol noto'g'ri", "MebeliX", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    }
                    ochiq = DateTime.Now;
                }
                using (var f = new SozlamaOyna(p)) f.ShowDialog(kdt);
                Yangila();
            }
            catch (Exception x) { Jurnal.Yoz("Sozlama oynasi: " + x); }
        }
    }

    class ParolOyna : Form
    {
        readonly TextBox t = new TextBox { UseSystemPasswordChar = true, Font = new Font("Segoe UI", 18), Width = 260 };
        public string Kod { get { return t.Text; } }
        public ParolOyna()
        {
            Text = "MebeliX qo'shimcha — parol"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(300, 420); Font = new Font("Segoe UI", 12);
            t.Location = new Point(20, 15); Controls.Add(t);
            string[] k = { "7", "8", "9", "4", "5", "6", "1", "2", "3", "C", "0", "OK" };
            for (int i = 0; i < k.Length; i++)
            {
                string s = k[i];
                var b = new Button { Text = s, Size = new Size(80, 70), Location = new Point(20 + (i % 3) * 88, 70 + (i / 3) * 78), Font = new Font("Segoe UI", 18, FontStyle.Bold) };
                b.Click += (o, e) => { if (s == "OK") { DialogResult = DialogResult.OK; Close(); } else if (s == "C") t.Text = ""; else t.Text += s; };
                Controls.Add(b);
            }
            AcceptButton = null;
            t.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); } };
        }
    }

    class SozlamaOyna : Form
    {
        readonly Plagin p;
        public SozlamaOyna(Plagin plagin)
        {
            p = plagin; var s = p.Soz;
            Text = "MebeliX qo'shimcha " + Plagin.Versiya + " — sozlamalar (MebeliX mulki; KDT o'zgartirilmaydi)";
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(900, 760); Font = new Font("Segoe UI", 11);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            int y = 12;
            Func<string, bool, CheckBox> belgi = (m, v) => { var c = new CheckBox { Text = m, Checked = v, AutoSize = true, Location = new Point(16, y) }; Controls.Add(c); y += 32; return c; };
            Func<string, string, int, TextBox> maydon = (m, v, w) =>
            {
                Controls.Add(new Label { Text = m, AutoSize = true, Location = new Point(16, y + 4) });
                var t = new TextBox { Text = v, Width = w, Location = new Point(330, y) }; Controls.Add(t); y += 34; return t;
            };
            // Tanlov maydoni (stanok 17.12: matn maydoniga noto'g'ri yozilgan qiymat jimgina saqlanmas edi) — faqat ro'yxatdagi qiymat
            Func<string, string, string[], ComboBox> tanlov = (m, v, qiymatlar) =>
            {
                Controls.Add(new Label { Text = m, AutoSize = true, Location = new Point(16, y + 4) });
                var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Location = new Point(330, y) };
                c.Items.AddRange(qiymatlar);
                int i = Array.IndexOf(qiymatlar, (v ?? "").Trim().ToLowerInvariant()); c.SelectedIndex = i >= 0 ? i : 0;
                Controls.Add(c); y += 34; return c;
            };
            Action<string> sarlavha = m => { Controls.Add(new Label { Text = m, AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold), ForeColor = Color.FromArgb(30, 64, 120), Location = new Point(12, y + 6) }); y += 34; };
            var ic = CultureInfo.InvariantCulture;

            sarlavha("Kesish xaritasi");
            var cRang = belgi("MebeliX ranglari (sariq — kesilyapti, yashil — tayyor, binafsha — nostandart, firuza — omborga, jigarrang — ombordan qoldiq)", s.RangYoqilgan);
            var cOq = belgi("Arraga tiqish tomoni — miltillovchi ko'rsatkich", s.KorsatkichYoqilgan);
            var tTeks = tanlov("Tekstura chiziqlari: avto / hammasi / ochiq", s.TeksturaChiziq, new[] { "avto", "hammasi", "ochiq" });
            var tStd = maydon("Butun list o'lchamlari (UxE; «;» bilan)", s.StandartListlar, 300);   // «ombordan» rangi bunday listga chizilmaydi
            sarlavha("Prijim bosimi (rele -> klapan -> 2 regulyator)");
            var cBosim = belgi("Bosim funksiyasi yoqilgan (o'chirilsa rele hech qachon yoqilmaydi)", s.BosimYoqilgan);
            var cKarta = belgi("Bosim kartasi KDT «Авто» tugmalari ostida (yoqish — KDT qayta ochilganda)", s.BosimKarta);
            var tRejim = tanlov("Rejim (1 = rele o'chiq, 2 = yoniq)", s.BosimRejim, new[] { "avto", "1", "2", "ochiq" });
            Controls.Add(new Label { Text = "Avto qoidalar (tartib bilan; qatorning berilgan barcha shartlari bajarilsa — natija; bo'sh/0 — tekshirilmaydi):", AutoSize = true, Location = new Point(16, y + 4) }); y += 28;
            var jad = new DataGridView
            {
                Location = new Point(16, y), Size = new Size(860, 190), AllowUserToAddRows = true, AllowUserToDeleteRows = true,
                RowHeadersWidth = 28, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Font = new Font("Segoe UI", 10)
            };
            jad.Columns.Add(new DataGridViewCheckBoxColumn { Name = "yoq", HeaderText = "Yoq", FillWeight = 30 });
            jad.Columns.Add("nomi", "Qoida nomi");
            jad.Columns.Add("mat", "Material nomida (so'zlar ';')");
            jad.Columns.Add("qal", "Qalinlik ≤ mm");
            jad.Columns.Add("eni", "Balka ostidagi eni < mm");
            var natCol = new DataGridViewComboBoxColumn { Name = "nat", HeaderText = "Natija", FillWeight = 60 };
            natCol.Items.AddRange("2", "1");
            jad.Columns.Add(natCol);
            jad.Columns["nomi"].FillWeight = 90; jad.Columns["mat"].FillWeight = 160; jad.Columns["qal"].FillWeight = 60; jad.Columns["eni"].FillWeight = 70;
            foreach (var q in s.Qoidalar)
                jad.Rows.Add(q.Yoqilgan, q.Nomi, q.Material, q.QalinlikMax > 0 ? q.QalinlikMax.ToString(ic) : "", q.EniMax > 0 ? q.EniMax.ToString(ic) : "", q.Natija.ToString());
            jad.DefaultValuesNeeded += (o, e) => { e.Row.Cells["yoq"].Value = true; e.Row.Cells["nat"].Value = "2"; };
            jad.DataError += (o, e) => { e.ThrowException = false; };
            Controls.Add(jad); y += 198;
            var tCom = maydon("Rele porti (bo'sh = CH340 avto)", s.ReleCom, 120);
            var cTesk = belgi("Rele YONIQ = Давление 2 (past)", s.Bosim2ReleYoniq);
            sarlavha("Arralar (kesish masofasi bo'yicha almashtirish)");
            var cArra = belgi("Arralar hisobi va ogohlantirish yoqilgan", s.ArraYoqilgan);
            var tLimA = maydon("Asosiy (katta) arra chegarasi, m (0 = o'chiq)", s.LimitAsosiy.ToString(ic), 120);
            var tLimP = maydon("Podrezka (kichik) arra chegarasi, m", s.LimitPodrezka.ToString(ic), 120);
            var tOra = maydon("Ogohlantirish qayta chiqishi (son)", s.OgohOraliq.ToString(), 80);
            var tBir = tanlov("   birligi: soniya / daqiqa", s.OgohBirlik, new[] { "daqiqa", "soniya" });
            var tPzm = tanlov("Podrezka metraji: avto / doim / hech", s.PodrezkaManba, new[] { "doim", "avto", "hech" });
            var arraHolat = new Label { AutoSize = true, Location = new Point(16, y + 4), ForeColor = Color.DimGray };
            Action arraYoz = () => { if (p.Arra != null) arraHolat.Text = "Hozir: asosiy " + p.Arra.AsosiyM.ToString("0") + " m (" + p.Arra.AsosiyAlmashgan.ToString("dd.MM.yyyy") + " dan)   ·   podrezka " + p.Arra.PodrezkaM.ToString("0") + " m (" + p.Arra.PodrezkaAlmashgan.ToString("dd.MM.yyyy") + " dan)"; };
            arraYoz(); Controls.Add(arraHolat); y += 30;
            var almA = new Button { Text = "Asosiy arra almashtirildi", Size = new Size(260, 36), Location = new Point(16, y) };
            var almP = new Button { Text = "Podrezka almashtirildi", Size = new Size(260, 36), Location = new Point(290, y) };
            Controls.Add(almA); Controls.Add(almP); y += 46;
            almA.Click += (o, e) => { try { if (p.Arra != null && MessageBox.Show(this, "Asosiy arra almashtirildimi? Hisoblagich nolga tushadi.", "MebeliX", MessageBoxButtons.YesNo) == DialogResult.Yes) { p.Arra.Almashtirildi(true); arraYoz(); } } catch (Exception x) { Jurnal.Yoz("Arra: " + x.Message); } };
            almP.Click += (o, e) => { try { if (p.Arra != null && MessageBox.Show(this, "Podrezka almashtirildimi? Hisoblagich nolga tushadi.", "MebeliX", MessageBoxButtons.YesNo) == DialogResult.Yes) { p.Arra.Almashtirildi(false); arraYoz(); } } catch (Exception x) { Jurnal.Yoz("Arra: " + x.Message); } };
            sarlavha("MebeliX MES");
            var cMes = belgi("Kesilgan detalni MES ga yozish", s.MesYoqilgan);
            var cChek = belgi("MES chekini chiqarish", s.MesChek);
            var cLokal = belgi("Har kesilgan detalga stanokda MES cheki (MES siz / begona fayl; MES o'chiq bo'lsa ham)", s.ChekLokal);
            var tChPr = maydon("Chek printeri (bo'sh = avtomatik)", s.ChekPrinter, 400);
            var tStNom = maydon("Stanok nomi (chekda)", s.StanokNomi, 200);
            var tUrl = maydon("MES manzili", s.MesUrl, 400);

            var holat = new Label
            {
                AutoSize = false, Size = new Size(860, 84), Location = new Point(16, y + 4), ForeColor = Color.DimGray,
                Text = "Rele: " + (p.Bosim != null && p.Bosim.Ulangan ? p.Bosim.Port + ", Давление " + p.Bosim.Joriy + " — " + p.Bosim.Sabab : (p.Bosim != null ? p.Bosim.Xato : "o'chiq")) +
                       "\nMES: " + (p.Mes != null && p.Mes.Faol ? "yoqiq (arrachi kirgan)" : "o'chiq (arrachi kirmagan)") + ", chek navbatida " + (p.Mes != null ? p.Mes.NavbatSoni : 0) +
                       ", ish jurnali navbatida " + (p.Hisob != null ? p.Hisob.NavbatSoni : 0) + (p.Mes != null && p.Mes.OxirgiXato.Length > 0 ? ", oxirgi xato: " + p.Mes.OxirgiXato : "") +
                       (p.Cheklar != null ? "\nStanok cheki: " + p.Cheklar.Chiqdi + " ta chiqdi" + (p.Cheklar.Printer.Length > 0 ? " (" + p.Cheklar.Printer + ")" : "") + (p.Cheklar.OxirgiXato.Length > 0 ? ", xato: " + p.Cheklar.OxirgiXato : "") : "") +
                       "\nXarita panellari: " + (p.Qatlam != null ? p.Qatlam.UlanishSoni : 0) + "  ·  Ish fayli: " + System.IO.Path.GetFileName(p.IshFayli)
            };
            Controls.Add(holat); y += 92;

            var saqla = new Button { Text = "Saqlash", Size = new Size(140, 40), Location = new Point(16, y) };
            var rele = new Button { Text = "Releni qayta ulash", Size = new Size(200, 40), Location = new Point(170, y) };
            var sinov = new Button { Text = "Sinov cheki", Size = new Size(160, 40), Location = new Point(384, y) };
            var yop = new Button { Text = "Yopish", Size = new Size(120, 40), Location = new Point(760, y) };
            Controls.Add(saqla); Controls.Add(rele); Controls.Add(sinov); Controls.Add(yop);
            // Printer va chek ko'rinishini tekshirish (o'rnatishda): jurnalga yozilmaydi, MES ga bormaydi
            sinov.Click += (o, e) =>
            {
                try
                {
                    if (p.Cheklar == null) return;
                    p.Cheklar.Chiqar(new ChekMalumot
                    {
                        Qr = Chek.Prefiks + "SINOV", Seq = 0, Vaqt = DateTime.Now, Stanok = s.StanokNomi, Uzunlik = 600, Eni = 400,
                        Material = "SINOV CHEKI", Qalinlik = 16, Fayl = "MebeliX sinov.xml", Mesniki = false, MesSiz = false,
                        Label = 1, Nom = "Sinov detal", Loyiha = "MebeliX sinov cheki",
                    });
                    Jurnal.Yoz("Sinov cheki yuborildi");
                    MessageBox.Show(this, "Sinov cheki printerga yuborildi." + (p.Cheklar.OxirgiXato.Length > 0 ? "\nOxirgi xato: " + p.Cheklar.OxirgiXato : ""), "MebeliX");
                }
                catch (Exception x) { Jurnal.Yoz("Sinov cheki: " + x.Message); }
            };
            saqla.Click += (o, e) => { try { Saqla(); } catch (Exception x) { Jurnal.Yoz("Saqlash: " + x.Message); } };
            rele.Click += (o, e) => { try { if (p.Bosim != null) { p.Bosim.Ulan(); p.Bosim.Qaror(); } } catch (Exception x) { Jurnal.Yoz("Rele: " + x.Message); } };
            yop.Click += (o, e) => Close();
            AutoScroll = true; ClientSize = new Size(920, Math.Min(y + 56, 940));
            saqlaAmal = () =>
            {
                double d;
                s.RangYoqilgan = cRang.Checked; s.KorsatkichYoqilgan = cOq.Checked;
                s.BosimYoqilgan = cBosim.Checked; s.BosimRejim = tRejim.Text.Trim().ToLowerInvariant(); s.BosimKarta = cKarta.Checked;
                var yangi = new System.Collections.Generic.List<Qoida>();
                foreach (DataGridViewRow r in jad.Rows)
                {
                    if (r.IsNewRow) continue;
                    Func<string, string> c = n => Convert.ToString(r.Cells[n].Value ?? "").Trim();
                    var q = new Qoida { Yoqilgan = r.Cells["yoq"].Value is bool && (bool)r.Cells["yoq"].Value, Nomi = c("nomi"), Material = c("mat"), Natija = c("nat") == "1" ? 1 : 2 };
                    if (double.TryParse(c("qal").Replace(',', '.'), NumberStyles.Any, ic, out d)) q.QalinlikMax = d;
                    if (double.TryParse(c("eni").Replace(',', '.'), NumberStyles.Any, ic, out d)) q.EniMax = d;
                    if (q.Material.Length == 0 && q.QalinlikMax <= 0 && q.EniMax <= 0) continue;     // shartsiz qator saqlanmaydi
                    if (q.Nomi.Length == 0) q.Nomi = "Qoida " + (yangi.Count + 1);
                    yangi.Add(q);
                }
                s.Qoidalar = yangi;
                s.ReleCom = tCom.Text.Trim(); s.Bosim2ReleYoniq = cTesk.Checked;
                s.MesYoqilgan = cMes.Checked; s.MesChek = cChek.Checked; s.ChekLokal = cLokal.Checked; s.MesUrl = tUrl.Text.Trim();
                s.ChekPrinter = tChPr.Text.Trim(); if (tStNom.Text.Trim().Length > 0) s.StanokNomi = tStNom.Text.Trim();
                s.ArraYoqilgan = cArra.Checked;
                if (double.TryParse(tLimA.Text.Replace(',', '.'), NumberStyles.Any, ic, out d)) s.LimitAsosiy = d;
                if (double.TryParse(tLimP.Text.Replace(',', '.'), NumberStyles.Any, ic, out d)) s.LimitPodrezka = d;
                int ora; if (int.TryParse(tOra.Text.Trim(), out ora) && ora > 0) s.OgohOraliq = ora;
                var bir = tBir.Text.Trim().ToLowerInvariant(); if (bir == "soniya" || bir == "daqiqa") s.OgohBirlik = bir;
                var pzm = tPzm.Text.Trim().ToLowerInvariant(); if (pzm == "avto" || pzm == "doim" || pzm == "hech") s.PodrezkaManba = pzm;
                var tks = tTeks.Text.Trim().ToLowerInvariant(); if (tks == "avto" || tks == "hammasi" || tks == "ochiq") s.TeksturaChiziq = tks;
                s.StandartListlar = tStd.Text.Trim();
                s.Saqla();
                if (p.Qatlam != null) { p.Qatlam.RanglarniQoy(s.RangYoqilgan); p.Qatlam.HammasiniYangila(); }
                if (p.Bosim != null) { if (s.BosimYoqilgan && !p.Bosim.Ulangan) p.Bosim.Ulan(); p.Bosim.Joriy = 0; p.Bosim.Qaror(); }
                ozgardi = false;
                Jurnal.Yoz("Sozlamalar saqlandi");
                MessageBox.Show(this, "Saqlandi", "MebeliX");
            };
            // Saqlanmagan o'zgarish bilan yopilsa — so'raladi (stanok 17.12: «Saqlash» bosilmay oyna yopilgan)
            foreach (Control c in Controls)
            {
                if (c is TextBox) c.TextChanged += (o, e) => ozgardi = true;
                else if (c is CheckBox) ((CheckBox)c).CheckedChanged += (o, e) => ozgardi = true;
                else if (c is ComboBox) ((ComboBox)c).SelectedIndexChanged += (o, e) => ozgardi = true;
            }
            jad.CellValueChanged += (o, e) => ozgardi = true;
            jad.RowsRemoved += (o, e) => ozgardi = true;
            FormClosing += (o, e) =>
            {
                if (!ozgardi) return;
                var j = MessageBox.Show(this, "Sozlamalar o'zgardi, lekin saqlanmadi. Saqlansinmi?", "MebeliX", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (j == DialogResult.Cancel) { e.Cancel = true; return; }
                if (j == DialogResult.Yes) { try { Saqla(); } catch (Exception x) { Jurnal.Yoz("Saqlash: " + x.Message); e.Cancel = true; } }
                else Jurnal.Yoz("Sozlamalar oynasi saqlanmasdan yopildi");
            };
        }

        bool ozgardi;

        readonly Action saqlaAmal;
        void Saqla() { saqlaAmal(); }
    }
}
