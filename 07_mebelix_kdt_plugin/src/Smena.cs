// MebeliX qo'shimcha — arrachi smenasi KDT ichida (MebeliX MES bilan).
//  * Arrachi KDT ochilganda o'z login/paroli yoki beyjigi (QR) bilan kiradi -> MES da shu arra uchun smena ochiladi.
//  * Keyin u yordamchi(lar)ni ro'yxatdan TANLAYDI — yordamchi login/parol kiritmaydi.
//  * Har kesilgan detal (skan) arrachiga yoziladi; yordamchining KPI va ish haqi MES moliya/hisobotlarida alohida.
// MES API (agent tokeni bilan, stanok = agent.machine_id):
//   GET  /api/v1/bridge-agents/crew            -> {machine_name, post_code, members:[{session_id, employee_id, full_name, position, role, started_at}], tig_blocked}
//   GET  /api/v1/bridge-agents/helpers         -> [{employee_id, full_name, position}]
//   POST /api/v1/bridge-agents/session         {username, password} | {badge_id}   -> crew
//   POST /api/v1/bridge-agents/session/helper  {employee_id}                       -> crew
//   POST /api/v1/bridge-agents/session/end     {employee_id?}                      -> crew
// Oyna KDT ni to'xtatmaydi va stanokni boshqarmaydi — faqat ogohlantiradi.
// Egasining qoidasi (2026-12-17): MES ni arrachi o'zi yoqadi (kiradi) va u KDT yopilguncha ishlaydi. Kirmasdan ham
// stanokda ishlash mumkin — lekin u ish uchun haq to'lanmaydi va keyin MES ga kirgan arrachining hisobiga yoziladi
// (Hisob.cs). Barcha oynalar modal emas, MES so'rovlari fon oqimida — KDT hech qachon qotmaydi va to'silmaydi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    public class Xodim { public int EmployeeId; public string Ism = "", Lavozim = "", Rol = ""; public int Daraja; }

    public class Smena
    {
        readonly Plagin p;
        public List<Xodim> Ekipaj = new List<Xodim>();
        public string Stanok = "", Xato = "";
        public string YopilmaydiSabab = "";
        public string Ogohlantirish = "";        // oldingi smena to'g'ri yopilmagan (kirishda ko'rsatiladi)
        public string Xabar = "";                // masalan: smena admin yopishini kutmoqda      // masalan: arra almashtirilgani admin tasdig'ini kutmoqda
        public bool TigBloklangan;
        public DateTime Yangilangan = DateTime.MinValue;

        public Smena(Plagin plagin) { p = plagin; }

        public Xodim Arrachi { get { return Ekipaj.FirstOrDefault(x => x.Rol == "asosiy"); } }
        public IEnumerable<Xodim> Yordamchilar { get { return Ekipaj.Where(x => x.Rol == "yordamchi").OrderBy(x => x.Daraja == 0 ? 9 : x.Daraja); } }

        bool Ekipajni(string javob, int kod)
        {
            if (kod != 200) { Xato = XatoMatni(javob, kod); return false; }
            var o = p.Mes.Json(javob) as Dictionary<string, object>;
            if (o == null) { Xato = "MES javobi o'qilmadi"; return false; }
            var r = new List<Xodim>();
            var a = o.ContainsKey("members") ? o["members"] as object[] : null;
            if (a != null)
                foreach (Dictionary<string, object> m in a)
                    r.Add(new Xodim
                    {
                        EmployeeId = Convert.ToInt32(m["employee_id"]),
                        Ism = Convert.ToString(m.ContainsKey("full_name") ? m["full_name"] : ""),
                        Lavozim = Convert.ToString(m.ContainsKey("position") ? m["position"] ?? "" : ""),
                        Rol = Convert.ToString(m.ContainsKey("role") ? m["role"] : "asosiy"),
                        Daraja = m.ContainsKey("helper_rank") && m["helper_rank"] != null ? Convert.ToInt32(m["helper_rank"]) : 0,
                    });
            Ekipaj = r;
            Stanok = Convert.ToString(o.ContainsKey("machine_name") ? o["machine_name"] : "");
            TigBloklangan = o.ContainsKey("tig_blocked") && o["tig_blocked"] is bool && (bool)o["tig_blocked"];
            Ogohlantirish = o.ContainsKey("ogohlantirish") && o["ogohlantirish"] != null ? Convert.ToString(o["ogohlantirish"]) : "";
            Xabar = o.ContainsKey("kutish_xabari") && o["kutish_xabari"] != null ? Convert.ToString(o["kutish_xabari"])
                  : o.ContainsKey("message") && o["message"] != null ? Convert.ToString(o["message"])
                  : o.ContainsKey("holat") && Convert.ToString(o["holat"]) == "admin_yopishi_kutilmoqda" ? "Smena MES admin yopishini kutmoqda (arra almashtirilgani tasdiqlanmagan)" : "";
            YopilmaydiSabab = o.ContainsKey("smena_yopilmaydi_sabab") && o["smena_yopilmaydi_sabab"] != null ? Convert.ToString(o["smena_yopilmaydi_sabab"]) : "";
            Xato = ""; Yangilangan = DateTime.Now;
            return true;
        }

        string XatoMatni(string javob, int kod)
        {
            if (kod == 0) return "MES bilan aloqa yo'q";
            var o = p.Mes.Json(javob) as Dictionary<string, object>;
            if (o != null && o.ContainsKey("detail"))
            {
                var d = o["detail"];
                var dd = d as Dictionary<string, object>;
                if (dd != null && dd.ContainsKey("message")) return Convert.ToString(dd["message"]);
                if (d is string) return (string)d;
            }
            return "MES xatosi (HTTP " + kod + ")";
        }

        public bool Yangila() { int k; var j = p.Mes.Sorov("GET", "/api/v1/bridge-agents/crew", null, out k); return Ekipajni(j, k); }

        public List<Xodim> YordamchiRoyxati()
        {
            int k; var j = p.Mes.Sorov("GET", "/api/v1/bridge-agents/helpers", null, out k);
            var r = new List<Xodim>();
            if (k != 200) { Xato = XatoMatni(j, k); return r; }
            var a = p.Mes.Json(j) as object[];
            if (a != null)
                foreach (Dictionary<string, object> m in a)
                    r.Add(new Xodim { EmployeeId = Convert.ToInt32(m["employee_id"]), Ism = Convert.ToString(m["full_name"]), Lavozim = Convert.ToString(m.ContainsKey("position") ? m["position"] ?? "" : "") });
            return r;
        }

        public bool Kirish(string login, string parol, string beyjik)
        {
            object tana = string.IsNullOrEmpty(beyjik)
                ? (object)new Dictionary<string, object> { { "username", login }, { "password", parol } }
                : new Dictionary<string, object> { { "badge_id", beyjik } };
            int k; var j = p.Mes.Sorov("POST", "/api/v1/bridge-agents/session", tana, out k);
            bool ok = Ekipajni(j, k);
            Jurnal.Yoz(ok ? "Smena ochildi: arrachi " + (Arrachi != null ? Arrachi.Ism : "?") : "Kirish rad etildi: " + Xato);
            if (ok) MesYoqildi("parol/beyjik");
            return ok;
        }

        /// <summary>Arrachi kirdi: MES shu KDT seansi oxirigacha yoqiq. Navbatdagi hamma narsa (MES siz ish ham) endi ketadi.</summary>
        void MesYoqildi(string usul)
        {
            var a = Arrachi;
            p.Mes.Faol = a != null; p.Mes.SmenaYopilgan = false;
            if (a != null && p.Hisob != null)
                p.Hisob.Yoz("mes_kirish", new Dictionary<string, object> { { "ism", a.Ism }, { "usul", usul } });
            if (a != null) Jurnal.Yoz("MES yoqildi (arrachi " + a.Ism + ") — KDT yopilguncha ishlaydi");
            if (a != null && p.Ishlar != null) { p.Ishlar.Majbur(); p.Mes.Uygot(); }      // bugungi ishlar va fayllari darhol yuklansin
        }

        void MesOchdi(string sabab)
        {
            if (!p.Mes.Faol) return;
            if (p.Hisob != null) p.Hisob.Yoz("mes_chiqish", new Dictionary<string, object> { { "sabab", sabab } });
            p.Mes.Faol = false;
            Jurnal.Yoz("MES o'chdi: " + sabab + " — endi qilingan ish MES siz hisoblanadi");
        }

        /// <summary>daraja: 1 — 1-yordamchi (darajasi doim baland), 2 — 2-yordamchi. Ulushlarni moliya daraja bo'yicha belgilaydi.</summary>
        /// <summary>Smenani boshqa arrachiga topshirish (favqulodda — muddatidan oldin). Qabul qiluvchi o'zi tasdiqlaydi.</summary>
        public bool Topshir(string login, string parol, string beyjik, string sabab, bool favqulodda)
        {
            var tana = string.IsNullOrEmpty(beyjik)
                ? new Dictionary<string, object> { { "username", login }, { "password", parol } }
                : new Dictionary<string, object> { { "badge_id", beyjik } };
            tana["sabab"] = sabab ?? ""; tana["favqulodda"] = favqulodda;
            int k; var j = p.Mes.Sorov("POST", "/api/v1/bridge-agents/session/handover", tana, out k);
            bool ok = Ekipajni(j, k);
            Jurnal.Yoz(ok ? "Smena topshirildi: yangi arrachi " + (Arrachi != null ? Arrachi.Ism : "?") + (favqulodda ? " (favqulodda)" : "") : "Topshirish rad etildi: " + Xato);
            if (ok) MesYoqildi("topshirish");
            return ok;
        }

        public bool YordamchiQosh(int id, int daraja)
        {
            int k; var j = p.Mes.Sorov("POST", "/api/v1/bridge-agents/session/helper", new Dictionary<string, object> { { "employee_id", id }, { "rank", daraja } }, out k);
            bool ok = Ekipajni(j, k);
            Jurnal.Yoz(ok ? "Yordamchi qo'shildi: " + id : "Yordamchi qo'shilmadi: " + Xato);
            return ok;
        }

        public bool Tugat(int? id)
        {
            var tana = new Dictionary<string, object>(); if (id.HasValue) tana["employee_id"] = id.Value;
            int k; var j = p.Mes.Sorov("POST", "/api/v1/bridge-agents/session/end", tana, out k);
            bool ok = Ekipajni(j, k);
            Jurnal.Yoz(ok ? "Smena yopildi" + (id.HasValue ? " (" + id + ")" : " (butun ekipaj)") : "Smena yopilmadi: " + Xato);
            if (ok && Arrachi == null) MesOchdi("arrachi smenani yopdi");
            return ok;
        }

        public string Qisqa()
        {
            if (!p.Soz.MesYoqilgan) return "";
            if (!p.Mes.Faol) return "● MES o'chiq — arrachi kirmagan (ish haqi yozilmaydi)";
            if (p.Mes.SmenaYopilgan) return "● MES smenani yopgan — qayta kiring (ish navbatda saqlanadi)";
            if (Xato.Length > 0 && Ekipaj.Count == 0) return "Smena: " + Xato;
            var a = Arrachi;
            if (a == null) return "● MES smenani yopgan — qayta kiring";
            var y = Yordamchilar.Select(x => (x.Daraja > 0 ? x.Daraja + "-yord.: " : "yord.: ") + x.Ism).ToList();
            return "Arrachi: " + a.Ism + (y.Count > 0 ? "  ·  " + string.Join("  ·  ", y) : "");
        }
    }

    // ------------------------------------------------------------------ oynalar (modal EMAS: KDT ishlashda davom etadi)
    class KirishOyna : Form
    {
        readonly Smena sm;
        readonly TextBox tLogin = new TextBox { Width = 300, Font = new Font("Segoe UI", 16) };
        readonly TextBox tParol = new TextBox { Width = 300, Font = new Font("Segoe UI", 16), UseSystemPasswordChar = true };
        readonly TextBox tBeyjik = new TextBox { Width = 300, Font = new Font("Segoe UI", 16) };
        readonly Label xato = new Label { AutoSize = false, Size = new Size(560, 50), ForeColor = Color.Firebrick };
        readonly Button kir;
        bool band;

        readonly bool topshirish;
        readonly TextBox tSabab = new TextBox { Width = 380, Font = new Font("Segoe UI", 13) };
        readonly CheckBox cFavq = new CheckBox { Text = "Favqulodda (smena vaqtidan oldin)", AutoSize = true, Checked = true };

        /// <param name="mesSiz">MES siz qilingan ish xulosasi (bo'sh = yo'q) — kirishdan OLDIN arrachiga ko'rsatiladi.</param>
        public KirishOyna(Smena s, bool topshir, string mesSiz)
        {
            sm = s; topshirish = topshir;
            Text = topshir ? "MebeliX — smenani topshirish (qabul qiluvchi kiradi)" : "MebeliX — MES ga kirish (arrachi)"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 12);
            int dy = 0;
            if (!string.IsNullOrEmpty(mesSiz))
            {
                Controls.Add(new Label
                {
                    AutoSize = false, Location = new Point(12, 10), Size = new Size(576, 118), BackColor = Color.FromArgb(255, 236, 200), ForeColor = Color.FromArgb(150, 40, 0),
                    Font = new Font("Segoe UI", 11, FontStyle.Bold), Padding = new Padding(6),
                    Text = "Diqqat! Bu stanokda MES siz (arrachi kirmasdan) qilingan ish bor: " + mesSiz + ".\n" +
                           "Kirsangiz, bu ish MES ga SIZNING nomingizdan yuboriladi: unga ish haqi to'lanmaydi va mablag' sizning hisobingizdan ushlab qolinadi. " +
                           "Bu ishni siz qilmagan bo'lsangiz — kirishdan oldin MES adminiga xabar bering.",
                });
                dy = 128;
            }
            Controls.Add(new Label { Text = "Arrachi: beyjikni skanerlang yoki login va parolni kiriting.", AutoSize = true, Location = new Point(20, 15 + dy) });
            Controls.Add(new Label { Text = "Beyjik (QR):", AutoSize = true, Location = new Point(20, 62 + dy) }); tBeyjik.Location = new Point(200, 55 + dy); Controls.Add(tBeyjik);
            Controls.Add(new Label { Text = "— yoki —", AutoSize = true, Location = new Point(260, 105 + dy), ForeColor = Color.Gray });
            Controls.Add(new Label { Text = "Login:", AutoSize = true, Location = new Point(20, 147 + dy) }); tLogin.Location = new Point(200, 140 + dy); Controls.Add(tLogin);
            Controls.Add(new Label { Text = "Parol:", AutoSize = true, Location = new Point(20, 197 + dy) }); tParol.Location = new Point(200, 190 + dy); Controls.Add(tParol);
            if (topshir)
            {
                Controls.Add(new Label { Text = "Sabab:", AutoSize = true, Location = new Point(20, 242 + dy) }); tSabab.Location = new Point(200, 238 + dy); Controls.Add(tSabab);
                cFavq.Location = new Point(200, 275 + dy); Controls.Add(cFavq);
            }
            ClientSize = new Size(600, (topshir ? 470 : 400) + dy);
            xato.Location = new Point(20, (topshir ? 305 : 240) + dy); Controls.Add(xato);
            int by = (topshir ? 390 : 320) + dy;
            kir = new Button { Text = topshir ? "Qabul qilish" : "Kirish", Size = new Size(180, 50), Location = new Point(20, by), Font = new Font("Segoe UI", 14, FontStyle.Bold) };
            var bekor = new Button { Text = topshir ? "Bekor" : "Keyinroq (MES siz)", Size = new Size(200, 50), Location = new Point(380, by) };
            Controls.Add(kir); Controls.Add(bekor);
            kir.Click += (o, e) => Kir();
            bekor.Click += (o, e) => { DialogResult = DialogResult.Cancel; Close(); };
            tBeyjik.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Kir(); } };   // skaner Enter bilan tugaydi
            tParol.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Kir(); } };
            Shown += (o, e) => tBeyjik.Focus();
        }

        /// <summary>MES so'rovi fon oqimida — KDT oynasi va stanok bu paytda to'xtamaydi.</summary>
        void Kir()
        {
            if (band) return;
            band = true; kir.Enabled = false; Cursor = Cursors.WaitCursor; xato.ForeColor = Color.DimGray; xato.Text = "MES ga ulanmoqda…";
            string bj = tBeyjik.Text.Trim(), login = tLogin.Text.Trim(), parol = tParol.Text, sabab = tSabab.Text.Trim();
            bool favq = cFavq.Checked;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = false; string xt = null;
                try
                {
                    ok = topshirish
                        ? (bj.Length > 0 ? sm.Topshir(null, null, bj, sabab, favq) : sm.Topshir(login, parol, null, sabab, favq))
                        : (bj.Length > 0 ? sm.Kirish(null, null, bj) : sm.Kirish(login, parol, null));
                }
                catch (Exception x) { xt = x.Message; Jurnal.Yoz("Kirish: " + x); }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        band = false; kir.Enabled = true; Cursor = Cursors.Default;
                        if (ok) { DialogResult = DialogResult.OK; Close(); return; }
                        xato.ForeColor = Color.Firebrick; xato.Text = xt ?? sm.Xato; tParol.Text = ""; tBeyjik.Text = ""; tBeyjik.Focus();
                    }));
                }
                catch { }   // oyna yopilgan
            });
        }
    }

    class YordamchiOyna : Form
    {
        readonly Smena sm;
        List<Xodim> royxat = new List<Xodim>();
        readonly ComboBox c1, c2;
        readonly Label xato;
        readonly Button ok;

        public YordamchiOyna(Smena s)
        {
            sm = s;
            Text = "MebeliX — yordamchilarni tanlang"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(620, 330); Font = new Font("Segoe UI", 13);
            Controls.Add(new Label { Text = "Bugun siz bilan ishlaydigan yordamchilar (1-yordamchining darajasi yuqori):", AutoSize = true, Location = new Point(16, 12) });
            Func<string, int, ComboBox> tanlov = (yorliq, yy) =>
            {
                Controls.Add(new Label { Text = yorliq, AutoSize = true, Location = new Point(16, yy + 6), Font = new Font("Segoe UI", 14, FontStyle.Bold) });
                var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(190, yy), Width = 410, Font = new Font("Segoe UI", 15) };
                c.Items.Add("— yo'q —"); c.SelectedIndex = 0; Controls.Add(c); return c;
            };
            c1 = tanlov("1-yordamchi:", 60);
            c2 = tanlov("2-yordamchi:", 120);
            xato = new Label { AutoSize = false, Size = new Size(588, 50), Location = new Point(16, 180), ForeColor = Color.DimGray, Text = "Ro'yxat MES dan olinmoqda…" };
            Controls.Add(xato);
            ok = new Button { Text = "Tayyor", Size = new Size(160, 50), Location = new Point(16, 260), Font = new Font("Segoe UI", 14, FontStyle.Bold), Enabled = false };
            var yoq = new Button { Text = "Yordamchisiz", Size = new Size(180, 50), Location = new Point(424, 260) };
            Controls.Add(ok); Controls.Add(yoq);
            ok.Click += (o, e) => Saqla();
            yoq.Click += (o, e) => { DialogResult = DialogResult.OK; Close(); };
            Shown += (o, e) => ThreadPool.QueueUserWorkItem(_ =>
            {
                List<Xodim> r = null;
                try { r = sm.YordamchiRoyxati(); } catch (Exception x) { Jurnal.Yoz("Yordamchilar ro'yxati: " + x.Message); }
                try { BeginInvoke(new Action(() => Toldir(r ?? new List<Xodim>()))); } catch { }
            });
        }

        void Toldir(List<Xodim> r)
        {
            royxat = r;
            var nomlar = royxat.Select(x => (object)(x.Ism + (x.Lavozim.Length > 0 ? "  (" + x.Lavozim + ")" : ""))).ToArray();
            foreach (var c in new[] { c1, c2 }) { c.Items.Clear(); c.Items.Add("— yo'q —"); c.Items.AddRange(nomlar); c.SelectedIndex = 0; }
            foreach (var x in sm.Yordamchilar)          // joriy ekipajdagilarni oldindan belgilash
            {
                int idx = royxat.FindIndex(q => q.EmployeeId == x.EmployeeId);
                if (idx >= 0) (x.Daraja == 2 ? c2 : c1).SelectedIndex = idx + 1;
            }
            xato.ForeColor = Color.Firebrick;
            xato.Text = royxat.Count == 0 && sm.Xato.Length > 0 ? sm.Xato : "";
            ok.Enabled = true;
        }

        void Saqla()
        {
            if (c1.SelectedIndex > 0 && c1.SelectedIndex == c2.SelectedIndex) { xato.Text = "Bitta odam ikki marta tanlanmaydi"; return; }
            if (c1.SelectedIndex == 0 && c2.SelectedIndex > 0) { xato.Text = "Avval 1-yordamchini tanlang"; return; }
            int? y1 = c1.SelectedIndex > 0 ? royxat[c1.SelectedIndex - 1].EmployeeId : (int?)null;
            int? y2 = c2.SelectedIndex > 0 ? royxat[c2.SelectedIndex - 1].EmployeeId : (int?)null;
            ok.Enabled = false; Cursor = Cursors.WaitCursor; xato.ForeColor = Color.DimGray; xato.Text = "MES ga yozilmoqda…";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string xt = null;
                try
                {
                    if (y1.HasValue && !sm.YordamchiQosh(y1.Value, 1)) xt = sm.Xato;
                    else if (y2.HasValue && !sm.YordamchiQosh(y2.Value, 2)) xt = sm.Xato;
                }
                catch (Exception x) { xt = x.Message; }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        Cursor = Cursors.Default; ok.Enabled = true;
                        if (xt == null) { DialogResult = DialogResult.OK; Close(); return; }
                        xato.ForeColor = Color.Firebrick; xato.Text = xt;
                    }));
                }
                catch { }
            });
        }
    }
}
