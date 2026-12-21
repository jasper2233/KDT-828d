// MebeliX qo'shimcha — KDT plagini (MebeliX mulki).
// KDT ning `IProcessCallback` hodisalarini oladi. Joyi: <KDT>\plugin\MebeliX\ — uni MebeliX yuklovchisi
// (../yuklovchi, 0_MebelixBoot.dll ishga tushiradi) yuklab, KDT ning ProcessCallbackManager iga ulaydi.
// PanelSaw.Base havolasi build.cmd da Culture=uz qilinadi (KDT xotirasidagi nusxaga bog'lanish uchun).
// KDT fayllari, sozlamalari va bazasi O'ZGARTIRILMAYDI;
// barcha qo'shimchalar KDT ishlayotgan paytda uning oynasi ichida ko'rinadi va KDT yopilganda o'zi to'xtaydi.
//
// Qo'shimchalar:
//  1. Kesish xaritasida MebeliX ranglari va arraga tiqish tomoni ko'rsatkichi (Qatlam.cs).
//  2. Prijim bosimi: rele -> klapan -> 2 regulyator, avto qoida bo'yicha (Bosim.cs).
//  3. MES: kesilgan detal skani va MES cheki (MesKlient.cs) — faqat arrachi MES ga kirgan bo'lsa (Smena.cs).
//     Stanokdagi har ish (MES siz ham) jurnalga yoziladi va arrachi kirgach MES ga ketadi (Hisob.cs).
//     MES siz yoki begona fayl detaliga chekni plagin o'zi chiqaradi, QR'i jurnalga yoziladi (Chek.cs, ChekLokal=1).
//  4. KDT asboblar paneliga "MebeliX" tugmasi va sozlamalar oynasi (Oyna.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using PanelSaw.Base;

[assembly: AssemblyTitle("MebeliX qo'shimcha — KDT uchun")]
[assembly: AssemblyDescription("MebeliX qo'shimcha (MebeliX mulki): kesish xaritasida MebeliX ranglari va arraga tiqish tomoni ko'rsatkichi, prijim bosimini avtomatik almashtirish (USB rele), kesilgan detalni MebeliX MES ga yozish va MES chekini chiqarish, KDT oynasida \"MebeliX\" sozlamalar tugmasi. KDT dasturi va uning fayllari o'zgartirilmaydi.")]
[assembly: AssemblyCompany("MebeliX")]
[assembly: AssemblyProduct("MebeliX qo'shimcha")]
[assembly: AssemblyCopyright("MebeliX")]
[assembly: AssemblyVersion("0.2.9.0")]
[assembly: AssemblyFileVersion("0.2.9.0")]

namespace Mebelix.KdtQoshimcha
{
    public class Plagin : IProcessCallback
    {
        public const string Versiya = "0.2.9";
        public static Plagin Joriy;

        public readonly Sozlama Soz;
        public readonly string KdtPapka;
        public Bosim Bosim;
        public MesKlient Mes;
        public Qatlam Qatlam;
        public Smena Smena;
        public Arra Arra;
        public Hisob Hisob;
        public IshNavbati Ishlar;
        public Chek Cheklar;
        public NusxaKesh Nusxa;

        /// <summary>Detal teksturalimi: KDT faylidagi texture atributi yoki MES dan (keshdagi `kdt-parts` texture). KDT o'zi
        /// faqat fayldagi texture ni biladi va chizadi; eski eksportlarda u yo'q — shunda MES ma'lumoti ishlatiladi.</summary>
        public bool Teksturami(TargetBoard tb, XmlDetal xd, IshXml ish)
        {
            if (tb == null || tb.isOffcuts || xd == null) return false;
            int label = xd.Label;
            if (label <= 0 && tb.thirdPartyPrint != null) int.TryParse(tb.thirdPartyPrint.printCode, out label);
            return Teksturami(xd, ish, label);
        }

        public bool Teksturami(XmlDetal xd, IshXml ish) { return xd != null && Teksturami(xd, ish, xd.Label); }

        bool Teksturami(XmlDetal xd, IshXml ish, int label)
        {
            if (xd.Tekstura) return true;
            if (Nusxa == null || ish == null || label <= 0) return false;
            string buyurtma;
            ish.Buyurtma.TryGetValue(xd.Panel, out buyurtma);
            if (string.IsNullOrEmpty(buyurtma)) buyurtma = ish.BuyurtmaUmumiy;
            return Nusxa.Teksturami(IshFayli, buyurtma, label);
        }
        Oyna oyna;
        System.Threading.Timer kutish;

        readonly object qulf = new object();
        readonly List<BoardInfo> listlar = new List<BoardInfo>();          // OnLargeBoardStarted dan
        readonly List<MiddleBoard> polosalar = new List<MiddleBoard>();    // hozir kesilayotganlar
        readonly HashSet<string> sariqlar = new HashSet<string>();        // shu listda `sariq` yozilgan detallar
        readonly HashSet<string> sariqSkan = new HashSet<string>();        // skani SARIQ paytida yuborilganlar
        public string IshFayli = "";
        public string Holat = "";

        public Plagin()
        {
            try
            {
                KdtPapka = AppDomain.CurrentDomain.BaseDirectory;
                Jurnal.Papka = Path.Combine(KdtPapka, "Log", "MebeliX");          // birinchi — keyingi xatolar ham jurnalga tushsin
                // Yuklovchi plaginni LoadFrom bilan yuklaydi (Location bor). Xotiradan yuklansa Location bo'sh bo'ladi va
                // .NET Framework da Path.GetDirectoryName("") istisno beradi — shuning uchun standart papka olinadi.
                string dll = Assembly.GetExecutingAssembly().Location;
                string papka = string.IsNullOrEmpty(dll) ? Path.Combine(KdtPapka, "plugin", "MebeliX") : Path.GetDirectoryName(dll);
                Soz = Sozlama.Yukla(papka);
                Jurnal.Yoz("MebeliX qo'shimcha " + Versiya + " yuklandi: " + dll);
                Joriy = this;
                if (!Soz.Yoqilgan) { Jurnal.Yoz("Sozlamada o'chirilgan (Yoqilgan=0)"); return; }
                IshFayli = OxirgiImport();
                Bosim = new Bosim(Soz, KdtPlcPorti());
                Bosim.EkranOzgardi = EkrandanOrgan;
                string malumot = Path.Combine(papka, "malumot");        // MebeliX ma'lumoti KDT papkasida (Log tozalanishidan xoli)
                Mes = new MesKlient(Soz, malumot);
                Nusxa = new NusxaKesh(malumot);
                Mes.Nusxa = Nusxa;
                Cheklar = new Chek(Soz);
                Hisob = new Hisob(this, malumot);
                Ishlar = new IshNavbati(this, papka);
                Mes.DavriyIsh = () => { Hisob.Yubor(); Ishlar.Davriy(); KunlikTozala(); };
                Smena = new Smena(this);
                Arra = new Arra(this, papka);
                // KDT asosiy oynasi paydo bo'lishini kutamiz (plagin oyna yaratilishidan oldin yuklanishi mumkin)
                kutish = new System.Threading.Timer(_ => OynaniKut(), null, 1500, 2000);
            }
            catch (Exception x) { Jurnal.Yoz("Plagin ishga tushmadi: " + x); }
        }

        DateTime tozalandi = DateTime.Now;
        /// <summary>Kuniga bir marta: 1 oydan eski MebeliX ma'lumotlari (yuborilganlari) va ish fayllari o'chiriladi.</summary>
        void KunlikTozala()
        {
            if ((DateTime.Now - tozalandi).TotalHours < 24) return;
            tozalandi = DateTime.Now;
            if (Hisob != null) Hisob.Tozala();
            if (Ishlar != null) Ishlar.Tozala();
            if (Nusxa != null) Nusxa.Tozala();
        }

        void OynaniKut()
        {
            // Formalar faqat KDT ning UI oqimida ko'riladi (fon oqimidan Form.Text — KDT oynasiga sinxron xabar, OpenForms esa
            // o'zgarib turadi): istalgan ochiq formaga BeginInvoke, qidiruv o'sha yerda.
            try
            {
                Form har = null;
                try { if (Application.OpenForms.Count > 0) har = Application.OpenForms[0]; } catch { }
                if (har == null || har.IsDisposed || !har.IsHandleCreated) return;
                har.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        Form f = null;
                        foreach (Form x in Application.OpenForms) if (x.Name == "OperationForm" || x.Text.StartsWith("KDT_PreSize")) { f = x; break; }
                        if (f == null || !f.IsHandleCreated) return;
                        if (Qatlam == null) { Qatlam = new Qatlam(Soz, this); oyna = new Oyna(this, f); }
                        Qatlam.Izla(f);                          // sahifalar keyin yaratilishi mumkin — har safar yangilarini qidiradi
                        oyna.Yangila();
                        if (kutish != null) kutish.Change(5000, 5000);
                    }
                    catch (Exception x) { Jurnal.Yoz("UI ulash: " + x); }
                }));
            }
            catch (Exception x) { Jurnal.Yoz("OynaniKut: " + x.Message); }
        }

        // ------------------------------------------------------------------ KDT hodisalari (Task.Run oqimlaridan)
        // KDT va MebeliX teng: plagin ulanishidan oldin _callback da turgan KDT obyekti (odatda KDT ning o'z bo'sh
        // EmptyCallback i, yoki boshqa plagin) saqlanadi va har hodisa AVVAL unga, keyin MebeliX ga beriladi.
        /// <summary>Yuklovchi qo'yadi: ulanishdan oldin KDT ning _callback idagi obyekt.</summary>
        public IProcessCallback Oldingi;

        void Hodisa(Action<IProcessCallback> kdtniki, string nom, Action bizniki)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo xato = null;
            var c = Oldingi;
            if (c != null && !ReferenceEquals(c, this))
                try { kdtniki(c); } catch (Exception x) { xato = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(x); }
            Xavfsiz(nom, bizniki);
            if (xato != null) xato.Throw();      // KDT obyektining xatosi KDT ga avvalgidek qaytadi (KDT o'zi jurnalga yozadi)
        }

        public void OnLargeBoardStarted(List<BoardInfo> boardInfoList)
        {
            Hodisa(c => c.OnLargeBoardStarted(boardInfoList), "LargeBoardStarted", () =>
            {
                lock (qulf) { listlar.Clear(); if (boardInfoList != null) listlar.AddRange(boardInfoList); }
                var b = boardInfoList == null ? null : boardInfoList.FirstOrDefault(x => x != null && x.CompleteBoard != null);
                if (b != null)
                {
                    var cb = b.CompleteBoard;
                    string f = Fayl(cb.folderName, cb.fileName);
                    if (f.Length > 0) IshFayli = f;
                    if (Bosim != null) Bosim.List(cb.material, cb.thickness);
                    if (Hisob != null) Hisob.List(cb, IshXml.Ol(IshFayli));
                    Holat = "List: " + cb.material + " " + cb.length + "x" + cb.width + "x" + cb.thickness;
                }
                Yangila();
            });
        }

        public void OnLargeBoardFinished(List<BoardInfo> boardInfoList)
        {
            Hodisa(c => c.OnLargeBoardFinished(boardInfoList), "LargeBoardFinished", () =>
            {
                lock (qulf) { polosalar.Clear(); sariqlar.Clear(); sariqSkan.Clear(); }
                var b = boardInfoList == null ? null : boardInfoList.FirstOrDefault(x => x != null && x.CompleteBoard != null);
                if (Hisob != null) Hisob.ListTugadi(b != null ? b.CompleteBoard : null);
                // omborga qoladigan qoldiqlar cheki — kerakli detallar kesib bo'lingach, list oxirida (egasi 18.12). KDT da har
                // «大板加工完成» bitta jismoniy list (stanok jurnali 10–15.12: 57/57 ta «数量: 1»)
                if (boardInfoList != null) foreach (var bi in boardInfoList.Where(x => x != null).Distinct()) QoldiqCheklari(bi);
                Yangila();
            });
        }

        /// <summary>Tugagan listdagi omborga qoladigan qoldiqlar (MX Kroy `mebelix_qoldiq="ombor"`): har biriga MES «QOLDIQ» cheki va ish
        /// jurnaliga `qoldiq` yozuvi (MES uni MX bo'lagiga bog'lab omborga o'tkazadi). QR: MES ATX yorlig'i → MX ombor shtrix-kodi →
        /// MXKDT:&lt;id&gt; (MES keyin jurnal orqali bog'laydi).</summary>
        void QoldiqCheklari(BoardInfo b)
        {
            try
            {
                if (b == null || b.TargetBoardList == null) return;
                string fayl = ListFayli(b);
                if (fayl.Length == 0) fayl = IshFayli ?? "";
                var ish = IshXml.Ol(fayl);
                if (!ish.Detallar.Values.Any(x => x.Type == "3" && x.Qoldiq == "ombor")) return;
                int topildi, jami;
                var tbs = b.TargetBoardList.ToArray();
                int panel = ish.KopchilikPaneli(tbs, out topildi, out jami);
                if (panel <= 0) { Jurnal.Yoz("Qoldiq cheki: ish fayli shu listga mos emas (" + topildi + "/" + jami + ") — omborga qoldiq cheki chiqmadi"); return; }
                // KDT listidagi qoldiq bo'laklari (KDT o'lchami bilan); KDT da topilmaganlari — XML o'lchami bilan
                var bolaklar = new List<KeyValuePair<XmlDetal, double[]>>();
                var bor = new HashSet<XmlDetal>();
                foreach (var tb in tbs)
                {
                    if (tb == null) continue;
                    string usul;
                    var xd = ish.Top(tb, panel, out usul);
                    if (xd == null || xd.Type != "3" || xd.Qoldiq != "ombor" || !bor.Add(xd)) continue;
                    bolaklar.Add(new KeyValuePair<XmlDetal, double[]>(xd, new double[] { tb.length, tb.width }));
                }
                foreach (var xd in ish.Detallar.Values.Where(x => x.Panel == panel && x.Type == "3" && x.Qoldiq == "ombor" && !bor.Contains(x)))
                    if (xd.Cut > 0 && xd.PolosaEni > 0) bolaklar.Add(new KeyValuePair<XmlDetal, double[]>(xd, new double[] { xd.Cut, xd.PolosaEni }));
                if (bolaklar.Count == 0) return;
                string buyurtma; if (!ish.Buyurtma.TryGetValue(panel, out buyurtma)) buyurtma = ish.BuyurtmaUmumiy;
                var labellar = ish.Detallar.Values.Where(x => x.Panel == panel && x.Label > 0).Select(x => x.Label).Distinct().OrderBy(x => x).Take(40).ToList();
                string mat; ish.Material.TryGetValue(panel, out mat);
                var cb = b.CompleteBoard;
                if (string.IsNullOrEmpty(mat) && cb != null) mat = cb.material;
                double qal = cb != null ? cb.thickness : 0;
                foreach (var kv in bolaklar)
                {
                    double L = Math.Max(kv.Value[0], kv.Value[1]), W = Math.Min(kv.Value[0], kv.Value[1]);
                    string yid = Guid.NewGuid().ToString("N");
                    var q = Nusxa != null ? Nusxa.QoldiqTanla(fayl, buyurtma, labellar, L, W) : null;
                    string qr = q != null ? q.Qr : Chek.Prefiks + yid, manba = q != null ? q.Manba : "MXKDT";
                    string loyiha = q != null && q.Loyiha.Length > 0 ? q.Loyiha : Path.GetFileNameWithoutExtension(fayl);
                    int listNo = q != null && q.ListNo > 0 ? q.ListNo : panel;
                    long seq = Hisob != null ? Hisob.Qoldiq(fayl, buyurtma, labellar, L, W, mat, qal, kv.Key.RemnantNo, panel, listNo, loyiha, yid, qr, manba) : 0;
                    Jurnal.Yoz("Qoldiq cheki (omborga): " + Path.GetFileName(fayl) + " panel" + panel + " №" + kv.Key.RemnantNo + " " + L + "x" + W
                        + " -> " + qr + " (" + manba + ")" + (Soz.ChekLokal && Cheklar != null ? "" : " — stanok cheki o'chiq (ChekLokal=0), faqat jurnal"));
                    if (Soz.ChekLokal && Cheklar != null)
                        Cheklar.Chiqar(new ChekMalumot
                        {
                            Qoldiq = true, Qr = qr, YozuvId = yid, Seq = seq, Vaqt = DateTime.Now, Stanok = Soz.StanokNomi,
                            Uzunlik = L, Eni = W, Material = mat ?? "", Qalinlik = qal, Fayl = Path.GetFileName(fayl), Buyurtma = buyurtma ?? "",
                            Loyiha = loyiha, ListNo = listNo, Mesniki = true, MesSiz = Mes == null || !Mes.Faol || !Soz.MesYoqilgan,
                        });
                }
            }
            catch (Exception x) { Jurnal.Yoz("Qoldiq cheki: " + x.Message); }
        }

        public void OnProcessStarted(List<MiddleBoard> middleBoardList)
        {
            Hodisa(c => c.OnProcessStarted(middleBoardList), "ProcessStarted", () =>
            {
                lock (qulf) { polosalar.Clear(); if (middleBoardList != null) polosalar.AddRange(middleBoardList.Where(m => m != null)); }
                var m0 = middleBoardList == null ? null : middleBoardList.FirstOrDefault(m => m != null);
                if (m0 != null)
                {
                    kutilayotgan = m0; kutilganVaqt = DateTime.Now; boshdagiEkran = Bosim != null ? Bosim.OxirgiEkran : 0;
                    // balka ostidagi o'lcham asosan KDT ekranidagi "Ширина обработки" dan olinadi (Oyna.cs, har 300 ms);
                    // u maydon topilmasa — polosaning balka bo'ylab o'lchami (juft qatlam: uzunlik, toq: en)
                    Jurnal.Yoz("Polosa: layer " + m0.layer + " en " + m0.width + " uzunlik " + m0.length);
                    var o = oyna;
                    if (Bosim != null && (o == null || !o.EniMaydoniBor)) Bosim.PolosaTaxmin(BalkaEni(m0));
                }
                Yangila();
            });
        }

        public void OnMiddleBoardFinished(List<MiddleBoard> middleBoardList)
        {
            Hodisa(c => c.OnMiddleBoardFinished(middleBoardList), "MiddleBoardFinished", () =>
            {
                lock (qulf) { if (middleBoardList != null) foreach (var m in middleBoardList) polosalar.Remove(m); }
                // bosim: keyingi polosa uchun oldindan (balka tushishidan oldin)
                var o = oyna; var q = Qatlam;
                if (o != null && q != null && Bosim != null)
                    o.UIda(() =>
                    {
                        try
                        {
                            var mb = q.KeyingiPolosa();
                            if (mb != null) Bosim.Oldindan(BalkaEni(mb));
                            else Jurnal.Yoz("Keyingi polosa aniqlanmadi — bosim ekrandagi qiymat bilan almashadi");
                        }
                        catch (Exception x) { Jurnal.Yoz("Oldindan: " + x.Message); }
                    });
                Yangila();
            });
        }

        // --- balka ostidagi o'lcham: polosaning qaysi tomoni? Juft/toq qatlam uchun stanokda o'rganiladi
        //     (polosa boshlanganda ekrandagi "Ширина обработки" bilan solishtiriladi). Boshlang'ich taxmin — en (width).
        readonly bool[] uzunlikMi = new bool[2];      // [qatlam % 2]
        MiddleBoard kutilayotgan; DateTime kutilganVaqt; double boshdagiEkran;

        public double BalkaEni(MiddleBoard mb) { return uzunlikMi[mb.layer % 2] ? mb.length : mb.width; }

        void EkrandanOrgan(double ekran)
        {
            var mb = kutilayotgan;
            if (mb == null || (DateTime.Now - kutilganVaqt).TotalSeconds > 8) return;
            if (boshdagiEkran <= 0 || Math.Abs(ekran - boshdagiEkran) < 0.01) return;   // faqat polosa boshlangandan keyingi HAQIQIY o'zgarish
            kutilayotgan = null;
            int i = mb.layer % 2;
            if (Math.Abs(ekran - mb.width) < 1) uzunlikMi[i] = false;
            else if (Math.Abs(ekran - mb.length) < 1) uzunlikMi[i] = true;
            else { Jurnal.Yoz("O'rganish: ekran " + ekran + " polosa o'lchamlariga mos emas (en " + mb.width + ", uzunlik " + mb.length + ", qatlam " + mb.layer + ")"); return; }
            Jurnal.Yoz("O'rganildi: qatlam " + mb.layer + " — balka ostida " + (uzunlikMi[i] ? "uzunlik" : "en") + " (" + ekran + ")");
        }

        /// <summary>KDT xaritada detal SARIQ bo'ldi (kesilyapti) — ish jurnaliga bir marta `sariq` yozuvi (Qatlam chaqiradi, xarita
        /// chizilganda). Yashil (OnFinishedProductCut) dan oldin keladi; `sariq_soni` = 1 bo'lsa aynan shu bitta detal kesilyapti.</summary>
        public void SariqDetal(TargetBoard tb, XmlDetal xd, IshXml ish, int sariqSoni)
        {
            if (tb == null || tb.isOffcuts || tb.machined || Hisob == null) return;
            if (xd != null && xd.Type != "1") return;                      // qoldiq/polosa — detal emas
            string buyurtma = "";
            if (ish != null)
            {
                if (xd == null || !ish.Buyurtma.TryGetValue(xd.Panel, out buyurtma)) buyurtma = ish.BuyurtmaUmumiy;
                buyurtma = buyurtma ?? ish.BuyurtmaUmumiy;
            }
            string f = ish != null && !string.IsNullOrEmpty(ish.Fayl) ? ish.Fayl : IshFayli;
            string kalit = SariqKalit(tb, f, xd != null ? xd.Label : 0, buyurtma);
            lock (qulf) { if (!sariqlar.Add(kalit)) return; }
            Hisob.Yoz("sariq", new Dictionary<string, object>
            {
                { "fayl", Path.GetFileName(ish != null ? ish.Fayl ?? "" : "") },
                { "detal_id", tb.id }, { "uzunlik", tb.length }, { "eni", tb.width },
                { "label", xd != null ? xd.Label : 0 }, { "buyurtma", buyurtma ?? "" },
                { "sariq_soni", sariqSoni },
            });
            // Chek SARIQ paytida chiqsin (egasi 2026-12-20): aynan BITTA detal sariq bo'lganda skan (va MES cheki) shu yerda
            // yuboriladi — yashildan ~30 s oldin. Bir nechta detal birdan sariq bo'lsa, eskicha: yashilda (OnFinishedProductCut).
            if (sariqSoni == 1 && xd != null && xd.Label > 0 && Mes != null && Mes.Faol && Soz.MesYoqilgan)
            {
                lock (qulf) sariqSkan.Add(kalit);
                Mes.DetalKesildi(f, xd.Label, buyurtma);
                Jurnal.Yoz("Sariq: detal " + tb.id + " (label " + xd.Label + ") — skan va chek sariq paytida yuborildi");
            }
        }

        /// <summary>Sariq va yashilda bitta detal kaliti: ish fayli nomi + KDT id (bo'lmasa x:y) + MES label + buyurtma. 0.2.9: faqat
        /// id emas — list oxiriga yetmay to'xtatilgan kesishdan (OnLargeBoardFinished kelmagan) qolgan yozuv keyingi ishning SHU id li
        /// BOSHQA detalini yutmasin (0.2.8 da u detal yashilda skansiz va cheksiz qolardi). Label raqamlari har buyurtmada 1 dan
        /// boshlanadi va XML da buyurtma bo'lmasligi mumkin — shuning uchun fayl nomi ham kalitda.</summary>
        static string SariqKalit(TargetBoard tb, string fayl, int label, string buyurtma)
        {
            return Path.GetFileName(fayl ?? "").ToLowerInvariant() + "|" + (!string.IsNullOrEmpty(tb.id) ? tb.id : tb.x + ":" + tb.y)
                + "|" + label + "|" + (buyurtma ?? "");
        }

        public void OnFinishedProductCut(List<TargetBoard> targetBoardList)
        {
            Hodisa(c => c.OnFinishedProductCut(targetBoardList), "FinishedProductCut", () =>
            {
                if (targetBoardList == null || Mes == null) return;
                var ish = IshXml.Ol(IshFayli);
                CompleteBoard cb;
                lock (qulf) cb = listlar.Select(x => x == null ? null : x.CompleteBoard).FirstOrDefault(x => x != null);
                // shu detallar qaysi XML listdan: ular turgan KDT listining HAMMA detallari ovozi (bitta detal ovozidan ishonchli)
                BoardInfo ota = null;
                lock (qulf) ota = listlar.FirstOrDefault(x => x != null && x.TargetBoardList != null && targetBoardList.Any(t => t != null && x.TargetBoardList.Contains(t)));
                string otaFayl = ListFayli(ota);
                if (otaFayl.Length > 0 && !string.Equals(otaFayl, ish.Fayl, StringComparison.OrdinalIgnoreCase)) { XaritadanFayl(otaFayl); ish = IshXml.Ol(otaFayl); }
                int topildi, jami;
                int panelIshora = ish.KopchilikPaneli(ota != null ? ota.TargetBoardList.ToArray() : targetBoardList.ToArray(), out topildi, out jami);
                bool faylMos = panelIshora > 0;
                if (!faylMos && jami > 0)
                    Jurnal.Yoz("DIQQAT: ish fayli kesilayotgan listga MOS EMAS (" + topildi + "/" + jami + " detal topildi; fayl: " + (ish.Fayl.Length > 0 ? ish.Fayl : "yo'q")
                        + ") — MES labeli ishlatilmaydi");
                foreach (var tb in targetBoardList)
                {
                    if (tb == null || tb.isOffcuts) continue;
                    string usul;
                    usul = "-";
                    var xd = faylMos ? ish.Top(tb, panelIshora, out usul) : null;     // id ga ko'r-ko'rona ishonilmaydi — kod + o'lcham tekshiriladi
                    if (!faylMos) usul = "ish fayli listga mos emas";
                    if (usul != "id")
                        Jurnal.Yoz("Detal " + tb.id + " (" + tb.width + "x" + tb.length + ", printCode " + (tb.thirdPartyPrint != null ? tb.thirdPartyPrint.printCode : "-")
                            + "): XML bog'lash — " + usul + (xd != null ? " -> part id " + xd.Id + ", panel" + xd.Panel + ", label " + xd.Label : " — MES labeli ishlatilmaydi"));
                    int label = 0; string buyurtma = "";
                    bool mesniki = xd != null && (xd.Label > 0 || ish.BuyurtmaUmumiy.Length > 0);
                    if (mesniki)
                    {
                        if (xd.Label > 0) label = xd.Label;
                        else if (tb.thirdPartyPrint != null) int.TryParse(tb.thirdPartyPrint.printCode, out label);
                        ish.Buyurtma.TryGetValue(xd.Panel, out buyurtma);
                        buyurtma = string.IsNullOrEmpty(buyurtma) ? ish.BuyurtmaUmumiy : buyurtma;
                    }
                    // skan (= ish haqi) faqat arrachi MES ga kirgan bo'lsa; aks holda detal faqat ish jurnaliga yoziladi
                    bool skan = mesniki && label > 0 && Mes.Faol && Soz.MesYoqilgan;
                    bool sariqda = false;
                    if (mesniki && label > 0) lock (qulf) sariqda = sariqSkan.Remove(SariqKalit(tb, IshFayli, label, buyurtma));
                    if (sariqda)
                    {
                        // skan sariq paytida navbatga qo'yilgan — detal SKANLANGAN (0.2.9: arrachi oraliqda smenani yopgan bo'lsa ham;
                        // 0.2.8 da shunda stanokda ikkinchi chek chiqib, detal MES siz ish sifatida ham yozilardi)
                        skan = true;
                        Jurnal.Yoz("Detal " + tb.id + " (label " + label + "): skan va chek sariq paytida yuborilgan");
                    }
                    else if (skan) Mes.DetalKesildi(IshFayli, label, buyurtma);
                    else if (!mesniki) Jurnal.Yoz("Detal " + tb.id + ": MES ga tegishli emas" + (Soz.ChekLokal ? " — chek stanokda" : ""));
                    else if (!Mes.Faol && Soz.MesYoqilgan) Jurnal.Yoz("Detal " + tb.id + " (label " + label + "): arrachi MES ga kirmagan — skan yo'q, ish jurnaliga yozildi");
                    // Qolgan HAMMA detalga chek stanokda (egasi 2026-12-17; MES o'chiq bo'lsa ham — ChekLokal=1): MES detali bo'lsa
                    // MES ning o'zi chizgan chek va nusxa QR'i (keshdan), aks holda MES maketida, QR MXKDT:<id>
                    string yid = Guid.NewGuid().ToString("N"), chekQr = null, ism = "";
                    bool lokal = !skan && Soz.ChekLokal && Cheklar != null;
                    NusxaQator nq = null;
                    if (lokal)
                    {
                        if (mesniki && label > 0 && Nusxa != null) nq = Nusxa.Tanla(IshFayli, buyurtma, label);
                        chekQr = nq != null ? nq.Qr : Chek.Prefiks + yid;
                        var a = Mes.Faol && Smena != null ? Smena.Arrachi : null;
                        if (a != null) ism = a.Ism;
                    }
                    string mat = cb != null ? cb.material : ""; double qal = cb != null ? cb.thickness : 0;
                    long seq = Hisob != null ? Hisob.Detal(tb, IshFayli, label, buyurtma, skan, mat, qal, yid, chekQr, ism) : 0;
                    if (lokal)
                        Cheklar.Chiqar(new ChekMalumot
                        {
                            Qr = chekQr, YozuvId = yid, Seq = seq, Vaqt = DateTime.Now, Stanok = Soz.StanokNomi,
                            Uzunlik = tb.length, Eni = tb.width, Material = mat ?? "", Qalinlik = qal,
                            Fayl = Path.GetFileName(IshFayli ?? ""), Buyurtma = buyurtma ?? "", Label = label, Arrachi = ism,
                            Mesniki = mesniki, MesSiz = !Mes.Faol || !Soz.MesYoqilgan,
                            Nom = nq != null ? nq.Nom : "", Loyiha = nq != null ? nq.Loyiha : "", No = nq != null ? nq.No : 0, Soni = nq != null ? nq.Soni : 0,
                            Tekstura = (nq != null && nq.Tekstura) || (xd != null && xd.Tekstura),
                            PngYol = nq != null && Nusxa != null ? Nusxa.PngYol(nq.Qr) : "",
                        });
                }
            });
        }

        public void OnStatusChanged(MachineStatus status) { Hodisa(c => c.OnStatusChanged(status), "StatusChanged", () => { Holat = "Stanok: " + status; if (Arra != null) Arra.Holat(status); Yangila(); }); }

        void Xavfsiz(string nom, Action a)
        {
            if (Soz == null || !Soz.Yoqilgan) return;
            try { a(); } catch (Exception x) { Jurnal.Yoz(nom + ": " + x); }
        }

        void Yangila()
        {
            var q = Qatlam; var o = oyna;
            if (o == null) return;
            try { o.UIda(() => { if (q != null) q.HammasiniYangila(); o.Yangila(); }); } catch { }
        }

        // ------------------------------------------------------------------ Qatlam uchun
        public List<BoardInfo> MalumListlar() { lock (qulf) return new List<BoardInfo>(listlar); }
        public List<MiddleBoard> KesilayotganPolosalar() { lock (qulf) return new List<MiddleBoard>(polosalar); }

        // ------------------------------------------------------------------ yordamchilar
        static string Fayl(string papka, string nom)
        {
            if (string.IsNullOrEmpty(nom)) return "";
            if (Path.IsPathRooted(nom)) return nom;
            return string.IsNullOrEmpty(papka) ? nom : Path.Combine(papka, nom);
        }

        /// <summary>KDT listining ish fayli — listning o'zidan (CompleteBoard.folderName/fileName). 0.2.3: xarita shu bilan bo'yaladi
        /// (stanok 17.12: IshFayli faqat kesish boshlanganda yangilanardi — import qilingan yangi ish eski fayl bilan bo'yalgan).
        /// Bo'sh — listda fayl yo'li yo'q yoki fayl mavjud emas.</summary>
        public static string ListFayli(BoardInfo b)
        {
            try
            {
                var cb = b == null ? null : b.CompleteBoard;
                if (cb == null) return "";
                string f = Fayl(cb.folderName, cb.fileName);
                return f.Length > 0 && File.Exists(f) ? f : "";
            }
            catch { return ""; }
        }

        /// <summary>Xaritada yangi ish fayli ko'rindi — IshFayli shu bo'ladi (menyu, qayta chop etish, MES keshi uchun ham).</summary>
        public void XaritadanFayl(string f)
        {
            if (string.IsNullOrEmpty(f) || string.Equals(f, IshFayli, StringComparison.OrdinalIgnoreCase)) return;
            Jurnal.Yoz("Ish fayli (xaritadagi listdan): " + f + (string.IsNullOrEmpty(IshFayli) ? "" : "  [oldingi: " + IshFayli + "]"));
            IshFayli = f;
        }

        /// <summary>KDT oxirgi import qilgan fayl (Config\sawconfig.db dagi LastImportFileName) — faqat o'qish, faqat ZAXIRA
        /// (KDT ishga tushganda, xaritada list ko'rinmaguncha). SQLite faylida o'chirilgan eski kataklar ham bayt bo'lib qoladi —
        /// birinchi moslik eskirgan bo'lishi mumkin (stanok 17.12). Shuning uchun hamma moslikdan MAVJUD va eng yangi (yozilgan vaqti) fayl.</summary>
        string OxirgiImport()
        {
            var b = OqiBayt(Path.Combine(KdtPapka, "Config", "sawconfig.db"));
            string eng = ""; DateTime engT = DateTime.MinValue; var royxat = new List<string>();
            foreach (Match m in Regex.Matches(b, @"LastImportFileName([A-Za-z]:\\[^\x00-\x1F]*?\.xml)", RegexOptions.IgnoreCase))
            {
                string f = m.Groups[1].Value;
                if (royxat.Contains(f)) continue;
                royxat.Add(f);
                try { if (File.Exists(f)) { var t = File.GetLastWriteTimeUtc(f); if (t > engT) { engT = t; eng = f; } } } catch { }
            }
            Jurnal.Yoz("sawconfig.db LastImportFileName: " + royxat.Count + " ta moslik" + (royxat.Count > 1 ? " (" + string.Join(" | ", royxat.ToArray()) + ")" : "")
                + "; zaxira ish fayli: " + (eng.Length > 0 ? eng : "yo'q") + ". Xaritada list ko'ringach fayl listdan olinadi.");
            return eng;
        }

        string KdtPlcPorti()
        {
            var m = Regex.Match(OqiBayt(Path.Combine(KdtPapka, "Config", "sawconfig.db")), @"SerialPortName(COM\d+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "COM2";
        }

        static string OqiBayt(string f)
        {
            try
            {
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var b = new byte[s.Length]; int n = 0; while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; }
                    return Encoding.UTF8.GetString(b);
                }
            }
            catch { return ""; }
        }
    }
}
