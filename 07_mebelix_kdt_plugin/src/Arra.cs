// MebeliX qo'shimcha — arralar resursi va stanok ish vaqti (MES ga tegishli bo'lmagan ishlarda ham DOIM hisoblanadi).
//  * Asosiy arra metraji: KDT ning o'z hisoblagichi "Total sawing length" (tbxAllCutLenght, m) o'sishidan.
//    Operator uni nolga tushirsa (savatcha tugmasi) — manfiy sakrash e'tiborsiz qoldiriladi.
//  * Podrezka (kichik arra, detal tagidan paz ochadi): xuddi shu masofa, «Подрезная пила» yoniq bo'lsa
//    (PodrezkaManba=avto) yoki doim / hech qachon.
//  * Ish vaqti: KDT holati Processing bo'lgan vaqt (OnStatusChanged).
//  * Chegara (admin sozlaydi) oshsa — KDT oynasi ustida katta ogohlantirish; ✕ bilan yopiladi va belgilangan
//    oraliqdan keyin yana chiqadi (arra almashtirilmaguncha).
//  * Hisoblagichlar plagin papkasidagi mebelix_arra.txt da saqlanadi (KDT ichida, MES siz ham). Har daqiqadagi farq
//    (asosiy/podrezka metri, ish soniyasi) va har holat o'zgarishi (soniya aniqligida — OYY) ish jurnaliga (Hisob.cs)
//    yoziladi; arrachi MES ga kirgach hammasi o'zi MES ga ketadi (egasining qoidasi, 2026-12-17).
//  * KDT hisoblagichining oxirgi qiymati ham saqlanadi: plagin ishlamagan paytda (KDT plaginsiz ochilgan) kesilgan
//    masofa ham keyingi ishga tushishda hisobga qo'shiladi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    public class Arra
    {
        readonly Plagin p;
        readonly string fayl;
        readonly object qulf = new object();
        public double AsosiyM, PodrezkaM;                 // joriy arralar (oxirgi almashtirishdan beri)
        public DateTime AsosiyAlmashgan = DateTime.Now, PodrezkaAlmashgan = DateTime.Now;
        public double JamiIshSoniya;
        double oxirgiKdt = -1;                            // KDT hisoblagichining oxirgi qiymati (shu seansda)
        double saqlanganKdt = -1;                         // oldingi seansdan (faylda)
        DateTime? ishBoshi;
        // oxirgi daqiqadagi farqlar (ish jurnaliga)
        double dAsosiy, dPodrezka, dIsh;
        string holat = "ready";

        public Arra(Plagin plagin, string papka)
        {
            p = plagin; fayl = Path.Combine(papka, "mebelix_arra.txt");
            Yukla();
        }

        /// <summary>KDT ekranidagi "Total sawing length" (m) qiymati (UI taymeri chaqiradi).</summary>
        public void KdtHisoblagich(double m, bool podrezkaYoniq)
        {
            lock (qulf)
            {
                if (oxirgiKdt < 0)
                {
                    oxirgiKdt = m;
                    double ds = m - saqlanganKdt;
                    if (saqlanganKdt >= 0 && ds > 0.5 && ds < 100000)
                    {
                        // plagin ishlamagan paytda kesilgan (KDT o'z hisoblagichi o'sgan): asosiy arraga qo'shiladi
                        AsosiyM += ds; dAsosiy += ds;
                        Jurnal.Yoz("Arra: plagin ishlamagan paytda KDT " + ds.ToString("0.0", CultureInfo.InvariantCulture) + " m kesgan — hisobga qo'shildi");
                        if (p.Hisob != null) p.Hisob.Yoz("plaginsiz_kesim", new Dictionary<string, object> { { "metr", Math.Round(ds, 2) }, { "kdt_hisoblagich", m } });
                    }
                    return;
                }
                double d = m - oxirgiKdt;
                oxirgiKdt = m;
                if (d <= 0 || d > 100) { if (d < 0) Jurnal.Yoz("Arra: KDT hisoblagichi nolga tushirildi (" + m + ")"); return; }
                AsosiyM += d; dAsosiy += d;
                bool pz = p.Soz.PodrezkaManba == "doim" || (p.Soz.PodrezkaManba == "avto" && podrezkaYoniq);
                if (pz) { PodrezkaM += d; dPodrezka += d; }
            }
        }

        // OYY: holat o'zgarishlari — andon "state" hodisasi maydonlari bilan ish jurnaliga (MES uni andon oqimiga beradi)
        readonly string andonSessiya = "kdt" + DateTime.Now.ToString("yyMMddHHmm");
        int andonSeq; string andonHolat; DateTime andonBosh = DateTime.Now;

        static long Unix(DateTime t) { return (long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }

        void AndonYubor(string yangi)
        {
            if (p.Mes == null || !p.Soz.MesYoqilgan || yangi == andonHolat) return;
            var hozir = DateTime.Now;
            var ev = new Dictionary<string, object> { { "type", "state" }, { "session", andonSessiya }, { "seq", ++andonSeq }, { "ts", Unix(hozir) }, { "state", yangi } };
            if (andonHolat != null) { ev["prev_state"] = andonHolat; ev["prev_duration_s"] = (int)Math.Max(0, (hozir - andonBosh).TotalSeconds); }
            andonHolat = yangi; andonBosh = hozir;
            if (p.Hisob != null) p.Hisob.Yoz("holat", new Dictionary<string, object> { { "andon", ev } });
        }

        public void Holat(PanelSaw.Base.MachineStatus s)
        {
            AndonYubor(s == PanelSaw.Base.MachineStatus.Processing ? "PROCESSING" : s == PanelSaw.Base.MachineStatus.Alarm ? "FAULT" : "IDLE");
            lock (qulf)
            {
                var hozir = DateTime.Now;
                if (ishBoshi.HasValue) { double sek = (hozir - ishBoshi.Value).TotalSeconds; JamiIshSoniya += sek; dIsh += sek; ishBoshi = null; }
                if (s == PanelSaw.Base.MachineStatus.Processing) ishBoshi = hozir;
                holat = s == PanelSaw.Base.MachineStatus.Processing ? "processing" : s == PanelSaw.Base.MachineStatus.Alarm ? "alarm" : "ready";
            }
        }

        // MES dagi (har stanok uchun alohida) chegaralar va admin tasdig'i holati — har daqiqada GET .../kdt-stats/state
        public double ServerLimitA, ServerLimitP;     // 0 = MES dan kelmagan -> plagin sozlamasi
        public bool TasdiqKutilmoqda;
        public double LimitA { get { return ServerLimitA > 0 ? ServerLimitA : p.Soz.LimitAsosiy; } }
        public double LimitP { get { return ServerLimitP > 0 ? ServerLimitP : p.Soz.LimitPodrezka; } }
        public bool OshdiAsosiy { get { return LimitA > 0 && AsosiyM >= LimitA; } }
        public bool OshdiPodrezka { get { return LimitP > 0 && PodrezkaM >= LimitP; } }

        public void ServerHolati()
        {
            if (p.Mes == null || !p.Soz.MesYoqilgan || !p.Mes.Faol) return;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    int k; var j = p.Mes.Sorov("GET", "/api/v1/bridge-agents/kdt-stats/state", null, out k);
                    if (k != 200) return;
                    var o = p.Mes.Json(j) as Dictionary<string, object>; if (o == null) return;
                    Func<string, Dictionary<string, object>> b = n => o.ContainsKey(n) ? o[n] as Dictionary<string, object> : null;
                    var a = b("asosiy"); var pz = b("podrezka");
                    Func<Dictionary<string, object>, string, double> son = (d, n) => d != null && d.ContainsKey(n) && d[n] != null ? Convert.ToDouble(d[n]) : 0;
                    Func<Dictionary<string, object>, bool> kut = d => d != null && d.ContainsKey("tasdiq_kutilmoqda") && d["tasdiq_kutilmoqda"] is bool && (bool)d["tasdiq_kutilmoqda"];
                    ServerLimitA = son(a, "limit_m"); ServerLimitP = son(pz, "limit_m");
                    TasdiqKutilmoqda = kut(a) || kut(pz) || (o.ContainsKey("tasdiqlanmagan") && o["tasdiqlanmagan"] != null && Convert.ToInt32(o["tasdiqlanmagan"]) > 0);
                }
                catch (Exception x) { Jurnal.Yoz("Arra holati (MES): " + x.Message); }
            });
        }

        public void Almashtirildi(bool asosiy)
        {
            lock (qulf)
            {
                Jurnal.Yoz("Arra almashtirildi: " + (asosiy ? "asosiy" : "podrezka") + ", kesgan: " + (asosiy ? AsosiyM : PodrezkaM).ToString("0.0", CultureInfo.InvariantCulture) + " m");
                if (asosiy) { AsosiyM = 0; AsosiyAlmashgan = DateTime.Now; } else { PodrezkaM = 0; PodrezkaAlmashgan = DateTime.Now; }
                Saqla();
            }
            if (p.Mes != null && p.Soz.MesYoqilgan)
                p.Mes.Fonda("POST", "/api/v1/bridge-agents/saw-reset", new Dictionary<string, object> { { "blade", asosiy ? "asosiy" : "podrezka" } });
        }

        /// <summary>Har daqiqada: diskka saqlash va MES ga farqlarni yuborish (navbat bilan).</summary>
        public void Davriy()
        {
            Dictionary<string, object> paket = null;
            lock (qulf)
            {
                if (ishBoshi.HasValue) { double sek = (DateTime.Now - ishBoshi.Value).TotalSeconds; JamiIshSoniya += sek; dIsh += sek; ishBoshi = DateTime.Now; }
                // daqiqalik farq — ish jurnaliga (MES yoqiq/o'chiqligidan qat'i nazar; MES ga arrachi kirgach ketadi)
                if (dAsosiy > 0 || dPodrezka > 0 || dIsh > 0)
                    paket = new Dictionary<string, object>
                    {
                        { "asosiy_m", Math.Round(dAsosiy, 3) }, { "podrezka_m", Math.Round(dPodrezka, 3) }, { "ish_soniya", (int)Math.Round(dIsh) },
                        { "holat", holat }, { "kdt_hisoblagich", oxirgiKdt },
                    };
                dAsosiy = dPodrezka = dIsh = 0;
                Saqla();
            }
            if (paket != null && p.Hisob != null) p.Hisob.Yoz("stat", paket);
            ServerHolati();
        }

        void Yukla()
        {
            try
            {
                if (!File.Exists(fayl)) return;
                var ic = CultureInfo.InvariantCulture;
                foreach (var q in File.ReadAllLines(fayl))
                {
                    int i = q.IndexOf('='); if (i < 0) continue;
                    string k = q.Substring(0, i), v = q.Substring(i + 1); double d; DateTime t;
                    if (k == "AsosiyM" && double.TryParse(v, NumberStyles.Any, ic, out d)) AsosiyM = d;
                    if (k == "PodrezkaM" && double.TryParse(v, NumberStyles.Any, ic, out d)) PodrezkaM = d;
                    if (k == "JamiIshSoniya" && double.TryParse(v, NumberStyles.Any, ic, out d)) JamiIshSoniya = d;
                    if (k == "AsosiyAlmashgan" && DateTime.TryParse(v, ic, DateTimeStyles.None, out t)) AsosiyAlmashgan = t;
                    if (k == "PodrezkaAlmashgan" && DateTime.TryParse(v, ic, DateTimeStyles.None, out t)) PodrezkaAlmashgan = t;
                    if (k == "KdtOxirgi" && double.TryParse(v, NumberStyles.Any, ic, out d)) saqlanganKdt = d;
                }
            }
            catch (Exception x) { Jurnal.Yoz("Arra hisoblagichi o'qilmadi: " + x.Message); }
        }

        void Saqla()
        {
            try
            {
                var ic = CultureInfo.InvariantCulture;
                File.WriteAllText(fayl,
                    "AsosiyM=" + AsosiyM.ToString("0.###", ic) + "\r\nPodrezkaM=" + PodrezkaM.ToString("0.###", ic) +
                    "\r\nJamiIshSoniya=" + JamiIshSoniya.ToString("0", ic) +
                    "\r\nAsosiyAlmashgan=" + AsosiyAlmashgan.ToString("s", ic) + "\r\nPodrezkaAlmashgan=" + PodrezkaAlmashgan.ToString("s", ic) +
                    "\r\nKdtOxirgi=" + (oxirgiKdt >= 0 ? oxirgiKdt : saqlanganKdt).ToString("0.###", ic) + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }
    }

    /// <summary>Arra almashtirish ogohlantirishi — KDT oynasi ustida, katta. ✕ bilan yopiladi (stanokni to'xtatmaydi).</summary>
    class ArraOgohOyna : Form
    {
        public ArraOgohOyna(Arra a, Sozlama s)
        {
            Text = "MebeliX — arrani almashtirish vaqti"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(820, 420); TopMost = true; ShowInTaskbar = false;
            BackColor = Color.FromArgb(255, 243, 205);
            var ic = CultureInfo.InvariantCulture;
            Controls.Add(new Label { Text = "⚠  ARRANI ALMASHTIRING", Font = new Font("Segoe UI", 34, FontStyle.Bold), ForeColor = Color.FromArgb(180, 40, 30), AutoSize = true, Location = new Point(30, 25) });
            Func<string, double, double, bool, string> qator = (nom, m, lim, oshdi) =>
                nom + ":  " + m.ToString("0", ic) + " m" + (lim > 0 ? "  /  chegara " + lim.ToString("0", ic) + " m  (" + (m / lim * 100).ToString("0", ic) + "%)" : "") + (oshdi ? "   — ALMASHTIRING" : "");
            var t = new Label
            {
                AutoSize = false, Location = new Point(34, 115), Size = new Size(760, 170), Font = new Font("Segoe UI", 20),
                Text = qator("Asosiy (katta) arra", a.AsosiyM, a.LimitA, a.OshdiAsosiy) + "\n" +
                       qator("Podrezka (kichik) arra", a.PodrezkaM, a.LimitP, a.OshdiPodrezka) + "\n\n" +
                       "O'tmas arra detal chetini ko'chiradi. Almashtirgach: MebeliX → sozlamalar → «… almashtirildi».",
            };
            Controls.Add(t);
            var yop = new Button { Text = "✕  Yopish", Font = new Font("Segoe UI", 18, FontStyle.Bold), Size = new Size(240, 64), Location = new Point(290, 320) };
            yop.Click += (o, e) => Close();
            Controls.Add(yop);
            Controls.Add(new Label { Text = "Yana " + s.OgohOraliq + " " + s.OgohBirlik + "dan keyin chiqadi", AutoSize = true, ForeColor = Color.DimGray, Location = new Point(300, 392) });
        }
    }
}
