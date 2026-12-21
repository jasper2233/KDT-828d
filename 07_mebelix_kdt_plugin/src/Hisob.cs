// MebeliX qo'shimcha — stanokda qilingan HAR ish va stanok holati jurnali (egasining qoidasi, 2026-12-17).
//  * Stanok MES siz ham ishlaydi (KDT va MebeliX teng — KDT hech qachon to'silmaydi). MES yoqilgan stanokda
//    (Soz.MesYoqilgan) har list, detal, daqiqalik arra statistikasi va soniyalik holat (OYY) shu jurnalga yoziladi —
//    arrachi MES ga kirganmi-yo'qmi (`mes`) bilan.
//  * Arrachi MES ga kirgach jurnal o'zi MES ga ketadi (POST /api/v1/bridge-agents/kdt-ish) va kirgan paytda uzluksiz ketib
//    turadi; internet uzilsa — stanokda kutadi, tiklanganda ketadi. Hisob-kitob (ish haqi, ushlanma, OYY) MES da.
//  * MES siz qilingan ish (`mes=false`) MES ga kirgan arrachining hisobiga yoziladi — kirish oynasi buni OLDINDAN ko'rsatadi.
//  * Zanjir: fayl qatori {"m":"<yozuv JSON matni>","h":"<xesh>"}, h = sha256(oldingi_h + "|" + m) ning birinchi 32 hex
//    belgisi; m ichida "oldingi" = oldingi h. Fayl o'chirilsa/tahrirlansa MES buni ko'radi.
//  * Fayllar: <plugin\MebeliX>\malumot\jurnal\ish_yyyy-MM-dd.jsonl (kunlik, faqat qo'shiladi) va ish_holat.txt
//    (oxirgi raqam, xesh va MES ga yuborilgan joy). 1 oydan eski VA MES ga yuborilgan kunlar o'chiriladi; yuborilmagani
//    hech qachon o'chirilmaydi. KDT fayllariga tegilmaydi.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using PanelSaw.Base;

namespace Mebelix.KdtQoshimcha
{
    public class MesSizXulosa
    {
        public int Listlar, Detallar, MesDetallar, BegonaDetallar;
        public double Kvadrat;          // m²
        public DateTime? Dan, Gacha;
        public bool Bor { get { return Listlar + Detallar > 0; } }
        public string Matn()
        {
            if (!Bor) return "";
            return Listlar + " list, " + Detallar + " detal (" + Kvadrat.ToString("0.##", CultureInfo.InvariantCulture) + " m²" +
                   (BegonaDetallar > 0 ? ", shundan MES ga tegishli bo'lmagan fayldan " + BegonaDetallar : "") + ")" +
                   (Dan.HasValue ? ", " + Dan.Value.ToString("dd.MM HH:mm") + " – " + Gacha.Value.ToString("dd.MM HH:mm") : "");
        }
    }

    public class Hisob
    {
        public const int SaqlashKun = 31;          // egasi: stanokda 1 oy saqlanadi, eskisi orqadan o'chiriladi
        readonly Plagin p;
        readonly string papka, holatFayl;
        readonly object qulf = new object();
        readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        long seq; string oxirgiXesh = "";
        // MES ga yuborilgan joy: qaysi kunlik fayl, nechanchi qator (0 dan), oxirgi yuborilgan seq
        string yubKun = ""; int yubQator; long yubSeq;
        DateTime keyingiUrinish = DateTime.MinValue; int kutishSoniya = 30; bool yoqLoglandi;
        public string OxirgiXato = "";
        public long NavbatSoni { get { return Math.Max(0, seq - yubSeq); } }

        public Hisob(Plagin plagin, string malumotPapka)
        {
            p = plagin; papka = Path.Combine(malumotPapka, "jurnal");
            holatFayl = Path.Combine(malumotPapka, "ish_holat.txt");
            try
            {
                Directory.CreateDirectory(papka);
                if (File.Exists(holatFayl))
                    foreach (var q in File.ReadAllLines(holatFayl))
                    {
                        int i = q.IndexOf('='); if (i < 0) continue;
                        string k = q.Substring(0, i), v = q.Substring(i + 1).Trim();
                        if (k == "seq") long.TryParse(v, out seq);
                        if (k == "xesh") oxirgiXesh = v;
                        if (k == "yub_kun") yubKun = v;
                        if (k == "yub_qator") int.TryParse(v, out yubQator);
                        if (k == "yub_seq") long.TryParse(v, out yubSeq);
                    }
                Tozala();
            }
            catch (Exception x) { Jurnal.Yoz("Ish jurnali holati o'qilmadi: " + x.Message); }
        }

        static string Vaqt(DateTime t) { return t.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture); }

        static string Xesh(string s)
        {
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 32).ToLowerInvariant();
        }

        void HolatniSaqla()
        {
            File.WriteAllText(holatFayl, "seq=" + seq + "\r\nxesh=" + oxirgiXesh + "\r\nyub_kun=" + yubKun + "\r\nyub_qator=" + yubQator + "\r\nyub_seq=" + yubSeq + "\r\n", new UTF8Encoding(false));
        }

        string KunFayli(string kun) { return Path.Combine(papka, "ish_" + kun + ".jsonl"); }

        // Fayllar bir vaqtda yoziladi va o'qiladi (KDT hodisa oqimlari / MES oqimi / kirish oynasi) — hammasi ReadWrite ulashuv bilan
        static void Qosh(string f, string matn)
        {
            var b = new UTF8Encoding(false).GetBytes(matn);
            using (var s = new FileStream(f, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) s.Write(b, 0, b.Length);
        }

        static List<string> Qatorlar(string f)
        {
            string matn;
            using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var o = new StreamReader(s, Encoding.UTF8)) matn = o.ReadToEnd();
            // faqat to'liq yozilgan qatorlar (oxiri \n) — yozilayotgan qator keyingi safar olinadi
            var r = matn.Split('\n').ToList();
            r.RemoveAt(r.Count - 1);
            return r.Select(q => q.TrimEnd('\r')).ToList();
        }

        /// <summary>Yozuv qo'shadi (MES yoqilgan stanokda). Hech qachon istisno chiqarmaydi.
        /// Qaytaradi: yozuv raqami (seq), yozilmasa 0. `id` — oldindan berilgan yozuv id si (chekdagi QR uchun).</summary>
        public long Yoz(string tur, Dictionary<string, object> m, string id = null)
        {
            try
            {
                // MES bu stanokda ishlatilmaydi VA stanok cheki o'chiq — hisob yuritilmaydi. 0.2.3 (egasi 17.12, A yo'l: chek doim
                // MebeliX niki, MES ochiq ham yopiq ham): stanok cheki yoqiq bo'lsa har detal ID si jurnalga yoziladi (chek QR shu ID bilan).
                if (!p.Soz.MesYoqilgan && !p.Soz.ChekLokal) return 0;
                bool faol = p.Mes != null && p.Mes.Faol;
                var a = faol && p.Smena != null ? p.Smena.Arrachi : null;
                var hozir = DateTime.Now;
                lock (qulf)
                {
                    var y = new Dictionary<string, object>
                    {
                        { "id", string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id }, { "seq", ++seq }, { "vaqt", Vaqt(hozir) }, { "tur", tur },
                        { "mes", faol }, { "arrachi_id", a != null ? (object)a.EmployeeId : null },
                    };
                    foreach (var kv in m) y[kv.Key] = kv.Value;
                    y["oldingi"] = oxirgiXesh;
                    string tana = js.Serialize(y);
                    oxirgiXesh = Xesh(oxirgiXesh + "|" + tana);
                    string qator = js.Serialize(new Dictionary<string, object> { { "m", tana }, { "h", oxirgiXesh } }) + "\r\n";
                    string kun = hozir.ToString("yyyy-MM-dd");
                    Qosh(KunFayli(kun), qator);
                    if (yubKun.Length == 0) { yubKun = kun; yubQator = 0; }
                    HolatniSaqla();
                    return seq;
                }
            }
            catch (Exception x) { Jurnal.Yoz("Ish jurnaliga yozilmadi (" + tur + "): " + x.Message); return 0; }
        }

        // ------------------------------------------------------------------ KDT hodisalaridan
        public void List(CompleteBoard cb, IshXml ish)
        {
            if (cb == null) return;
            Yoz("list", new Dictionary<string, object>
            {
                { "fayl", Path.GetFileName(cb.fileName ?? "") }, { "fayl_hash", cb.fileHash }, { "ish_guid", cb.workGuid }, { "list_guid", cb.panelGuid },
                { "list_no", cb.noInFile }, { "material", cb.material }, { "qalinlik", cb.thickness }, { "uzunlik", cb.length }, { "eni", cb.width },
                { "buyurtma", ish != null ? ish.BuyurtmaUmumiy : "" }, { "mes_fayl", ish != null && ish.MesFayli },
                { "mes_ish_id", p.Ishlar != null ? p.Ishlar.FaylIshi(cb.fileName) : null },
            });
        }

        public void ListTugadi(CompleteBoard cb)
        {
            Yoz("list_tugadi", new Dictionary<string, object> { { "list_guid", cb != null ? cb.panelGuid : null }, { "fayl", cb != null ? Path.GetFileName(cb.fileName ?? "") : "" } });
        }

        /// <summary>Omborga qoladigan qoldiq kesildi (list tugadi, egasi 18.12). MES `kdt-ish` uni MX bo'lagiga bog'lab `kutish` → `ombor`
        /// qiladi: buyurtma + shu listdagi detal labellari (karta) + o'lcham; `chek` — chekdagi QR.</summary>
        public long Qoldiq(string fayl, string buyurtma, IList<int> labellar, double uzunlik, double eni, string material, double qalinlik,
                           string remnantNo, int panel, int listNo, string loyiha, string id, string chek, string manba)
        {
            return Yoz("qoldiq", new Dictionary<string, object>
            {
                { "fayl", Path.GetFileName(fayl ?? "") }, { "buyurtma", buyurtma ?? "" }, { "labellar", labellar != null ? labellar.ToArray() : new int[0] },
                { "uzunlik", uzunlik }, { "eni", eni }, { "material", material ?? "" }, { "qalinlik", qalinlik },
                { "remnant_no", remnantNo ?? "" }, { "panel", panel }, { "list_no", listNo }, { "loyiha", loyiha ?? "" },
                { "chek", chek ?? "" }, { "qr_manba", manba ?? "" },
            }, id);
        }

        /// <summary>Kesilgan detal. `chek` — stanokda chiqqan chekdagi QR (Chek.cs), `arrachi` — chekdagi ism. Qaytaradi: seq (0 — yozilmadi).</summary>
        public long Detal(TargetBoard tb, string fayl, int label, string buyurtma, bool skan, string material, double qalinlik,
                          string id = null, string chek = null, string arrachi = null)
        {
            var m = new Dictionary<string, object>
            {
                { "fayl", Path.GetFileName(fayl ?? "") }, { "detal_id", tb.id }, { "uzunlik", tb.length }, { "eni", tb.width }, { "tekstura", tb.texture },
                { "material", material ?? "" }, { "qalinlik", qalinlik },
                { "label", label }, { "buyurtma", buyurtma ?? "" }, { "skan", skan },
            };
            if (!string.IsNullOrEmpty(chek)) { m["chek"] = chek; if (!string.IsNullOrEmpty(arrachi)) m["arrachi"] = arrachi; }
            return Yoz("detal", m, id);
        }

        /// <summary>Stanokda chiqqan cheklar (oxirgi `kun` kun, yangisi birinchi) — qayta chiqarish oynasi uchun. Fon oqimida chaqiring.</summary>
        public List<ChekMalumot> Cheklar(int kun)
        {
            var r = new List<ChekMalumot>();
            try
            {
                string chegara = DateTime.Now.AddDays(-kun).ToString("yyyy-MM-dd");
                var fayllar = Directory.GetFiles(papka, "ish_*.jsonl").Where(f => string.CompareOrdinal(Path.GetFileNameWithoutExtension(f).Substring(4), chegara) >= 0)
                                       .OrderByDescending(f => f, StringComparer.Ordinal);
                foreach (var f in fayllar)
                {
                    var bu = new List<ChekMalumot>();
                    foreach (var q in Qatorlar(f))
                    {
                        if (q.IndexOf("chek", StringComparison.Ordinal) < 0) continue;
                        try
                        {
                            var q0 = js.DeserializeObject(q) as Dictionary<string, object>;
                            var y = q0 != null && q0.ContainsKey("m") ? js.DeserializeObject(Convert.ToString(q0["m"])) as Dictionary<string, object> : null;
                            string tur = y != null ? Convert.ToString(y["tur"]) : "";
                            if (y == null || (tur != "detal" && tur != "qoldiq") || !y.ContainsKey("chek")) continue;
                            Func<string, string> s = k => y.ContainsKey(k) && y[k] != null ? Convert.ToString(y[k], CultureInfo.InvariantCulture) : "";
                            Func<string, double> d = k => { double v; return double.TryParse(s(k), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0; };
                            DateTime t; DateTime.TryParse(s("vaqt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
                            int label; int.TryParse(s("label"), out label);
                            bool mes = y["mes"] is bool && (bool)y["mes"];
                            bu.Add(new ChekMalumot
                            {
                                Qr = s("chek"), YozuvId = s("id"), Seq = (long)d("seq"), Vaqt = t, Stanok = p.Soz.StanokNomi,
                                Uzunlik = d("uzunlik"), Eni = d("eni"), Material = s("material"), Qalinlik = d("qalinlik"),
                                Fayl = s("fayl"), Buyurtma = s("buyurtma"), Label = label, Arrachi = s("arrachi"),
                                Mesniki = label > 0 || s("buyurtma").Trim().Length > 0, MesSiz = !mes,
                                Qoldiq = tur == "qoldiq", ListNo = (int)d("list_no"), Loyiha = s("loyiha"),
                            });
                        }
                        catch { }
                    }
                    bu.Reverse(); r.AddRange(bu);
                }
            }
            catch (Exception x) { Jurnal.Yoz("Cheklar o'qilmadi: " + x.Message); }
            return r;
        }

        // ------------------------------------------------------------------ yuborilmagan yozuvlar
        /// <summary>Yuborilgan joydan boshlab ko'pi bilan n qator (qulfsiz o'qiladi). Chiqish: keyingi joy (kun, qator) va oxirgi seq.</summary>
        List<string> Oqi(int n, out string kun, out int qatorNo, out long oxSeq)
        {
            string bKun; int bQator; long bSeq;
            lock (qulf) { bKun = yubKun; bQator = yubQator; bSeq = yubSeq; }
            var r = new List<string>(); kun = bKun; qatorNo = bQator; oxSeq = bSeq;
            if (bKun.Length == 0) return r;
            var kunlar = Directory.GetFiles(papka, "ish_*.jsonl").Select(f => Path.GetFileNameWithoutExtension(f).Substring(4))
                                  .Where(k => string.CompareOrdinal(k, bKun) >= 0).OrderBy(k => k, StringComparer.Ordinal).ToList();
            foreach (var k in kunlar)
            {
                var qatorlar = Qatorlar(KunFayli(k));
                int bosh = k == bKun ? bQator : 0;
                int i = bosh;
                for (; i < qatorlar.Count && r.Count < n; i++)
                {
                    if (qatorlar[i].Trim().Length == 0) continue;
                    r.Add(qatorlar[i]);
                }
                kun = k; qatorNo = i;
                if (r.Count >= n) break;
            }
            if (r.Count > 0)
            {
                try
                {
                    var q0 = (Dictionary<string, object>)js.DeserializeObject(r[r.Count - 1]);
                    var y = (Dictionary<string, object>)js.DeserializeObject((string)q0["m"]);
                    oxSeq = Convert.ToInt64(y["seq"]);
                }
                catch { oxSeq = bSeq + r.Count; }
            }
            return r;
        }

        /// <summary>MES ga hali bormagan, MES siz qilingan ish (kirish oynasida arrachiga ko'rsatiladi). Fon oqimida chaqiring.</summary>
        public MesSizXulosa MesSiz()
        {
            var r = new MesSizXulosa();
            try
            {
                List<string> qatorlar; string k; int q; long s;
                qatorlar = Oqi(int.MaxValue, out k, out q, out s);
                foreach (var qq in qatorlar)
                {
                    var q0 = js.DeserializeObject(qq) as Dictionary<string, object>;
                    var y = q0 != null && q0.ContainsKey("m") ? js.DeserializeObject(Convert.ToString(q0["m"])) as Dictionary<string, object> : null;
                    if (y == null || !(y["mes"] is bool) || (bool)y["mes"]) continue;
                    string tur = Convert.ToString(y["tur"]);
                    if (tur == "list") r.Listlar++;
                    else if (tur == "detal")
                    {
                        r.Detallar++;
                        if (Convert.ToInt32(y["label"]) > 0) r.MesDetallar++; else r.BegonaDetallar++;
                        r.Kvadrat += Convert.ToDouble(y["uzunlik"]) * Convert.ToDouble(y["eni"]) / 1e6;
                    }
                    else continue;
                    DateTime t;
                    if (DateTime.TryParse(Convert.ToString(y["vaqt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                    {
                        if (!r.Dan.HasValue || t < r.Dan) r.Dan = t;
                        if (!r.Gacha.HasValue || t > r.Gacha) r.Gacha = t;
                    }
                }
            }
            catch (Exception x) { Jurnal.Yoz("MES siz ish xulosasi: " + x.Message); }
            return r;
        }

        // ------------------------------------------------------------------ MES ga yuborish (MesKlient fon oqimidan, faqat arrachi kirgan bo'lsa)
        /// <summary>Navbatdagi yozuvlarni 200 tadan yuboradi (bir chaqiriqda ko'pi bilan 20 paket). Faqat MES qabul qilgani o'tadi.</summary>
        public void Yubor()
        {
            if (p.Mes == null || !p.Mes.Faol || DateTime.Now < keyingiUrinish) return;
            for (int paketNo = 0; paketNo < 20 && p.Mes.Faol; paketNo++)
            {
                try
                {
                    List<string> paket; string kun; int qatorNo; long oxSeq;
                    paket = Oqi(200, out kun, out qatorNo, out oxSeq);
                    if (paket.Count == 0) return;
                    var tana = "{\"yozuvlar\":[" + string.Join(",", paket) + "]}";
                    int kod; string javob = p.Mes.SorovXom("POST", "/api/v1/bridge-agents/kdt-ish", tana, out kod);
                    if (kod == 200)
                    {
                        lock (qulf) { yubKun = kun; yubQator = qatorNo; yubSeq = oxSeq; HolatniSaqla(); }
                        if (paket.Count >= 50 || NavbatSoni == 0) Jurnal.Yoz("Ish jurnali MES ga yuborildi: " + paket.Count + " yozuv, navbatda " + NavbatSoni);
                        OxirgiXato = ""; kutishSoniya = 30; yoqLoglandi = false;
                        continue;
                    }
                    OxirgiXato = "kdt-ish HTTP " + kod;
                    if (kod == 404) { if (!yoqLoglandi) Jurnal.Yoz("MES da kdt-ish hali yo'q (404) — jurnal stanokda saqlanadi, 10 daqiqadan keyin qayta"); yoqLoglandi = true; keyingiUrinish = DateTime.Now.AddMinutes(10); return; }
                    if (kod != 0) Jurnal.Yoz("Ish jurnali yuborilmadi (HTTP " + kod + "): " + (javob ?? "").Substring(0, Math.Min(300, (javob ?? "").Length)));
                    kutishSoniya = Math.Min(600, kutishSoniya * 2);
                    keyingiUrinish = DateTime.Now.AddSeconds(kutishSoniya);
                    return;
                }
                catch (Exception x) { OxirgiXato = x.Message; Jurnal.Yoz("Ish jurnali yuborish: " + x.Message); keyingiUrinish = DateTime.Now.AddMinutes(1); return; }
            }
        }

        // ------------------------------------------------------------------ 1 oylik saqlash
        /// <summary>1 oydan eski VA MES ga to'liq yuborilgan kunlik fayllarni o'chiradi (MebeliX jurnali, MebeliX loglari).</summary>
        public void Tozala()
        {
            try
            {
                string chegara = DateTime.Now.AddDays(-SaqlashKun).ToString("yyyy-MM-dd");
                lock (qulf)
                    foreach (var f in Directory.GetFiles(papka, "ish_*.jsonl"))
                    {
                        string k = Path.GetFileNameWithoutExtension(f).Substring(4);
                        // yuborilgan joydan oldingi kun (to'liq yuborilgan) va 1 oydan eski
                        if (string.CompareOrdinal(k, chegara) < 0 && yubKun.Length > 0 && string.CompareOrdinal(k, yubKun) < 0) File.Delete(f);
                    }
                if (Jurnal.Papka != null && Directory.Exists(Jurnal.Papka))
                    foreach (var f in Directory.GetFiles(Jurnal.Papka, "*.log"))
                        if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-SaqlashKun)) File.Delete(f);
            }
            catch (Exception x) { Jurnal.Yoz("Eski jurnallarni tozalash: " + x.Message); }
        }
    }
}
