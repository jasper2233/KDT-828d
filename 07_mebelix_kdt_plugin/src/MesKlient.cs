// MebeliX qo'shimcha — MES bilan aloqa (faqat MebeliX serveriga; KDT ga hech narsa yozilmaydi).
//  * GET  /api/v1/bridge-agents/kdt-parts?file=<KDT ish fayli>  -> detallar (print_code, texture, next_qr)
//  * POST /api/v1/bridge-agents/scan {qr_text, client_event_id, print_label}  -> skan + MES cheki
// Hammasi alohida fon oqimida, navbat bilan: KDT hech qachon kutmaydi. Tarmoq yo'q bo'lsa navbat diskda saqlanadi.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Mebelix.KdtQoshimcha
{
    public class MesDetal
    {
        public int PrintCode;
        public string Code, Name, Material, NextQr, Loyiha = "";
        public double Length, Width;
        public int Soni;
        public bool Texture;
        public List<MesNusxa> Nusxalar = new List<MesNusxa>();
    }

    public class MesNusxa { public string Qr; public int No; public bool Chiqqan; }

    public class MesKlient
    {
        readonly Sozlama soz;
        readonly string navbatFayl;
        readonly object qulf = new object();
        readonly Queue<string[]> navbat = new Queue<string[]>();   // {ishFayli, label, eventId, buyurtma}
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public string OxirgiXato = "";
        public DateTime OxirgiOk = DateTime.MinValue;

        /// <summary>Arrachi SHU KDT seansida MES ga kirgan (egasining qoidasi): faqat shunda MES ga biror narsa yuboriladi.
        /// KDT yopilguncha o'chmaydi (faqat arrachi smenani o'zi yopsa); KDT qayta ochilganda arrachi yana kiradi.
        /// Kirilmagan paytdagi hamma narsa (statistika, holat, ish jurnali) stanokda navbatda turadi va kirgach ketadi.</summary>
        public volatile bool Faol;
        /// <summary>MES skanni «aktiv smena yo'q» (E005) deb qaytardi — arrachi qayta kirishi kerak (ish navbatda saqlanadi).</summary>
        public volatile bool SmenaYopilgan;
        /// <summary>Fon oqimida har aylanishda (Faol bo'lsa) — ish jurnalini yuborish.</summary>
        public Action DavriyIsh;
        /// <summary>MES nusxalari keshi (Chek.cs): har `kdt-parts` javobi yoziladi; skan stanokda ishlatilgan QR'ni chetlaydi.</summary>
        public NusxaKesh Nusxa;

        public MesKlient(Sozlama s, string malumotPapka)
        {
            soz = s;
            Directory.CreateDirectory(malumotPapka);
            navbatFayl = Path.Combine(malumotPapka, "mes_navbat.txt");
            fonFayl = Path.Combine(malumotPapka, "mes_fon.txt");
            try { if (File.Exists(fonFayl)) foreach (var q in File.ReadAllLines(fonFayl)) { var j = q.Split('\t'); if (j.Length == 3) fon.Enqueue(j); } } catch { }
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
            NavbatniYukla();
            var t = new Thread(Aylana) { IsBackground = true, Name = "MebeliX-MES" };
            t.Start();
        }

        public int NavbatSoni { get { lock (qulf) return navbat.Count; } }

        // --- umumiy fon navbati (statistika, arra almashtirish): {usul, yo'l, json}; diskda saqlanadi
        readonly Queue<string[]> fon = new Queue<string[]>();
        string fonFayl;

        /// <summary>So'rovni fonda yuboradi; aloqa bo'lmasa navbatda qoladi (4xx — tashlanadi, jurnalda).</summary>
        public void Fonda(string usul, string yol, object tana)
        {
            lock (qulf) { fon.Enqueue(new[] { usul, yol, js.Serialize(tana) }); FonniSaqla(); }
            signal.Set();
        }

        void FonniSaqla()
        {
            try { var b = new StringBuilder(); foreach (var j in fon) b.AppendLine(string.Join("\t", j)); File.WriteAllText(fonFayl, b.ToString(), new UTF8Encoding(false)); } catch { }
        }

        bool FonQadam()
        {
            string[] j;
            lock (qulf) { if (fon.Count == 0) return false; j = fon.Peek(); }
            int kod; string javob = So(j[0], j[1], j[2], out kod);
            if (kod == 0 || kod >= 500 || kod == 401 || kod == 409) return false;      // keyin qayta
            if (kod >= 400) Jurnal.Yoz("MES " + j[1] + " rad etdi (" + kod + "): " + javob);
            lock (qulf) { fon.Dequeue(); FonniSaqla(); }
            return true;
        }

        /// <summary>KDT tayyor detalni kesdi: (ish fayli, MES label_num, buyurtma raqami) navbatga qo'yiladi.</summary>
        public void DetalKesildi(string ishFayli, int label, string buyurtma)
        {
            if (!soz.MesYoqilgan || string.IsNullOrEmpty(ishFayli) || label <= 0) return;     // MES ga tegishli bo'lmagan detal — chek yo'q
            lock (qulf) { navbat.Enqueue(new[] { ishFayli, label.ToString(), Guid.NewGuid().ToString("N"), buyurtma ?? "" }); NavbatniSaqla(); }
            signal.Set();
        }

        void Aylana()
        {
            int kutish = 5000;
            while (true)
            {
                signal.WaitOne(kutish);
                try
                {
                    if (!soz.MesYoqilgan || !Faol) continue;                 // arrachi MES ga kirmagan — hammasi navbatda kutadi
                    while (true)
                    {
                        string[] j;
                        lock (qulf) { if (navbat.Count == 0) break; j = navbat.Peek(); }
                        int natija = Yubor(j[0], int.Parse(j[1]), j[2], j.Length > 3 ? j[3] : "");
                        if (natija == 0) { lock (qulf) { navbat.Dequeue(); NavbatniSaqla(); } kutish = 5000; continue; }   // yuborildi
                        if (natija == 2) { lock (qulf) { navbat.Dequeue(); NavbatniSaqla(); } continue; }                  // rad etildi — tashlanadi (jurnalda)
                        kutish = Math.Min(60000, kutish * 2); break;                                                           // keyin qayta
                    }
                    while (FonQadam()) { }
                    var d = DavriyIsh; if (d != null) d();
                }
                catch (Exception x) { OxirgiXato = x.Message; Jurnal.Yoz("MES aylana: " + x); }
            }
        }

        /// <returns>0 = yuborildi, 1 = keyin qayta urinish, 2 = rad etildi</returns>
        int Yubor(string ishFayli, int printCode, string eventId, string buyurtma)
        {
            var detallar = Detallar(ishFayli, buyurtma);
            if (detallar == null) return 1;
            MesDetal d = null;
            foreach (var x in detallar) if (x.PrintCode == printCode) { d = x; break; }
            if (d == null) { Jurnal.Yoz("MES: " + Path.GetFileName(ishFayli) + " — print_code " + printCode + " buyurtmada topilmadi"); return 2; }
            // MES o'chiq paytda stanokda chekka berilgan nusxa (MES hali bilmaydi) qayta berilmaydi — bitta QR ikki detalda bo'lmasin
            var k = Nusxa;
            string qr = null;
            foreach (var n in d.Nusxalar) if (!n.Chiqqan && (k == null || !k.Ishlatilgan(n.Qr))) { qr = n.Qr; break; }
            if (qr == null && !string.IsNullOrEmpty(d.NextQr) && (k == null || !k.Ishlatilgan(d.NextQr))) qr = d.NextQr;
            if (qr == null) { Jurnal.Yoz("MES: print_code " + printCode + " — barcha nusxalar cheki allaqachon chiqqan"); return 2; }
            var tana = js.Serialize(new Dictionary<string, object> { { "qr_text", qr }, { "client_event_id", eventId }, { "print_label", soz.MesChek } });
            int kod; string javob = So("POST", "/api/v1/bridge-agents/scan", tana, out kod);
            if (kod == 200)
            {
                OxirgiOk = DateTime.Now; OxirgiXato = ""; SmenaYopilgan = false;
                if (k != null) k.Belgila(qr);
                Jurnal.Yoz("MES: skan OK " + qr + (soz.MesChek ? " + chek" : ""));
                return 0;
            }
            OxirgiXato = "HTTP " + kod + " " + javob;
            Jurnal.Yoz("MES: skan " + qr + " -> " + OxirgiXato);
            // E005 «Aktiv smena yo'q» — MES smenani o'zi yopgan (masalan harakatsizlikdan). Bu ish arrachi kirgan paytda
            // qilingan (pullik) — skan TASHLANMAYDI, arrachi qayta kirguncha navbatda turadi.
            if (kod == 422 && javob != null && javob.Contains("\"E005\"")) { SmenaYopilgan = true; return 1; }
            return kod == 409 || kod == 401 || kod == 0 || kod >= 500 ? 1 : 2;
        }

        /// <summary>Ish fayli bo'yicha MES detallari (har safar yangidan — next_qr o'zgarib turadi). null = aloqa yo'q.</summary>
        public List<MesDetal> Detallar(string ishFayli, string buyurtma)
        {
            int kod; string j = So("GET", "/api/v1/bridge-agents/kdt-parts?file=" + Uri.EscapeDataString(Path.GetFileName(ishFayli)) +
                (string.IsNullOrEmpty(buyurtma) ? "" : "&order=" + Uri.EscapeDataString(buyurtma)), null, out kod);
            if (kod != 200) { if (kod != 0) OxirgiXato = "kdt-parts HTTP " + kod + " " + j; return kod == 404 ? new List<MesDetal>() : null; }
            var r = new List<MesDetal>();
            try
            {
                var o = (Dictionary<string, object>)js.DeserializeObject(j);
                string loyiha = o.ContainsKey("project_name") && o["project_name"] != null ? Convert.ToString(o["project_name"]) : "";
                foreach (Dictionary<string, object> p in (object[])o["parts"])
                {
                    r.Add(new MesDetal
                    {
                        PrintCode = Convert.ToInt32(p["print_code"]),
                        Code = Convert.ToString(p["code"]), Name = Convert.ToString(p["name"]),
                        Material = p["material"] == null ? "" : Convert.ToString(p["material"]),
                        NextQr = p["next_qr"] == null ? null : Convert.ToString(p["next_qr"]),
                        Length = p["length"] == null ? 0 : Convert.ToDouble(p["length"]),
                        Width = p["width"] == null ? 0 : Convert.ToDouble(p["width"]),
                        Texture = p["texture"] is bool && (bool)p["texture"],
                        Soni = p.ContainsKey("count") && p["count"] != null ? Convert.ToInt32(p["count"]) : 0,
                        Loyiha = loyiha,
                    });
                    var ins = p.ContainsKey("instances") ? p["instances"] as object[] : null;
                    if (ins != null)
                        foreach (Dictionary<string, object> n in ins)
                            r[r.Count - 1].Nusxalar.Add(new MesNusxa { Qr = Convert.ToString(n["qr_text"]), No = Convert.ToInt32(n["instance_no"]), Chiqqan = n["printed"] is bool && (bool)n["printed"] });
                }
            }
            catch (Exception x) { Jurnal.Yoz("kdt-parts javobi o'qilmadi: " + x.Message); return null; }
            var k = Nusxa; if (k != null && r.Count > 0) k.Yoz(ishFayli, buyurtma, r);
            return r;
        }

        DateTime pngYoqLog = DateTime.MinValue;

        /// <summary>MES ning o'zi chizgan cheklar (sanasiz PNG) — shu ish faylining chek chiqmagan nusxalari uchun oldindan.
        /// MES o'chiq paytda MES detali kesilsa aynan shu chek chiqadi (Chek.cs). Natija: saqlangan PNG soni, -1 = xato/yo'q.</summary>
        public int ChekPnglar(string ishFayli, string buyurtma)
        {
            var k = Nusxa;
            if (k == null || string.IsNullOrEmpty(ishFayli)) return -1;
            byte[] b;
            int kod = Baytlar("/api/v1/bridge-agents/kdt-cheklar-oldindan?file=" + Uri.EscapeDataString(Path.GetFileName(ishFayli)) +
                (string.IsNullOrEmpty(buyurtma) ? "" : "&order=" + Uri.EscapeDataString(buyurtma)), out b);
            if (kod != 200 || b == null)
            {
                if ((DateTime.Now - pngYoqLog).TotalMinutes >= 60) { pngYoqLog = DateTime.Now; Jurnal.Yoz("MES cheklari oldindan olinmadi (HTTP " + kod + ") — MES siz chek maket bo'yicha chiziladi"); }
                return -1;
            }
            try
            {
                var katta = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var o = (Dictionary<string, object>)katta.DeserializeObject(Encoding.UTF8.GetString(b));
                var sana = o.ContainsKey("sana") ? o["sana"] as Dictionary<string, object> : null;
                if (sana != null) k.SanaYoz(Convert.ToDouble(sana["x"]), Convert.ToDouble(sana["y"]), Convert.ToDouble(sana["mm"]));
                int n = 0;
                foreach (Dictionary<string, object> c in (object[])o["cheklar"])
                {
                    k.PngYoz(Convert.ToString(c["qr"]), Convert.FromBase64String(Convert.ToString(c["png"])));
                    n++;
                }
                // omborga kutilayotgan qoldiqlar (egasi 18.12) — list tugaganda ularning MES QR'i bilan chek chiqadi
                if (o.ContainsKey("qoldiqlar") && o["qoldiqlar"] is object[])
                {
                    var q = new List<Dictionary<string, object>>();
                    foreach (var x in (object[])o["qoldiqlar"]) { var d = x as Dictionary<string, object>; if (d != null) q.Add(d); }
                    k.QoldiqYoz(ishFayli, o.ContainsKey("order_number") ? Convert.ToString(o["order_number"]) : buyurtma, q);
                }
                return n;
            }
            catch (Exception x) { Jurnal.Yoz("kdt-cheklar-oldindan javobi o'qilmadi: " + x.Message); return -1; }
        }

        /// <summary>MES ga so'rov (Smena va boshqalar uchun). kod: HTTP holati, 0 = aloqa yo'q.</summary>
        public string Sorov(string usul, string yol, object tana, out int kod)
        {
            return So(usul, yol, tana == null ? null : js.Serialize(tana), out kod);
        }

        /// <summary>Tayyor JSON matni bilan so'rov (ish jurnali uchun).</summary>
        public string SorovXom(string usul, string yol, string tanaJson, out int kod) { return So(usul, yol, tanaJson, out kod); }

        public object Json(string matn) { try { return js.DeserializeObject(matn); } catch { return null; } }

        /// <summary>Fon oqimini darhol uyg'otadi (masalan «Yangilash» tugmasi).</summary>
        public void Uygot() { signal.Set(); }

        /// <summary>Faylni bayt sifatida yuklab olish (ish fayllari). kod: HTTP holati, 0 = aloqa yo'q.</summary>
        public int Baytlar(string yol, out byte[] baytlar)
        {
            baytlar = null;
            try
            {
                var q = (HttpWebRequest)WebRequest.Create(soz.MesUrl.TrimEnd('/') + yol);
                q.Method = "GET"; q.Timeout = 30000; q.ReadWriteTimeout = 60000;
                q.Headers["Authorization"] = "Bearer " + Token();
                using (var r = (HttpWebResponse)q.GetResponse())
                using (var s = r.GetResponseStream())
                using (var m = new MemoryStream()) { s.CopyTo(m); baytlar = m.ToArray(); return (int)r.StatusCode; }
            }
            catch (WebException x) { var r = x.Response as HttpWebResponse; if (r == null) { OxirgiXato = x.Message; return 0; } return (int)r.StatusCode; }
            catch (Exception x) { OxirgiXato = x.Message; return 0; }
        }

        string So(string usul, string yol, string tana, out int kod)
        {
            kod = 0;
            try
            {
                var q = (HttpWebRequest)WebRequest.Create(soz.MesUrl.TrimEnd('/') + yol);
                q.Method = usul; q.Timeout = 10000; q.ReadWriteTimeout = 10000;
                q.Headers["Authorization"] = "Bearer " + Token();
                if (tana != null)
                {
                    var b = Encoding.UTF8.GetBytes(tana);
                    q.ContentType = "application/json"; q.ContentLength = b.Length;
                    using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length);
                }
                using (var r = (HttpWebResponse)q.GetResponse())
                using (var o = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { kod = (int)r.StatusCode; return o.ReadToEnd(); }
            }
            catch (WebException x)
            {
                var r = x.Response as HttpWebResponse;
                if (r == null) { OxirgiXato = x.Message; return x.Message; }
                kod = (int)r.StatusCode;
                try { using (var o = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return o.ReadToEnd(); } catch { return ""; }
            }
            catch (Exception x) { OxirgiXato = x.Message; return x.Message; }
        }

        /// <summary>Token: sozlamadan yoki shu kompyuterdagi MebeliX bridge-agent'ning .env faylidan (BRIDGE_TOKEN).</summary>
        string Token()
        {
            if (!string.IsNullOrEmpty(soz.MesToken)) return soz.MesToken;
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MebelixAgent", ".env");
                if (File.Exists(f))
                    foreach (var q in File.ReadAllLines(f))
                        if (q.StartsWith("BRIDGE_TOKEN=")) return q.Substring(13).Trim().Trim('"');
            }
            catch { }
            return "";
        }

        void NavbatniSaqla()
        {
            try
            {
                var b = new StringBuilder();
                foreach (var j in navbat) b.AppendLine(string.Join("\t", j));
                File.WriteAllText(navbatFayl, b.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        void NavbatniYukla()
        {
            try
            {
                if (!File.Exists(navbatFayl)) return;
                foreach (var q in File.ReadAllLines(navbatFayl))
                {
                    var j = q.Split('\t');
                    if (j.Length >= 3) navbat.Enqueue(j);
                }
            }
            catch { }
        }
    }
}
