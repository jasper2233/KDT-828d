// MebeliX qo'shimcha — KDT ish faylidagi (XML) MebeliX belgilarini o'qish. Faqat o'qiydi.
// MX kroy `kdt_presize_xml` postprotsessori yozadigan atributlar (KDT ularni e'tiborsiz qoldiradi):
//   <panelN mebelix_order="B-2026-047" mebelix_qoldiq_list="1" ...>
//   <part type="1" id=".." texture="1" mebelix_label="114" mebelix_nostandart="1" .../>
//   <part type="3" id=".." mebelix_qoldiq="ombor|mijoz" mebelix_remnant_no="12" .../>
// KDT ning `TargetBoard.id` / `LowerLevelCut.id` = shu `<part id>`.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using PanelSaw.Base;

namespace Mebelix.KdtQoshimcha
{
    public class XmlDetal
    {
        public string Id, Type, PrintCode, Qoldiq, RemnantNo;
        public int Label;            // MES label_num (mebelix_label); 0 = yo'q
        public bool Nostandart, Tekstura;
        public int Panel;            // panelN raqami
        public string Code = "";     // <part code> — loyihadagi detal kodi
        public float Boy, En;        // nominal o'lcham `<parts><part code l w>`: bo'yi (birinchi yoziladi) va eni; 0 = noma'lum
        public float Cut, PolosaEni; // xaritadagi o'lchami: `cut` va ota polosa `w` (KDT TargetBoard: length/width shu ikkisi)
    }

    public class IshXml
    {
        public string Fayl = "";
        public DateTime Vaqt;
        public readonly Dictionary<string, XmlDetal> Detallar = new Dictionary<string, XmlDetal>();
        public readonly Dictionary<int, string> Buyurtma = new Dictionary<int, string>();    // panelN -> mebelix_order
        public readonly HashSet<int> QoldiqList = new HashSet<int>();                         // ombordagi qoldiqdan olingan listlar
        public readonly Dictionary<int, string> Material = new Dictionary<int, string>();     // panelN -> material (tekstura listniki)
        public readonly Dictionary<int, float[]> ListOlcham = new Dictionary<int, float[]>();  // panelN -> {l, w}
        public string BuyurtmaUmumiy = "";

        static readonly object qulf = new object();
        static readonly Dictionary<string, IshXml> kesh = new Dictionary<string, IshXml>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Fayl o'zgarmagan bo'lsa keshdan beradi. Xato bo'lsa bo'sh obyekt (KDT ishiga ta'sir yo'q).</summary>
        public static IshXml Ol(string fayl)
        {
            lock (qulf)
            {
                try
                {
                    // 0.2.3: fayl yo'q bo'lsa — BO'SH (oldingi ish fayli QAYTARILMAYDI: stanok 17.12 — eski fayl boshqa ish detallarini bo'yagan)
                    if (string.IsNullOrEmpty(fayl) || !File.Exists(fayl)) return new IshXml();
                    var t = File.GetLastWriteTimeUtc(fayl);
                    IshXml x;
                    if (kesh.TryGetValue(fayl, out x) && x.Vaqt == t) return x;
                    x = new IshXml { Fayl = fayl, Vaqt = t };
                    x.Oqi();
                    if (kesh.Count > 8) kesh.Clear();
                    kesh[fayl] = x;
                    return x;
                }
                catch (Exception e) { Jurnal.Yoz("Ish XML o'qilmadi (" + fayl + "): " + e.Message); return new IshXml(); }
            }
        }

        void Oqi()
        {
            var d = new XmlDocument();
            d.Load(Fayl);
            var root = d.DocumentElement;
            if (root == null) return;
            foreach (XmlNode n in root.ChildNodes)
            {
                var p = n as XmlElement;
                if (p == null || !p.Name.StartsWith("panel")) continue;
                int no; int.TryParse(p.Name.Substring(5), out no);
                string b = p.GetAttribute("mebelix_order");
                if (b.Length > 0) { Buyurtma[no] = b; if (BuyurtmaUmumiy.Length == 0) BuyurtmaUmumiy = b; }
                if (p.GetAttribute("mebelix_qoldiq_list") == "1") QoldiqList.Add(no);
                Material[no] = p.GetAttribute("material").Trim();
                float pl, pw;
                if (float.TryParse(p.GetAttribute("l"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pl)
                    && float.TryParse(p.GetAttribute("w"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pw))
                    ListOlcham[no] = new[] { pl, pw };
                foreach (XmlElement e in p.GetElementsByTagName("part"))
                {
                    var x = new XmlDetal
                    {
                        Id = e.GetAttribute("id"), Type = e.GetAttribute("type"), PrintCode = e.GetAttribute("print_code"),
                        Qoldiq = e.GetAttribute("mebelix_qoldiq"), RemnantNo = e.GetAttribute("mebelix_remnant_no"),
                        Nostandart = e.GetAttribute("mebelix_nostandart") == "1",
                        Tekstura = e.HasAttribute("texture") && e.GetAttribute("texture").Trim() != "0",
                        Panel = no,
                    };
                    int.TryParse(e.GetAttribute("mebelix_label"), out x.Label);
                    x.Code = e.GetAttribute("code").Trim();
                    x.PrintCode = (x.PrintCode ?? "").Trim();
                    float.TryParse(e.GetAttribute("cut"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x.Cut);
                    var ota = e.ParentNode as XmlElement;
                    if (ota != null) float.TryParse(ota.GetAttribute("w"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x.PolosaEni);
                    if (x.Id.Length > 0) Detallar[x.Id] = x;
                }
            }
            // <parts><part code="140" l="986" w="400" .../></parts> — nominal bo'y (l) va en (w). Teksturali detal burilmaydi
            // (MX Kroy: can_rotate = not grain) — uning bo'yi list teksturasi bo'ylab; xaritada list yo'nalishi shundan aniqlanadi.
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var nominal = new Dictionary<string, float[]>();
            foreach (XmlNode n in root.ChildNodes)
            {
                var ps = n as XmlElement;
                if (ps == null || ps.Name != "parts") continue;
                foreach (XmlNode c in ps.ChildNodes)
                {
                    var e = c as XmlElement; float l, w;
                    if (e == null || e.Name != "part" || e.GetAttribute("code").Length == 0) continue;
                    if (float.TryParse(e.GetAttribute("l"), System.Globalization.NumberStyles.Float, ic, out l) &&
                        float.TryParse(e.GetAttribute("w"), System.Globalization.NumberStyles.Float, ic, out w))
                        nominal[e.GetAttribute("code")] = new[] { l, w };
                }
            }
            float[] lw;
            foreach (var x in Detallar.Values)
                if (x.Type == "1" && x.Code.Length > 0 && nominal.TryGetValue(x.Code, out lw)) { x.Boy = lw[0]; x.En = lw[1]; }
            foreach (var x in Detallar.Values)
            {
                if (x.Type == "2") continue;                       // polosa — detal emas
                if (x.PrintCode.Length > 0) Qosh(boPrint, x.PrintCode, x);
                if (x.Code.Length > 0) Qosh(boKod, x.Code, x);
            }
        }

        readonly Dictionary<string, List<XmlDetal>> boPrint = new Dictionary<string, List<XmlDetal>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<XmlDetal>> boKod = new Dictionary<string, List<XmlDetal>>(StringComparer.OrdinalIgnoreCase);
        static void Qosh(Dictionary<string, List<XmlDetal>> d, string k, XmlDetal x)
        {
            List<XmlDetal> l;
            if (!d.TryGetValue(k, out l)) d[k] = l = new List<XmlDetal>();
            l.Add(x);
        }

        /// <summary>KDT detalini (TargetBoard) XML dagi detalga bog'lash. STANOK 17.12: KDT xotirasidagi TargetBoard.id XML dagi
        /// &lt;part id&gt; ga TENG EMAS (KDT ish rejasini qayta raqamlaydi) — id ga ishonib bo'lmaydi. Shuning uchun: id bo'yicha
        /// topilgani faqat kodi (print_code/code, KDT ProcessInfo dan) va xaritadagi o'lchami mos kelsa qabul qilinadi; aks holda
        /// kod + o'lcham bo'yicha qidiriladi (bir turdagi detallarning label/nostandart/tekstura/buyurtmasi bir xil). panelIshora —
        /// list paneli (ko'pchilik ovozi), bo'lsa shu paneldagisi afzal. Topilmasa — null (MES labeli ISHLATILMAYDI).</summary>
        public XmlDetal Top(TargetBoard tb, int panelIshora, out string usul)
        {
            usul = "-";
            if (tb == null) return null;
            var pi = tb.thirdPartyPrint;
            string pc = pi != null && pi.printCode != null ? pi.printCode.Trim() : "";
            string kod = pi != null && pi.p_code != null ? pi.p_code.Trim() : "";
            var xd = Detal(tb.id);
            if (xd != null && xd.Type != "2" && OlchamMos(xd, tb) && KodMos(xd, pc, kod) && (panelIshora <= 0 || xd.Panel == panelIshora)) { usul = "id"; return xd; }
            List<XmlDetal> nom = null;
            if (pc.Length > 0) boPrint.TryGetValue(pc, out nom);
            if ((nom == null || nom.Count == 0) && kod.Length > 0) boKod.TryGetValue(kod, out nom);
            if ((nom == null || nom.Count == 0) && pc.Length > 0) boKod.TryGetValue(pc, out nom);
            if (nom == null || nom.Count == 0) { usul = pc.Length + kod.Length > 0 ? "kod XML da yo'q" : "ProcessInfo yo'q, id mos emas"; return null; }
            XmlDetal birinchi = null;
            foreach (var x in nom)
            {
                if (!OlchamMos(x, tb)) continue;
                if (x.Panel == panelIshora) { usul = "kod+o'lcham"; return x; }
                if (birinchi == null) birinchi = x;
            }
            if (birinchi != null) { usul = "kod+o'lcham"; return birinchi; }
            usul = "kod bor, o'lcham mos emas";
            return null;
        }

        public XmlDetal Top(TargetBoard tb) { string u; return Top(tb, -1, out u); }

        /// <summary>KDT listi (yoki uning detallari) qaysi XML panelga tegishli — detallarning ko'pchilik ovozi; -1 = noma'lum.</summary>
        public int KopchilikPaneli(IEnumerable<TargetBoard> tbs)
        {
            int topildi, jami;
            return KopchilikPaneli(tbs, out topildi, out jami);
        }

        /// <summary>Ko'pchilik ovozi. Ish fayli shu KDT listiga MOS EMAS (detallarning yarmidan kami topildi) bo'lsa -1 —
        /// unda rang, tekstura va chek labeli BERILMAYDI (boshqa ish faylidan noto'g'ri label chiqmasin).</summary>
        public int KopchilikPaneli(IEnumerable<TargetBoard> tbs, out int topildi, out int jami)
        {
            topildi = 0; jami = 0;
            var ovoz = new Dictionary<int, int>();
            if (tbs != null)
                foreach (var tb in tbs)
                {
                    if (tb == null || tb.isOffcuts) continue;
                    jami++;
                    string u; var x = Top(tb, -1, out u);
                    if (x == null) continue;
                    topildi++;
                    int v; ovoz.TryGetValue(x.Panel, out v); ovoz[x.Panel] = v + 1;
                }
            if (jami == 0 || topildi * 2 < jami) return -1;
            int p = -1, eng = 0;
            foreach (var kv in ovoz) if (kv.Value > eng) { eng = kv.Value; p = kv.Key; }
            return p;
        }

        static bool KodMos(XmlDetal x, string pc, string kod)
        {
            if (pc.Length == 0 && kod.Length == 0) return true;
            return (pc.Length > 0 && (Teng(pc, x.PrintCode) || Teng(pc, x.Code))) || (kod.Length > 0 && (Teng(kod, x.Code) || Teng(kod, x.PrintCode)));
        }

        static bool Teng(string a, string b) { return b.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static bool OlchamMos(XmlDetal x, TargetBoard tb)
        {
            if (x.Cut <= 0 || x.PolosaEni <= 0) return true;    // XML da o'lcham yo'q (eski/boshqa fayl) — tekshirib bo'lmaydi, rad etilmaydi
            const float e = 0.6f;
            return (Math.Abs(tb.length - x.Cut) < e && Math.Abs(tb.width - x.PolosaEni) < e)
                || (Math.Abs(tb.width - x.Cut) < e && Math.Abs(tb.length - x.PolosaEni) < e);
        }

        /// <summary>Fayl MebeliX tizimidan (MX kroy / MES): buyurtma yoki MES label belgisi bor.</summary>
        public bool MesFayli { get { return BuyurtmaUmumiy.Length > 0 || Detallar.Values.Any(d => d.Label > 0); } }

        public XmlDetal Detal(string id)
        {
            XmlDetal x;
            return id != null && Detallar.TryGetValue(id, out x) ? x : null;
        }
    }
}
