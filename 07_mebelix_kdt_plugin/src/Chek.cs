// MebeliX qo'shimcha — har kesilgan detalga chek (egasining qarori 2026-12-17):
//   «MES tizimidagi ish kesilsa ham, alohida tizimsiz kesilsa ham chek chiqsin va har birining id si tizimga yozilsin —
//    muammo bo'lsa detallar bo'yicha tizimda qaytadan chiqarib, cheklarini yopishtirib berishimiz kerak».
//   «Bizga o'zimizni chek kerak — MES cheki (MX kroyda qanday chiqsa). MES yoqilmasdan ishlansa ham stanokdan MES tizimimiz
//    qabul qiladigan chek chiqishi kerak.»
//  * MES yoqiq + MES detali — chekni MES chiqaradi (skan + print_label, MesKlient, agent). Qolgan HAMMA holatda chekni shu yer
//    chiqaradi: MES siz (arrachi kirmagan yoki MES o'chiq) yoki begona fayl (fleshka, Telegram).
//  * MES detali: chek — MES ning O'ZI chizgan chek (MES ochiq paytda oldindan yuklangan PNG, `kdt-cheklar-oldindan`); sanani
//    plagin kesilgan vaqt bilan qo'shadi. QR — o'sha MES nusxasi, keyingi postlar uni odatdagidek skanlaydi.
//    PNG yo'q bo'lsa — quyidagi maket (MES cheki bilan bir xil joylashuv), QR baribir MES nusxasiniki (keshdan).
//  * Begona fayl / MES nusxasi topilmadi: MES cheki maketi, QR `MXKDT:<yozuv id>` (MES uni /kdt-cheklar da topadi).
//  * Maket MES `services/labels.py` (render_label_png) bilan bir xil: 80×60 mm, 203 dpi (640×480), Arial, 1-bit; logo,
//    N<label>, ID, loyiha, o'lcham, nom, material, sana, QR 16 mm (40;1 mm), o'ngda eskiz. Server `kdt_ish/chek.py` ham shunday.
//  * Chop etish alohida fon oqimida (KDT hech qachon kutmaydi). Printer: sozlamadagi ChekPrinter yoki tanish yorliq
//    printeri (godex, xprinter, gprinter, tsc, zebra, argox, postek — MES agenti bilan bir xil ro'yxat). `png:<papka>` —
//    printer o'rniga PNG fayl (stend sinovi).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Mebelix.KdtQoshimcha
{
    public class ChekMalumot
    {
        public string Qr = "", YozuvId = "", Stanok = "", Material = "", Fayl = "", Buyurtma = "", Arrachi = "";
        public long Seq;
        public DateTime Vaqt;
        public double Uzunlik, Eni, Qalinlik;
        public int Label;
        public bool Mesniki, MesSiz;
        // MES keshidan (bo'lsa): detal nomi, loyiha nomi, nusxa raqami / soni, tekstura; MES chizgan chek PNG fayli
        public string Nom = "", Loyiha = "", PngYol = "";
        public int No, Soni;
        public bool Tekstura;
        // Omborga qoladigan qoldiq cheki (egasi 18.12): MES «QOLDIQ» cheki maketi (labels.render_waste_label_png); ListNo — MES list raqami
        public bool Qoldiq;
        public int ListNo;
    }

    public class Chek
    {
        public const string Prefiks = "MXKDT:";
        static readonly string[] Rusumlar = { "godex", "xprinter", "gprinter", "tsc", "zebra", "argox", "postek" };
        const int Mm = 8, W = 640, H = 480;
        static readonly CultureInfo ic = CultureInfo.InvariantCulture;
        // MES logosi (assets/logo-black.png, labels._logo(176) — 22 mm, 1-bit), MES chekidagi bilan aynan bir xil
        const string LogoB64 = "iVBORw0KGgoAAAANSUhEUgAAALAAAAAwAQAAAACZfM0rAAAB80lEQVR42nWTO24UQRCGv64Z4UGycPOIINiBnJjMHm7CERwgIuRtEZHBDXDozD4AEg3sAewDYA/IgSWQ3DZGNEtPF8F4d/0YKvzUXY//rzLKUAjA0TD+z+s0jNthnIexH8YKnHL4tfzYnMghb+2pWMA5UPbbzCToPjHuyvP+V4dbVHEinQM8pq+gGCBNhE2UloSnyEVrMrDqpDkCAlNwgAVgVAlTWIZwcSZrpVbynchhD04WfTc8TMAxXdk9UgGqWozfTc0GHuqLU9rViFvjNS/69gFiK2reG+oxpKZIRTAZCEEq93gK3tL0AwIYBL/ssPuX9GujlBQTqh81tZvjTy+Fli3KCNBJZ8dGS8pGCNQIcHuRxGWRCJjzghQAWo3IS6qqjPVSiEkAbmFn7jXpDWnnTaNAiQK4lUVBAwgOUM6gYQo0m5tnuwgzb7ul9L3d+PVme3tvgtB4yChmhwdj/ox2tu4fIdBCApdAwzhXBp9ni3wDBL7V8sWem1YHiAaX4fg3d+PMywihcpTEFWteAQ0INgE8RffWb2UO9tb79QqFqh99Vn3y7udf/TAaqaqWVBk8NfiKWPp2lluB+h4AYX6OGlFlrdfzoJsJS8nCxHp+j5rMdRdUkJlal0Lzkqq/8ljRvKIa9FoSY+HmwF0+g/Iq/gckISAIZ26pYQAAAABJRU5ErkJggg==";

        readonly Sozlama soz;
        readonly object qulf = new object();
        readonly Queue<ChekMalumot> navbat = new Queue<ChekMalumot>();
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        DateTime printerXatoLog = DateTime.MinValue;
        public volatile string OxirgiXato = "";
        public volatile string Printer = "";
        public int Chiqdi;

        public Chek(Sozlama s)
        {
            soz = s;
            var t = new Thread(Aylana) { IsBackground = true, Name = "MebeliX-Chek" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        public int NavbatSoni { get { lock (qulf) return navbat.Count; } }

        /// <summary>Chekni navbatga qo'yadi (darhol qaytadi). Hech qachon istisno chiqarmaydi.</summary>
        public void Chiqar(ChekMalumot d)
        {
            if (d == null) return;
            lock (qulf) navbat.Enqueue(d);
            signal.Set();
        }

        void Aylana()
        {
            while (true)
            {
                signal.WaitOne(5000);
                while (true)
                {
                    ChekMalumot d;
                    lock (qulf) { if (navbat.Count == 0) break; d = navbat.Dequeue(); }
                    try { ChiqarHozir(d); }
                    catch (Exception x) { OxirgiXato = x.Message; Jurnal.Yoz("Chek № " + d.Seq + " chiqmadi: " + x.Message); }
                }
            }
        }

        void ChiqarHozir(ChekMalumot d)
        {
            using (var bmp = Tayyorla(d))
            {
                string pr = (soz.ChekPrinter ?? "").Trim();
                string turi = d.Qoldiq ? "qoldiq cheki" : string.IsNullOrEmpty(d.PngYol) ? "maket" : "MES cheki";
                if (pr.StartsWith("png:", StringComparison.OrdinalIgnoreCase))
                {
                    string papka = pr.Substring(4);
                    Directory.CreateDirectory(papka);
                    string f = Path.Combine(papka, "chek_" + d.Seq + "_" + DateTime.Now.ToString("HHmmssfff") + ".png");
                    bmp.Save(f, ImageFormat.Png);
                    File.WriteAllText(f + ".txt", d.Qr, new UTF8Encoding(false));
                    Printer = "png"; Interlocked.Increment(ref Chiqdi); OxirgiXato = "";
                    Jurnal.Yoz("Chek № " + d.Seq + " (" + turi + ") -> " + f);
                    return;
                }
                string nom = PrinterTop(pr);
                if (nom == null)
                {
                    OxirgiXato = pr.Length > 0 ? "Chek printeri topilmadi: " + pr : "Yorliq printeri topilmadi (godex/xprinter/…) — sozlamada ChekPrinter ni yozing";
                    if ((DateTime.Now - printerXatoLog).TotalMinutes >= 30) { printerXatoLog = DateTime.Now; Jurnal.Yoz(OxirgiXato + ". Printerlar: " + string.Join(", ", Printerlar())); }
                    return;
                }
                Bosib(bmp, nom);
                Printer = nom; Interlocked.Increment(ref Chiqdi); OxirgiXato = "";
                Jurnal.Yoz("Chek № " + d.Seq + " chiqdi (" + nom + ", " + turi + "): " + d.Qr);
            }
        }

        /// <summary>MES chizgan PNG bo'lsa — o'sha (sana qo'shiladi), aks holda MES maketi bo'yicha chiziladi.</summary>
        public static Bitmap Tayyorla(ChekMalumot d)
        {
            if (d.Qoldiq) return ChizQoldiq(d);
            if (!string.IsNullOrEmpty(d.PngYol))
                try { if (File.Exists(d.PngYol)) return MesPng(d); }
                catch (Exception x) { Jurnal.Yoz("MES cheki PNG o'qilmadi (" + d.PngYol + "): " + x.Message + " — maket chiziladi"); }
            return Chiz(d);
        }

        static List<string> Printerlar()
        {
            var r = new List<string>();
            try { foreach (string p in PrinterSettings.InstalledPrinters) r.Add(p); } catch { }
            return r;
        }

        static string PrinterTop(string nom)
        {
            var hammasi = Printerlar();
            if (nom.Length > 0) return hammasi.FirstOrDefault(p => string.Equals(p, nom, StringComparison.OrdinalIgnoreCase));
            return hammasi.FirstOrDefault(p => Rusumlar.Any(k => p.ToLowerInvariant().Contains(k)));
        }

        /// <summary>MES agenti bilan bir xil yo'l: qog'oz 80×60 mm, rasm chop etiladigan maydonga mos (nisbat saqlanadi).</summary>
        static void Bosib(Bitmap bmp, string printer)
        {
            using (var pd = new PrintDocument())
            {
                pd.PrinterSettings.PrinterName = printer;
                if (!pd.PrinterSettings.IsValid) throw new InvalidOperationException("printer ishlamayapti: " + printer);
                pd.DocumentName = "MebeliX chek";
                pd.PrintController = new StandardPrintController();      // «Chop etilmoqda» oynasi chiqmaydi
                pd.DefaultPageSettings.PaperSize = new PaperSize("MebeliX 80x60", 315, 236);   // 1/100 dyuym
                pd.DefaultPageSettings.Landscape = false;
                pd.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
                pd.OriginAtMargins = false;
                pd.PrintPage += (o, e) =>
                {
                    var g = e.Graphics;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    var pa = e.PageSettings.PrintableArea;
                    float k = Math.Min(pa.Width / bmp.Width, pa.Height / bmp.Height);
                    g.DrawImage(bmp, new RectangleF(0, 0, bmp.Width * k, bmp.Height * k));
                    e.HasMorePages = false;
                };
                pd.Print();
            }
        }

        // ------------------------------------------------------------------ chizish (MES labels.py render_label_png maketi)
        static Font Shrift(double mm, bool qalin) { return new Font("Arial", (int)(mm * Mm), qalin ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }

        static float Kenglik(Graphics g, string s, Font f) { return s.Length == 0 ? 0 : g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic).Width; }

        /// <summary>MES `text()` kabi: (x, y) mm, yuqori chap (la) / o'rta (ma) / o'ng (ra); max_mm — oxiridan kesiladi.</summary>
        static void Yoz(Graphics g, double x, double y, string t, double mm, bool qalin, char langar = 'l', double maxMm = 0)
        {
            if (string.IsNullOrEmpty(t)) return;
            using (var f = Shrift(mm, qalin))
            {
                if (maxMm > 0) while (t.Length > 0 && Kenglik(g, t, f) > maxMm * Mm) t = t.Substring(0, t.Length - 1);
                if (t.Length == 0) return;
                float w = Kenglik(g, t, f), px = (float)(x * Mm);
                if (langar == 'm') px -= w / 2; else if (langar == 'r') px -= w;
                g.DrawString(t, f, Brushes.Black, (int)px, (int)(y * Mm), StringFormat.GenericTypographic);
            }
        }

        static string Son(double v) { return Math.Abs(v - Math.Round(v)) < 1e-9 ? ((long)Math.Round(v)).ToString(ic) : v.ToString("0.###", ic); }

        static Bitmap logo;
        static Bitmap Logo()
        {
            if (logo == null)
                try { using (var m = new MemoryStream(Convert.FromBase64String(LogoB64))) using (var b = new Bitmap(m)) logo = new Bitmap(b); }
                catch { }
            return logo;
        }

        static Bitmap Bosh(out Graphics g)
        {
            var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
            bmp.SetResolution(203, 203);
            g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;   // termoprinter 1-bit: yumshatishsiz
            g.SmoothingMode = SmoothingMode.None;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            return bmp;
        }

        /// <summary>MES ning o'zi chizgan chek (sanasiz) + kesilgan vaqt MES chekidagi joyida.</summary>
        static Bitmap MesPng(ChekMalumot d)
        {
            Graphics g;
            var bmp = Bosh(out g);
            using (g)
            {
                using (var b = new Bitmap(d.PngYol)) g.DrawImage(b, new Rectangle(0, 0, W, H));
                double x, y, mm; NusxaKesh.SanaJoyi(Path.GetDirectoryName(d.PngYol), out x, out y, out mm);
                g.FillRectangle(Brushes.White, (int)((x - 24) * Mm), (int)((y - 0.3) * Mm), 24 * Mm + 4, (int)((mm + 1) * Mm));
                Yoz(g, x, y, d.Vaqt.ToString("yyyy.MM.dd HH:mm", ic), mm, false, 'r');
            }
            return bmp;
        }

        /// <summary>MES «QOLDIQ» cheki (labels.render_waste_label_png, 80×60): logo, katta «QOLDIQ» va QR matni, O'lcham (katta),
        /// Material, buyurtma · loyiha · list, sana; o'ngda 28 mm QR va uning matni. Omborchi bo'lakni shu o'lcham bo'yicha qidiradi.</summary>
        public static Bitmap ChizQoldiq(ChekMalumot d)
        {
            Graphics g;
            var bmp = Bosh(out g);
            using (g)
            {
                var lg = Logo();
                if (lg != null)
                {
                    int lw = 24 * Mm, lh = Math.Max(1, lg.Height * lw / lg.Width);      // MES: _paste_logo(width_mm=24, xy=(4, 2) mm)
                    g.DrawImage(lg, new Rectangle(4 * Mm, 2 * Mm, lw, lh));
                }
                else Yoz(g, 5, 2, "MEBELIX", 4.5, true);
                string qr = d.Qr ?? "";
                Yoz(g, 5, 13, "QOLDIQ", 4.2, true);
                Yoz(g, 5, 17.5, qr.Length > 18 ? qr.Substring(0, 18) : qr, 4.2, true, 'l', 42);      // QR (48 mm) ga tegmasin
                g.FillRectangle(Brushes.Black, 5 * Mm, 26 * Mm - 1, 41 * Mm, 2);
                Yoz(g, 5, 28.5, "O'lcham", 2.9, false);
                Yoz(g, 5, 32, Son(d.Uzunlik) + " x " + Son(d.Eni), 5.4, true);
                Yoz(g, 5, 41, "Material", 2.9, false);
                string mat = (d.Material ?? "").Trim();
                Yoz(g, 5, 44.5, mat.Length > 20 ? mat.Substring(0, 20) : mat, 3.6, true);
                string loyiha = (d.Loyiha ?? "").Length > 0 ? d.Loyiha : Path.GetFileNameWithoutExtension(d.Fayl ?? "");
                if (loyiha.Length > 12) loyiha = loyiha.Substring(0, 12);
                Yoz(g, 5, 51.5, (d.Buyurtma ?? "") + "  ·  " + loyiha + "  ·  list " + d.ListNo, 2.7, false, 'l', 47);
                Yoz(g, 46, 55.5, d.Vaqt.ToString("yyyy.MM.dd HH:mm", ic), 2.5, false, 'r');
                var q = Qr.Yasa(qr);
                int qrPx = 28 * Mm, modul = Math.Max(1, qrPx / q.Olcham), qw = modul * q.Olcham;
                int qx = 48 * Mm + (qrPx - qw) / 2, qy = 4 * Mm + (qrPx - qw) / 2;
                for (int r = 0; r < q.Olcham; r++)
                    for (int c = 0; c < q.Olcham; c++)
                        if (q.Qora(r, c)) g.FillRectangle(Brushes.Black, qx + c * modul, qy + r * modul, modul, modul);
                Yoz(g, 62, 34.5, qr.Length > 22 ? qr.Substring(0, 22) : qr, 2.5, false, 'm');
            }
            return bmp;
        }

        /// <summary>MES cheki maketi (labels.render_label_png): chap ustun matnlar, o'ngda QR (tepada) va eskiz.</summary>
        public static Bitmap Chiz(ChekMalumot d)
        {
            Graphics g;
            var bmp = Bosh(out g);
            using (g)
            {
                var lg = Logo();
                // piksel-piksel (DPI bo'yicha kattalashtirilmasin)
                if (lg != null) g.DrawImage(lg, new Rectangle(3 * Mm, 1 * Mm, lg.Width, lg.Height)); else Yoz(g, 5, 1, "MEBELIX", 4, true);

                // N (xaritadagi katak raqami) va nusxa (2/3) — logo yonida
                if (d.Label > 0)
                {
                    Yoz(g, 26, 1.2, "N" + d.Label, 5.0, true);
                    if (d.No > 0 && d.Soni > 1) Yoz(g, 26, 6.4, d.No + "/" + d.Soni, 3.0, true);
                }
                else if (d.No > 0 && d.Soni > 1) Yoz(g, 26, 2.5, d.No + "/" + d.Soni, 4.0, true);

                // ID = QR matni; 34 mm ga sig'guncha kichrayadi, baribir sig'masa BOSHIDAN qisqaradi (dumi muhim)
                string id = d.Qr ?? "";
                double idMm = 1.6;
                foreach (var s in new[] { 2.7, 2.4, 2.2, 2.0, 1.8, 1.6 })
                    using (var f = Shrift(s, false)) if (Kenglik(g, id, f) <= 34 * Mm) { idMm = s; break; }
                using (var f = Shrift(idMm, false)) while (id.Length > 1 && Kenglik(g, id, f) > 34 * Mm) id = id.Substring(1);
                Yoz(g, 5, 9.5, id, idMm, false);

                string faylNomi = Path.GetFileNameWithoutExtension(d.Fayl ?? "");
                string loyiha = d.Loyiha.Length > 0 ? d.Loyiha : d.Buyurtma.Length > 0 ? d.Buyurtma : faylNomi;
                Yoz(g, 5, 13.5, loyiha, 3.3, true, 'l', 34);

                if (d.Uzunlik > 0 && d.Eni > 0) Yoz(g, 28, 24, Son(d.Uzunlik) + " x " + Son(d.Eni), 4.6, true, 'm');

                // Detal nomi (MES dan); begona faylda — fayl nomi
                Yoz(g, 5, 36.5, d.Nom.Length > 0 ? d.Nom : faylNomi, 3.3, true, 'l', 44);

                // MES chekida marshrut turadigan qator — arrachi (MES ga kirgan bo'lsa)
                if (!string.IsNullOrEmpty(d.Arrachi)) Yoz(g, 5, 41.5, "Arrachi: " + d.Arrachi, 2.9, false, 'l', 47);
                // MES chekida mahsulot nomi turadigan qator: qaerda va qanday chiqqani (№ — MES da qidirish uchun)
                string belgi = (d.MesSiz ? "MES SIZ" : !d.Mesniki ? "BEGONA FAYL" : "STANOK") + " · " + d.Stanok + (d.Seq > 0 ? " · № " + d.Seq : "");
                Yoz(g, 5, 45.3, belgi, 2.9, false, 'l', 47);

                string mat = (d.Material ?? "").Trim();
                if (d.Qalinlik > 0 && mat.IndexOf(Son(d.Qalinlik), StringComparison.Ordinal) < 0) mat = (mat + " " + Son(d.Qalinlik)).Trim();
                Yoz(g, 5, 49, mat, 2.9, true, 'l', d.Tekstura ? 36 : 50);
                if (d.Tekstura) Yoz(g, 42, 49, "TEKSTURA", 2.6, true);
                Yoz(g, 52, 53.2, d.Vaqt.ToString("yyyy.MM.dd HH:mm", ic), 2.5, false, 'r');

                // QR — tepada o'ngda, 16 mm (40;1 mm); modullar butun piksel (skanerga keskin)
                var qr = Qr.Yasa(d.Qr);
                int qrPx = 16 * Mm, modul = Math.Max(1, qrPx / qr.Olcham), qw = modul * qr.Olcham;
                int qx = 40 * Mm + (qrPx - qw) / 2, qy = 1 * Mm + (qrPx - qw) / 2;
                for (int r = 0; r < qr.Olcham; r++)
                    for (int c = 0; c < qr.Olcham; c++)
                        if (qr.Qora(r, c)) g.FillRectangle(Brushes.Black, qx + c * modul, qy + r * modul, modul, modul);

                // Eskiz: uzun tomon vertikal, en pastda, uzunlik o'ngda aylantirilgan (MES bilan bir xil)
                if (d.Uzunlik > 0 && d.Eni > 0)
                {
                    double uzun = Math.Max(d.Uzunlik, d.Eni), qisqa = Math.Min(d.Uzunlik, d.Eni);
                    int ax = (int)(58.5 * Mm), ay = 3 * Mm, aw = 15 * Mm, ah = 46 * Mm, off = Mm, bt = Math.Max(2, (int)(0.6 * Mm));
                    int bh = ah, bw = Math.Max(5 * Mm, (int)(bh * qisqa / uzun));
                    if (bw > aw) { bw = aw; bh = Math.Min(ah, (int)(bw * uzun / qisqa)); }
                    int bx = ax + (aw - bw) / 2, by = ay;
                    g.FillRectangle(Brushes.Black, bx, by, bw + 1, 2); g.FillRectangle(Brushes.Black, bx, by + bh - 1, bw + 1, 2);
                    g.FillRectangle(Brushes.Black, bx, by, 2, bh + 1); g.FillRectangle(Brushes.Black, bx + bw - 1, by, 2, bh + 1);
                    using (var f = Shrift(3.2, true))
                    {
                        string en = Son(qisqa), uz = Son(uzun);
                        float ew = Kenglik(g, en, f);
                        g.DrawString(en, f, Brushes.Black, (int)(bx + bw / 2f - ew / 2), by + bh + off + bt + (int)(0.6 * Mm), StringFormat.GenericTypographic);
                        float uw = Kenglik(g, uz, f), uh = f.GetHeight(g);
                        int vx = Math.Min(bx + bw + off + bt + (int)(0.6 * Mm), W - (int)uh - 2);
                        var st = g.Save();
                        g.TranslateTransform(vx, by + (bh + uw) / 2f);
                        g.RotateTransform(-90);
                        g.DrawString(uz, f, Brushes.Black, 0, 0, StringFormat.GenericTypographic);
                        g.Restore(st);
                    }
                }
            }
            return bmp;
        }
    }

    /// <summary>Omborga qoladigan qoldiq uchun MES ma'lumoti (kdt-cheklar-oldindan → qoldiqlar): QR (ATX yorlig'i yoki MX ombor
    /// shtrix-kodi), loyiha va MES list raqami.</summary>
    public class QoldiqQator
    {
        public string Qr = "", Manba = "", Loyiha = "", Material = "";
        public int ListNo;
    }

    /// <summary>Keshdagi MES nusxasi (Tanla natijasi).</summary>
    public class NusxaQator
    {
        public string Qr = "", Nom = "", Loyiha = "";
        public int No, Soni;
        public bool Tekstura;
    }

    /// <summary>MES nusxalari keshi: MES ochiq paytda olingan `kdt-parts` ro'yxati (ish fayli bo'yicha), MES chizgan cheklar
    /// (`kdt-cheklar-oldindan`, `nusxa\png\`) va stanokda ishlatilgan QR'lar. MES o'chiq paytda MES detaliga chek chiqqanda
    /// AYNAN MES nusxasining QR'i va MES cheki chiqadi — keyingi postlar uni odatdagidek skanlaydi. Bitta QR ikki marta
    /// berilmaydi (MES yoqilgandagi skan ham ishlatilganni chetlaydi).</summary>
    public class NusxaKesh
    {
        readonly string papka, ishlatilganFayl, pngPapka;
        readonly object qulf = new object();
        readonly Dictionary<string, string> ishlatilgan = new Dictionary<string, string>(StringComparer.Ordinal);   // qr -> sana
        static readonly CultureInfo ic = CultureInfo.InvariantCulture;

        public NusxaKesh(string malumotPapka)
        {
            papka = Path.Combine(malumotPapka, "nusxa");
            ishlatilganFayl = Path.Combine(papka, "ishlatilgan.txt");
            pngPapka = Path.Combine(papka, "png");
            try
            {
                Directory.CreateDirectory(papka);
                Directory.CreateDirectory(pngPapka);
                if (File.Exists(ishlatilganFayl))
                    foreach (var q in File.ReadAllLines(ishlatilganFayl))
                    {
                        var j = q.Split('\t');
                        if (j.Length == 2 && j[1].Length > 0) ishlatilgan[j[1]] = j[0];
                    }
            }
            catch (Exception x) { Jurnal.Yoz("Nusxa keshi o'qilmadi: " + x.Message); }
        }

        static string Toza(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim().Length == 0 ? "_" : s.Trim();
        }

        static string Tab(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        string Fayl(string ishFayli) { return Path.Combine(papka, Toza(Path.GetFileName(ishFayli ?? "")) + ".txt"); }

        /// <summary>MES javobi (`kdt-parts`) — fayl × buyurtma bo'yicha yangilanadi.
        /// Qatorlar: buyurtma, print_code, qr, chiqqan, nusxa_no, soni, nom, loyiha, tekstura.</summary>
        public void Yoz(string ishFayli, string buyurtma, List<MesDetal> detallar)
        {
            if (string.IsNullOrEmpty(ishFayli) || detallar == null) return;
            try
            {
                buyurtma = buyurtma ?? "";
                lock (qulf)
                {
                    string f = Fayl(ishFayli);
                    var qoldi = File.Exists(f) ? File.ReadAllLines(f).Where(q => !q.StartsWith(buyurtma + "\t", StringComparison.Ordinal)).ToList() : new List<string>();
                    foreach (var d in detallar)
                        foreach (var n in d.Nusxalar)
                            qoldi.Add(string.Join("\t", new[] { Tab(buyurtma), d.PrintCode.ToString(ic), Tab(n.Qr), n.Chiqqan ? "1" : "0",
                                n.No.ToString(ic), (d.Soni > 0 ? d.Soni : d.Nusxalar.Count).ToString(ic), Tab(d.Name), Tab(d.Loyiha), d.Texture ? "1" : "0" }));
                    string vaqt = f + ".yangi";
                    File.WriteAllLines(vaqt, qoldi, new UTF8Encoding(false));
                    if (File.Exists(f)) File.Delete(f);
                    File.Move(vaqt, f);
                }
            }
            catch (Exception x) { Jurnal.Yoz("Nusxa keshi yozilmadi: " + x.Message); }
        }

        string QoldiqFayl(string ishFayli) { return Path.Combine(papka, Toza(Path.GetFileName(ishFayli ?? "")) + ".qoldiq.txt"); }

        /// <summary>MES javobi (`kdt-cheklar-oldindan` → `qoldiqlar`) — shu ish faylining omborga kutilayotgan qoldiqlari.
        /// Qatorlar: buyurtma, barkod (MX-…), qr (ATX-… yoki bo'sh), uzunlik, eni, material, loyiha, list_no, labellar (vergul bilan).</summary>
        public void QoldiqYoz(string ishFayli, string buyurtma, List<Dictionary<string, object>> qoldiqlar)
        {
            if (string.IsNullOrEmpty(ishFayli) || qoldiqlar == null) return;
            try
            {
                Func<Dictionary<string, object>, string, string> s = (o, k) => o.ContainsKey(k) && o[k] != null ? Convert.ToString(o[k], ic) : "";
                var q = new List<string>();
                foreach (var o in qoldiqlar)
                {
                    var lab = o.ContainsKey("labellar") && o["labellar"] is object[] ? string.Join(",", ((object[])o["labellar"]).Select(x => Convert.ToString(x, ic)).ToArray()) : "";
                    q.Add(string.Join("\t", new[] { Tab(buyurtma ?? ""), Tab(s(o, "barkod")), Tab(s(o, "qr")), Tab(s(o, "uzunlik")), Tab(s(o, "eni")),
                        Tab(s(o, "material")), Tab(s(o, "loyiha")), Tab(s(o, "list_no")), Tab(lab) }));
                }
                lock (qulf)
                {
                    string f = QoldiqFayl(ishFayli), vaqt = f + ".yangi";
                    File.WriteAllLines(vaqt, q, new UTF8Encoding(false));
                    if (File.Exists(f)) File.Delete(f);
                    File.Move(vaqt, f);
                }
            }
            catch (Exception x) { Jurnal.Yoz("Qoldiq keshi yozilmadi: " + x.Message); }
        }

        /// <summary>Omborga qoladigan qoldiq cheki uchun QR: shu o'lchamdagi (±2 mm, ikkala yo'nalishda) MES qoldig'i — shu listdagi
        /// detal labellari bilan bir kartadagisi afzal. Avval ishlatilmagan ATX yorlig'i (bittasi — bitta bo'lak; belgilanadi), bo'lmasa
        /// MX ombor shtrix-kodi (nusxalari bitta kod). Yo'q — null (QR MXKDT:… bo'ladi, MES jurnal orqali bog'laydi).</summary>
        public QoldiqQator QoldiqTanla(string ishFayli, string buyurtma, ICollection<int> labellar, double L, double W)
        {
            try
            {
                lock (qulf)
                {
                    string f = QoldiqFayl(ishFayli);
                    if (!File.Exists(f)) return null;
                    double dl = Math.Max(L, W), dw = Math.Min(L, W);
                    var mos = new List<string[]>();
                    foreach (var q in File.ReadAllLines(f))
                    {
                        var j = q.Split('\t'); if (j.Length < 9) continue;
                        if ((buyurtma ?? "").Length > 0 && j[0].Length > 0 && !string.Equals(j[0], buyurtma, StringComparison.OrdinalIgnoreCase)) continue;
                        double a, b;
                        if (!double.TryParse(j[3], NumberStyles.Any, ic, out a) || !double.TryParse(j[4], NumberStyles.Any, ic, out b)) continue;
                        if (Math.Abs(Math.Max(a, b) - dl) > 2 || Math.Abs(Math.Min(a, b) - dw) > 2) continue;
                        mos.Add(j);
                    }
                    if (mos.Count == 0) return null;
                    Func<string[], bool> karta = j => labellar != null && labellar.Count > 0 && j[8].Split(',').Any(x => { int v; return int.TryParse(x, out v) && labellar.Contains(v); });
                    var tartib = mos.OrderByDescending(karta).ToList();
                    foreach (var j in tartib)
                        if (j[2].Length > 0 && !ishlatilgan.ContainsKey(j[2]))
                        {
                            BelgilaQulfda(j[2]);
                            return Qoldiq(j, j[2], "ATX");
                        }
                    var bk = tartib.FirstOrDefault(j => j[1].Length > 0);
                    return bk != null ? Qoldiq(bk, bk[1], "MX ombor") : null;
                }
            }
            catch (Exception x) { Jurnal.Yoz("Qoldiq keshi: " + x.Message); return null; }
        }

        static QoldiqQator Qoldiq(string[] j, string qr, string manba)
        {
            var r = new QoldiqQator { Qr = qr, Manba = manba, Material = j[5], Loyiha = j[6] };
            int.TryParse(j[7], out r.ListNo);
            return r;
        }

        static NusxaQator Qator(string[] j)
        {
            var r = new NusxaQator { Qr = j[2] };
            if (j.Length >= 9)
            {
                int.TryParse(j[4], out r.No); int.TryParse(j[5], out r.Soni);
                r.Nom = j[6]; r.Loyiha = j[7]; r.Tekstura = j[8] == "1";
            }
            return r;
        }

        /// <summary>MES o'chiq paytda: shu detalning hali chek chiqmagan va stanokda ishlatilmagan nusxasi (belgilanadi). Yo'q — null.</summary>
        public NusxaQator Tanla(string ishFayli, string buyurtma, int printCode)
        {
            try
            {
                lock (qulf)
                {
                    string f = Fayl(ishFayli);
                    if (!File.Exists(f)) return null;
                    var qatorlar = File.ReadAllLines(f).Select(q => q.Split('\t')).Where(j => j.Length >= 4).ToList();
                    buyurtma = buyurtma ?? "";
                    var mos = qatorlar.Where(j => string.Equals(j[0], buyurtma, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (mos.Count == 0 && buyurtma.Length == 0) mos = qatorlar;
                    foreach (var j in mos)
                        if (j[1] == printCode.ToString(ic) && j[3] == "0" && !ishlatilgan.ContainsKey(j[2]))
                        {
                            BelgilaQulfda(j[2]);
                            return Qator(j);
                        }
                }
            }
            catch (Exception x) { Jurnal.Yoz("Nusxa keshi: " + x.Message); }
            return null;
        }

        // Tekstura (egasi 17.12: «tekstura masalasini ham hal qil»): KDT ish faylida texture yo'q bo'lsa ham (eski eksport),
        // MES `kdt-parts` dagi texture keshda turadi — xaritada plagin chizadi. Kalit: buyurtma \t print_code (katta-kichik harf farqsiz).
        string teksturaFayl; DateTime teksturaVaqt; HashSet<string> tekstura = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime teksturaTekshirildi;

        public bool Teksturami(string ishFayli, string buyurtma, int printCode)
        {
            if (string.IsNullOrEmpty(ishFayli) || printCode <= 0) return false;
            try
            {
                lock (qulf)
                {
                    string f = Fayl(ishFayli);
                    if (f != teksturaFayl || (DateTime.Now - teksturaTekshirildi).TotalSeconds >= 2)
                    {
                        teksturaTekshirildi = DateTime.Now;
                        var v = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
                        if (f != teksturaFayl || v != teksturaVaqt)
                        {
                            teksturaFayl = f; teksturaVaqt = v;
                            var yangi = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            if (File.Exists(f))
                                foreach (var q in File.ReadAllLines(f))
                                {
                                    var j = q.Split('\t');
                                    if (j.Length >= 9 && j[8] == "1") { yangi.Add(j[0] + "\t" + j[1]); yangi.Add("*\t" + j[1]); }
                                }
                            tekstura = yangi;
                        }
                    }
                    return tekstura.Contains((buyurtma ?? "") + "\t" + printCode.ToString(ic)) || (string.IsNullOrEmpty(buyurtma) && tekstura.Contains("*\t" + printCode.ToString(ic)));
                }
            }
            catch { return false; }
        }

        public bool Ishlatilgan(string qr) { lock (qulf) return qr != null && ishlatilgan.ContainsKey(qr); }

        public void Belgila(string qr) { if (string.IsNullOrEmpty(qr)) return; try { lock (qulf) BelgilaQulfda(qr); } catch (Exception x) { Jurnal.Yoz("Nusxa keshi: " + x.Message); } }

        void BelgilaQulfda(string qr)
        {
            if (ishlatilgan.ContainsKey(qr)) return;
            string kun = DateTime.Now.ToString("yyyy-MM-dd", ic);
            ishlatilgan[qr] = kun;
            File.AppendAllText(ishlatilganFayl, kun + "\t" + qr + "\r\n", new UTF8Encoding(false));
        }

        // ---------------------------------------------------------------- MES chizgan cheklar (PNG, sanasiz)
        string PngFayl(string qr) { return Path.Combine(pngPapka, Toza(qr) + ".png"); }

        /// <summary>MES cheki PNG fayli (bor bo'lsa), aks holda "".</summary>
        public string PngYol(string qr)
        {
            if (string.IsNullOrEmpty(qr)) return "";
            try { string f = PngFayl(qr); return File.Exists(f) ? f : ""; } catch { return ""; }
        }

        public void PngYoz(string qr, byte[] png)
        {
            if (string.IsNullOrEmpty(qr) || png == null || png.Length < 8) return;
            try
            {
                string f = PngFayl(qr), vaqt = f + ".yangi";
                File.WriteAllBytes(vaqt, png);
                if (File.Exists(f)) File.Delete(f);
                File.Move(vaqt, f);
            }
            catch (Exception x) { Jurnal.Yoz("MES cheki PNG yozilmadi (" + qr + "): " + x.Message); }
        }

        /// <summary>Sana MES chekida qayerda (server javobidagi `sana`): x, y (mm, o'ng-yuqori), shrift (mm).</summary>
        public void SanaYoz(double x, double y, double mm)
        {
            try { File.WriteAllText(Path.Combine(pngPapka, "sana.txt"), x.ToString(ic) + ";" + y.ToString(ic) + ";" + mm.ToString(ic)); } catch { }
        }

        public static void SanaJoyi(string pngPapkasi, out double x, out double y, out double mm)
        {
            x = 52; y = 53.2; mm = 2.5;     // MES labels.py: text(52, 53.2, sana, 2.5, anchor="ra")
            try
            {
                var j = File.ReadAllText(Path.Combine(pngPapkasi, "sana.txt")).Split(';');
                double a, b, c;
                if (j.Length == 3 && double.TryParse(j[0], NumberStyles.Float, ic, out a) && double.TryParse(j[1], NumberStyles.Float, ic, out b) &&
                    double.TryParse(j[2], NumberStyles.Float, ic, out c) && a > 10 && a < 80 && b > 5 && b < 60 && c > 1 && c < 6) { x = a; y = b; mm = c; }
            }
            catch { }
        }

        /// <summary>Shu ish faylining chek chiqmagan, ishlatilmagan nusxalarining hammasi uchun yangi (12 soatdan yosh) PNG bormi.</summary>
        public bool PngTayyor(string ishFayli)
        {
            try
            {
                lock (qulf)
                {
                    string f = Fayl(ishFayli);
                    if (!File.Exists(f)) return false;
                    foreach (var j in File.ReadAllLines(f).Select(q => q.Split('\t')).Where(j => j.Length >= 4))
                    {
                        if (j[3] != "0" || ishlatilgan.ContainsKey(j[2])) continue;
                        string p = PngFayl(j[2]);
                        if (!File.Exists(p) || (DateTime.Now - File.GetLastWriteTime(p)).TotalHours > 12) return false;
                    }
                    return true;
                }
            }
            catch { return false; }
        }

        /// <summary>Kuniga bir marta: 1 oydan eski ishlatilgan QR'lar, eski kesh fayllari va cheklar.</summary>
        public void Tozala()
        {
            try
            {
                string chegara = DateTime.Now.AddDays(-Hisob.SaqlashKun).ToString("yyyy-MM-dd", ic);
                lock (qulf)
                {
                    foreach (var k in ishlatilgan.Where(kv => string.CompareOrdinal(kv.Value, chegara) < 0).Select(kv => kv.Key).ToList()) ishlatilgan.Remove(k);
                    File.WriteAllLines(ishlatilganFayl, ishlatilgan.Select(kv => kv.Value + "\t" + kv.Key), new UTF8Encoding(false));
                    foreach (var f in Directory.GetFiles(papka, "*.txt"))
                        if (f != ishlatilganFayl && File.GetLastWriteTime(f) < DateTime.Now.AddDays(-Hisob.SaqlashKun)) File.Delete(f);
                    foreach (var f in Directory.GetFiles(pngPapka, "*.png"))
                        if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-Hisob.SaqlashKun)) File.Delete(f);
                }
            }
            catch (Exception x) { Jurnal.Yoz("Nusxa keshini tozalash: " + x.Message); }
        }
    }
}
