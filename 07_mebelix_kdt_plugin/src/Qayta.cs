// MebeliX qo'shimcha — chekni qayta chiqarish (chek tugadi / buzildi / detal xato kesildi / boshqa).
// Joriy KDT ish faylining MES dagi detallari ro'yxati (kdt-parts) — detalni (nusxasini) tanlab, sababi bilan
// POST /api/v1/bridge-agents/labels/reprint {qr_text, sabab, izoh} — chek shu stanok printeriga chiqadi, MES da qayd qilinadi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Mebelix.KdtQoshimcha
{
    class QaytaOyna : Form
    {
        public QaytaOyna(Plagin p)
        {
            Text = "MebeliX — chekni qayta chiqarish"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(900, 640); Font = new Font("Segoe UI", 12);
            Controls.Add(new Label { Text = "Ish fayli: " + System.IO.Path.GetFileName(p.IshFayli), AutoSize = true, Location = new Point(16, 12) });
            var qidir = new TextBox { Location = new Point(16, 42), Width = 400, Font = new Font("Segoe UI", 14) };
            Controls.Add(new Label { Text = "Qidirish (nom, o'lcham, kod):", AutoSize = true, Location = new Point(430, 47), ForeColor = Color.DimGray });
            Controls.Add(qidir);
            var jad = new ListView { Location = new Point(16, 82), Size = new Size(868, 380), View = View.Details, FullRowSelect = true, MultiSelect = false, Font = new Font("Segoe UI", 12), HideSelection = false };
            jad.Columns.Add("№", 60); jad.Columns.Add("Detal", 300); jad.Columns.Add("O'lcham", 140); jad.Columns.Add("Nusxa", 80); jad.Columns.Add("Chek", 90); jad.Columns.Add("QR", 190);
            Controls.Add(jad);
            var sabablar = new[] { new[] { "chek_tugadi", "Chek tugadi / chiqmadi" }, new[] { "chek_buzildi", "Chek buzildi / o'qilmaydi" }, new[] { "xato_kesildi", "Detal xato kesildi (qayta kesiladi)" }, new[] { "boshqa", "Boshqa sabab" } };
            var rb = new List<RadioButton>();
            for (int i = 0; i < sabablar.Length; i++)
            {
                var r = new RadioButton { Text = sabablar[i][1], Tag = sabablar[i][0], AutoSize = true, Location = new Point(16 + (i % 2) * 430, 472 + (i / 2) * 32), Checked = i == 0 };
                rb.Add(r); Controls.Add(r);
            }
            var izoh = new TextBox { Location = new Point(110, 540), Width = 774 };
            Controls.Add(new Label { Text = "Izoh:", AutoSize = true, Location = new Point(16, 543) }); Controls.Add(izoh);
            var holat = new Label { AutoSize = false, Size = new Size(560, 50), Location = new Point(16, 580), ForeColor = Color.Firebrick };
            Controls.Add(holat);
            var chiqar = new Button { Text = "Chekni chiqarish", Size = new Size(200, 50), Location = new Point(560, 580), Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            var yop = new Button { Text = "Yopish", Size = new Size(110, 50), Location = new Point(774, 580) };
            Controls.Add(chiqar); Controls.Add(yop);
            yop.Click += (o, e) => Close();

            List<MesDetal> detallar = new List<MesDetal>();
            Action toldir = () =>
            {
                jad.BeginUpdate(); jad.Items.Clear();
                string q = qidir.Text.Trim().ToLowerInvariant();
                foreach (var d in detallar)
                    foreach (var n in d.Nusxalar)
                    {
                        string olcham = d.Length.ToString("0") + "×" + d.Width.ToString("0");
                        if (q.Length > 0 && !(d.Name + " " + d.Code + " " + olcham + " " + n.Qr + " " + d.PrintCode).ToLowerInvariant().Contains(q)) continue;
                        var it = new ListViewItem(new[] { d.PrintCode.ToString(), d.Name, olcham, n.No.ToString(), n.Chiqqan ? "chiqqan" : "—", n.Qr }) { Tag = n.Qr };
                        jad.Items.Add(it);
                    }
                jad.EndUpdate();
            };
            qidir.TextChanged += (o, e) => toldir();
            // MES so'rovlari fon oqimida — KDT oynasi qotmaydi
            Shown += (o, e) =>
            {
                Cursor = Cursors.WaitCursor; holat.ForeColor = Color.DimGray; holat.Text = "MES dan detallar olinmoqda…";
                string fayl = p.IshFayli;
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    List<MesDetal> r = null; string xt = null;
                    try { var ish = IshXml.Ol(fayl); r = p.Mes.Detallar(fayl, ish.BuyurtmaUmumiy) ?? new List<MesDetal>(); }
                    catch (Exception x) { xt = x.Message; r = new List<MesDetal>(); }
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            Cursor = Cursors.Default; detallar = r; holat.ForeColor = Color.Firebrick;
                            holat.Text = xt ?? (detallar.Count == 0 ? (p.Mes.OxirgiXato.Length > 0 ? p.Mes.OxirgiXato : "Bu ish fayli MES da topilmadi (MES ga tegishli emas)") : "");
                            toldir(); qidir.Focus();
                        }));
                    }
                    catch { }
                });
            };
            chiqar.Click += (o, e) =>
            {
                if (jad.SelectedItems.Count == 0) { holat.Text = "Ro'yxatdan detalni tanlang"; return; }
                string qr = (string)jad.SelectedItems[0].Tag;
                string sabab = (string)rb.First(x => x.Checked).Tag;
                string iz = izoh.Text.Trim();
                chiqar.Enabled = false; holat.ForeColor = Color.DimGray; holat.Text = "MES ga yuborilmoqda…";
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    int kod = 0; string javob;
                    try
                    {
                        javob = p.Mes.Sorov("POST", "/api/v1/bridge-agents/labels/reprint",
                            new Dictionary<string, object> { { "qr_text", qr }, { "sabab", sabab }, { "izoh", iz } }, out kod);
                        Jurnal.Yoz("Chek qayta chiqarish: " + qr + " (" + sabab + ") -> HTTP " + kod);
                    }
                    catch (Exception x) { javob = x.Message; Jurnal.Yoz("Qayta chek: " + x); }
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            chiqar.Enabled = true;
                            holat.ForeColor = kod == 200 ? Color.DarkGreen : Color.Firebrick;
                            holat.Text = kod == 200 ? "Chek printerga yuborildi: " + qr : "Chiqmadi (HTTP " + kod + "): " + javob;
                        }));
                    }
                    catch { }
                });
            };
        }
    }
}
